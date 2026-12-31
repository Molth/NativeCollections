using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using static NativeCollections.PaddingHelpers;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Provides reusable unmanaged blocks of a fixed size and alignment.
    /// </summary>
    /// <remarks>
    ///     Rent and return may run concurrently. The pool allocates slabs on demand and retains them until disposal.
    ///     Each slab tracks its free blocks in an atomic bitmap. Blocks have no individual headers.
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    [NativeCollection(FromType.Community | FromType.C)]
    public readonly unsafe struct NativeConcurrentMemoryPool : IIsCreated, IDisposable, IEquatable<NativeConcurrentMemoryPool>
    {
        /// <summary>
        ///     The base-two exponent of the maximum multi-block slab size.
        /// </summary>
        private const int SLAB_SHIFT = 16;

        /// <summary>
        ///     The maximum size of a slab containing multiple blocks.
        /// </summary>
        private const nuint SLAB_TARGET_BYTES = 1 << SLAB_SHIFT;

        /// <summary>
        ///     The high bit that reserves a slab's candidate link.
        /// </summary>
        private static nuint QueuedBit
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Usize.FromI32Unchecked(1) << (Unsafe.SizeOf<nuint>() << 3).WrappingSub(1);
        }

        /// <summary>
        ///     The number of independent shards.
        /// </summary>
        private const uint SHARD_COUNT = 16U;

        /// <summary>
        ///     The mask for selecting a shard.
        /// </summary>
        private const uint SHARD_MASK = SHARD_COUNT - 1U;

        /// <summary>
        ///     The shared unmanaged pool state.
        /// </summary>
        private readonly State* _state;

        /// <summary>
        ///     Initializes a new instance with the specified pool state.
        /// </summary>
        /// <param name="state">The shared unmanaged pool state.</param>
        private NativeConcurrentMemoryPool(State* state) => _state = state;

        /// <summary>
        ///     Creates a concurrent memory pool with the specified block size and alignment.
        /// </summary>
        /// <param name="length">The number of usable bytes in each block. Must be positive.</param>
        /// <param name="alignment">The required non-zero power-of-two alignment in bytes.</param>
        /// <returns>A newly allocated concurrent memory pool.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="length" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="length" /> is zero.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="alignment" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when <paramref name="alignment" /> is zero.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when <paramref name="alignment" /> is positive and is not a power of two.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the aligned block length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static NativeConcurrentMemoryPool Create(int length, int alignment)
        {
            ThrowHelpers.ThrowIfNegativeOrZero(length, ExceptionArgument.length);
            ThrowHelpers.ThrowIfNegative(alignment, ExceptionArgument.alignment);
            var blockAlignment = Usize.FromI32Unchecked(alignment);
            ThrowHelpers.ThrowIfAlignmentNotBePow2(blockAlignment, ExceptionArgument.alignment);
            var nativeLength = Usize.FromI32Unchecked(length);
            var alignedLength = I32.FromUsize(UnsafeUtilities.AlignUp(nativeLength, blockAlignment));
            var pointerSize = Usize.FromI32Unchecked(Unsafe.SizeOf<nuint>());
            var slabAlignment = MathHelpers.Max(blockAlignment, pointerSize);

            var one = Usize.FromI32Unchecked(1);
            var headerBytes = Usize.FromI32Unchecked(Unsafe.SizeOf<Slab>());
            var wordBits = Usize.FromI32Unchecked(Unsafe.SizeOf<nuint>() << 3);
            var blockLimit = wordBits.WrappingSub(one);
            var stride = nativeLength;
            var count = one;
            var slabMask = Usize.FromI32Unchecked(0);
            var headerOffset = UnsafeUtilities.AlignUp(nativeLength, pointerSize);
            var slabBytes = headerOffset + headerBytes;
            if (nativeLength <= SLAB_TARGET_BYTES && blockAlignment <= SLAB_TARGET_BYTES)
            {
                var candidateStride = Usize.FromI32Unchecked(alignedLength);
                var payloadLimit = SLAB_TARGET_BYTES.WrappingSub(headerBytes);
                if (nativeLength <= payloadLimit && candidateStride <= payloadLimit.WrappingSub(nativeLength))
                {
                    stride = candidateStride;
                    var lastOffset = payloadLimit.WrappingSub(nativeLength);
                    var targetIndex = MathHelpers.Min((wordBits >> 1).WrappingSub(one), lastOffset / stride);
                    var target = targetIndex.WrappingMul(stride).WrappingAdd(nativeLength).WrappingAdd(headerBytes);
                    slabAlignment = BitOperationsHelpers.RoundUpToPowerOf2(target);
                    var overhead = nativeLength.WrappingAdd(headerBytes);
                    var lastIndex = slabAlignment.WrappingSub(overhead) / stride;
                    count = MathHelpers.Min(blockLimit, lastIndex.WrappingAdd(one));
                    if (count <= wordBits >> 1 && slabAlignment < SLAB_TARGET_BYTES)
                    {
                        var expanded = slabAlignment << 1;
                        var expandedCount = MathHelpers.Min(blockLimit, (expanded.WrappingSub(overhead) / stride).WrappingAdd(one));
                        if (expandedCount >= (count << 1).WrappingSub(one))
                        {
                            slabAlignment = expanded;
                            count = expandedCount;
                        }
                    }

                    slabMask = slabAlignment.WrappingSub(one);
                    var end = count.WrappingSub(one).WrappingMul(stride).WrappingAdd(nativeLength);
                    headerOffset = UnsafeUtilities.AlignUp(end, pointerSize);
                    slabBytes = headerOffset.WrappingAdd(headerBytes);
                }
            }

            var shardSize = Usize.FromI32Unchecked(CACHE_LINE_SIZE);
            var state = (State*)NativeMemoryAllocator.AlignedAlloc(shardSize.WrappingMul(Usize.FromU32Unchecked(SHARD_COUNT)), shardSize);
            var freeShift = I32.FromUsizeUnchecked(wordBits.WrappingSub(count));
            var initialBits = (~Usize.FromI32Unchecked(0) >> freeShift) & ~one;
            if (initialBits != Usize.FromI32Unchecked(0))
                initialBits |= QueuedBit;

            var multiplier = U32.FromUsizeUnchecked(SLAB_TARGET_BYTES.WrappingSub(one) / stride).WrappingAdd(1U);
            Unsafe.AsRef<State>(state) = State.Create(multiplier, slabAlignment, stride, initialBits, slabMask, headerOffset, slabBytes, length, alignment, alignedLength);
            var emptyShard = State.Create(multiplier, slabAlignment, stride, initialBits, slabMask, headerOffset, slabBytes, 0, 0, 0);
            for (var index = 1U; index < SHARD_COUNT; index = index.WrappingAdd(1U))
                Unsafe.AsRef<State>(UnsafeHelpers.Add<State>(state, Isize.FromU32Unchecked(index))) = emptyShard;

            return new NativeConcurrentMemoryPool(state);
        }

        /// <summary>
        ///     Gets the number of usable bytes in each block.
        /// </summary>
        public int Length => _state->Length;

        /// <summary>
        ///     Gets the requested alignment in bytes for each block.
        /// </summary>
        public int Alignment => _state->BlockAlignment;

        /// <summary>
        ///     Gets the block length in bytes rounded up to the required block alignment.
        /// </summary>
        public int AlignedLength => _state->AlignedLength;

        /// <summary>
        ///     Rents an aligned block whose contents are unspecified.
        /// </summary>
        /// <returns>The address of the rented block.</returns>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when allocating a new slab fails and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when allocating a new slab using the built-in native allocator and the required allocation size
        ///     exceeds the maximum native-sized signed value in the .NET Standard 2.1 or .NET 5 builds on a 32-bit
        ///     process.
        /// </exception>
        public void* Rent()
        {
            var index = U32.FromI32Unchecked(Environment.CurrentManagedThreadId) & SHARD_MASK;
            var local = UnsafeHelpers.Add<State>(_state, Isize.FromU32Unchecked(index));
            var block = TryTake(local->Recent.Load(Ordering.Acquire), local);
            return block != null ? block : RentSlow(local, index);
        }

        /// <summary>
        ///     Claims a free bit and computes the address of its block.
        /// </summary>
        /// <param name="slab">The slab to inspect, or null.</param>
        /// <param name="state">A shard of the originating pool, holding the block layout.</param>
        /// <returns>The claimed block or null if the slab is full.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void* TryTake(Slab* slab, State* state)
        {
            if (slab == null)
                return null;

            var bits = slab->Bits.Load(Ordering.Relaxed);
            while (bits > QueuedBit)
            {
                var remaining = bits & bits.WrappingSub(Usize.FromI32Unchecked(1));
                var observed = slab->Bits.CompareExchange(remaining, bits);
                if (observed == bits)
                {
                    var index = Usize.FromI32Unchecked(BitOperationsHelpers.TrailingZeroCount(bits));
                    var offset = index.WrappingMul(state->Stride).WrappingSub(state->HeaderOffset);
                    return UnsafeHelpers.AddByteOffset(slab, Isize.FromUsizeUnchecked(offset));
                }

                bits = observed;
            }

            return null;
        }

        /// <summary>
        ///     Checks the local directory, then other shards, before growing the pool.
        /// </summary>
        /// <param name="local">The preferred shard.</param>
        /// <param name="index">The preferred shard index.</param>
        /// <returns>The rented block.</returns>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when allocating a new slab fails and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when allocating a new slab using the built-in native allocator and the required allocation size
        ///     exceeds the maximum native-sized signed value in the .NET Standard 2.1 or .NET 5 builds on a 32-bit
        ///     process.
        /// </exception>
        /// <remarks>
        ///     The search prefers local storage, following the thread-locality principle used by
        ///     <see href="https://google.github.io/tcmalloc/design.html">TCMalloc</see>.
        /// </remarks>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private void* RentSlow(State* local, uint index)
        {
            for (var offset = 0U; offset < SHARD_COUNT; offset = offset.WrappingAdd(1U))
            {
                var shard = UnsafeHelpers.Add<State>(_state, Isize.FromU32Unchecked(index.WrappingAdd(offset) & SHARD_MASK));
                if ((shard->Ready.Load(Ordering.Relaxed) == null && shard->Pending.Load(Ordering.Relaxed) == null) || shard->Gate.CompareExchange(1U, 0U) != 0U)
                    continue;

                var block = TryRentFromShard(shard);
                Exit(ref shard->Gate);
                if (block != null)
                {
                    local->Recent.Store(GetSlab(local, block), Ordering.Release);
                    return block;
                }
            }

            Enter(ref local->Gate);
            try
            {
                var reused = TryTake(local->Recent.Load(Ordering.Acquire), local);
                if (reused != null)
                    return reused;

                reused = TryRentFromShard(local);
                if (reused != null)
                {
                    local->Recent.Store(GetSlab(local, reused), Ordering.Release);
                    return reused;
                }

                var start = NativeMemoryAllocator.AlignedAlloc(local->SlabBytes, local->Alignment);
                var slab = UnsafeHelpers.AddByteOffset<Slab>(start, Isize.FromUsizeUnchecked(local->HeaderOffset));
                var bits = local->InitialBits;
                var ready = bits != Usize.FromI32Unchecked(0);
                var nextReady = ready ? local->Ready.Load(Ordering.Relaxed) : null;
                Unsafe.AsRef<Slab>(slab) = Slab.Create(local, bits, local->Slabs, nextReady);
                local->Slabs = slab;
                if (ready)
                    local->Ready.Store(slab, Ordering.Release);

                local->Recent.Store(slab, Ordering.Release);
                return start;
            }
            finally
            {
                Exit(ref local->Gate);
            }
        }

        /// <summary>
        ///     Takes a block from a shard's published candidates while holding its gate.
        /// </summary>
        /// <param name="shard">The shard with its gate held.</param>
        /// <returns>A block, or null if the available candidates have been exhausted.</returns>
        /// <remarks>
        ///     Only the gate holder detaches the producer list. A slab stays queued until the consumer sees
        ///     it empty and clears membership only if the bitmap still has no free blocks.
        /// </remarks>
        private static void* TryRentFromShard(State* shard)
        {
            var slab = shard->Ready.Load(Ordering.Relaxed);
            var detached = false;
            while (true)
            {
                if (slab == null)
                {
                    if (detached || shard->Pending.Load(Ordering.Relaxed) == null)
                        return null;

                    detached = true;
                    slab = shard->Pending.Exchange(null);
                    shard->Ready.Store(slab, Ordering.Relaxed);
                    if (slab == null)
                        return null;
                }

                var block = TryTake(slab, shard);
                if (block != null)
                    return block;

                var next = slab->NextReady;
                if (slab->Bits.CompareExchange(Usize.FromI32Unchecked(0), QueuedBit) != QueuedBit)
                    continue;

                shard->Ready.Store(next, Ordering.Relaxed);
                slab = next;
            }
        }

        /// <summary>
        ///     Publishes a newly available slab to its shard's producer list.
        /// </summary>
        /// <param name="slab">The slab whose membership bit the caller claimed.</param>
        /// <remarks>
        ///     Membership is exclusive. Producers only prepend, and the consumer detaches the list
        ///     with exchange. Each producer writes the next link before publishing the node.
        /// </remarks>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Publish(Slab* slab)
        {
            var owner = slab->Owner;
            var head = owner->Pending.Load(Ordering.Relaxed);
            while (true)
            {
                slab->NextReady = head;
                var observed = owner->Pending.CompareExchange(slab, head);
                if (observed == head)
                    return;

                head = observed;
            }
        }

        /// <summary>
        ///     Locates the slab header for an outstanding block.
        /// </summary>
        /// <param name="state">Any shard of the originating pool.</param>
        /// <param name="ptr">The block address.</param>
        /// <returns>The slab header.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Slab* GetSlab(State* state, void* ptr)
        {
            var address = Usize.FromPtrUnchecked(ptr) & ~state->SlabMask;
            return UnsafeHelpers.AddByteOffset<Slab>((void*)address, Isize.FromUsizeUnchecked(state->HeaderOffset));
        }

        /// <summary>
        ///     Publishes a returned block for reuse by any thread.
        /// </summary>
        /// <param name="ptr">An outstanding block rented from this pool.</param>
        public void Return(void* ptr)
        {
            var state = _state;
            var address = Usize.FromPtrUnchecked(ptr);
            var mask = state->SlabMask;
            var slab = UnsafeHelpers.AddByteOffset<Slab>((void*)(address & ~mask), Isize.FromUsizeUnchecked(state->HeaderOffset));
            var offset = U32.FromUsizeUnchecked(address & mask);
            var index = I32.FromU32Unchecked(offset.WrappingMul(state->BlockIndexMultiplier) >> SLAB_SHIFT);
            var previous = slab->Bits.Or((Usize.FromI32Unchecked(1) << index) | QueuedBit);
            if ((previous & QueuedBit) == Usize.FromI32Unchecked(0))
                Publish(slab);
        }

        /// <summary>
        ///     Performs application-defined tasks associated with
        ///     freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        public void Dispose()
        {
            var state = _state;
            if (state == null)
                return;

            for (var index = 0U; index < SHARD_COUNT; index = index.WrappingAdd(1U))
            {
                var slab = UnsafeHelpers.Add<State>(state, Isize.FromU32Unchecked(index))->Slabs;
                while (slab != null)
                {
                    var next = slab->Previous;
                    NativeMemoryAllocator.AlignedFree(UnsafeHelpers.SubtractByteOffset(slab, Isize.FromUsizeUnchecked(state->HeaderOffset)));
                    slab = next;
                }
            }

            NativeMemoryAllocator.AlignedFree(state);
        }

        /// <summary>
        ///     Gets a value that indicates whether this has been allocated or initialized.
        /// </summary>
        public bool IsCreated => _state != null;

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public bool Equals(NativeConcurrentMemoryPool other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public override bool Equals(object? obj) => obj is NativeConcurrentMemoryPool other && other.Equals(this);

        /// <summary>
        ///     Returns the hash code for this instance.
        /// </summary>
        /// <returns>The hash code for this instance.</returns>
        public override int GetHashCode() => NativeHashCode.GetHashCode(this);

        /// <summary>
        ///     Returns the string representation of this instance.
        /// </summary>
        /// <returns>The string representation of this instance.</returns>
        public override string ToString() => "NativeConcurrentMemoryPool";

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(NativeConcurrentMemoryPool left, NativeConcurrentMemoryPool right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(NativeConcurrentMemoryPool left, NativeConcurrentMemoryPool right) => !left.Equals(right);

        /// <summary>
        ///     Acquires the shard's directory gate.
        /// </summary>
        /// <param name="gate">The pool gate.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void Enter(ref UnsafeAtomicU32 gate)
        {
            if (gate.CompareExchange(1U, 0U) != 0U)
                Wait(ref gate);
        }

        /// <summary>
        ///     Waits until the caller acquires the contended gate.
        /// </summary>
        /// <param name="gate">The pool gate.</param>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Wait(ref UnsafeAtomicU32 gate)
        {
            Backoff backoff = default;
            while (true)
            {
                backoff.Snooze();

                if (gate.Load(Ordering.Relaxed) == 0U && gate.CompareExchange(1U, 0U) == 0U)
                    break;
            }
        }

        /// <summary>
        ///     Releases the shard's directory gate.
        /// </summary>
        /// <param name="gate">The pool gate.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void Exit(ref UnsafeAtomicU32 gate) => gate.Store(0U, Ordering.Release);

        /// <summary>
        ///     Tracks the backing allocation from a header placed after its last block.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct Slab
        {
            /// <summary>
            ///     The shard that owns the slab list.
            /// </summary>
            public readonly State* Owner;

            /// <summary>
            ///     Free block bits and the high bit reserving the candidate link.
            /// </summary>
            public UnsafeAtomicUsize Bits;

            /// <summary>
            ///     The preceding allocation owned by the shard.
            /// </summary>
            public readonly Slab* Previous;

            /// <summary>
            ///     The next candidate in the pending or ready list.
            /// </summary>
            public Slab* NextReady;

            /// <summary>
            ///     Initializes the slab header before publishing it.
            /// </summary>
            /// <param name="owner">The shard that owns this slab.</param>
            /// <param name="bits">The initial free block bits and candidate membership bit.</param>
            /// <param name="previous">The preceding slab owned by the shard.</param>
            /// <param name="nextReady">The next ready candidate, or null if there is none.</param>
            private Slab(State* owner, UnsafeAtomicUsize bits, Slab* previous, Slab* nextReady)
            {
                Owner = owner;
                Bits = bits;
                Previous = previous;
                NextReady = nextReady;
            }

            /// <summary>
            ///     Creates metadata for a new backing slab.
            /// </summary>
            /// <param name="owner">The shard that owns this slab.</param>
            /// <param name="bits">The initial free block bits and candidate membership bit.</param>
            /// <param name="previous">The preceding slab owned by the shard.</param>
            /// <param name="nextReady">The next ready candidate, or null if there is none.</param>
            /// <returns>The initialized slab header.</returns>
            public static Slab Create(State* owner, nuint bits, Slab* previous, Slab* nextReady) => new(owner, UnsafeAtomicUsize.Create(bits), previous, nextReady);
        }

        /// <summary>
        ///     Stores slab lookup hints, growth synchronization and block layout.
        /// </summary>
        [StructLayout(LayoutKind.Sequential, Size = CACHE_LINE_SIZE)]
        private struct State
        {
            /// <summary>
            ///     Serializes directory consumption and slab growth.
            /// </summary>
            public UnsafeAtomicU32 Gate;

            /// <summary>
            ///     The backing slabs owned by this shard.
            /// </summary>
            public Slab* Slabs;

            /// <summary>
            ///     Newly available candidates published by returning threads.
            /// </summary>
            public UnsafeAtomicPtr<Slab> Pending;

            /// <summary>
            ///     Detached candidates consumed under the directory gate.
            /// </summary>
            public UnsafeAtomicPtr<Slab> Ready;

            /// <summary>
            ///     A previously successful slab to try first.
            /// </summary>
            public UnsafeAtomicPtr<Slab> Recent;

            /// <summary>
            ///     The fixed-point multiplier mapping a block offset to its index.
            /// </summary>
            public readonly uint BlockIndexMultiplier;

            /// <summary>
            ///     The backing alignment in bytes.
            /// </summary>
            public readonly nuint Alignment;

            /// <summary>
            ///     The byte distance between consecutive blocks.
            /// </summary>
            public readonly nuint Stride;

            /// <summary>
            ///     The bitmap state of a new slab after reserving the first block.
            /// </summary>
            public readonly nuint InitialBits;

            /// <summary>
            ///     The low address bits within a slab, or zero for single-block allocations.
            /// </summary>
            public readonly nuint SlabMask;

            /// <summary>
            ///     The byte offset of the slab header from the backing address.
            /// </summary>
            public readonly nuint HeaderOffset;

            /// <summary>
            ///     The total backing allocation size in bytes per slab.
            /// </summary>
            public readonly nuint SlabBytes;

            /// <summary>
            ///     The usable block length, stored in the first shard.
            /// </summary>
            public readonly int Length;

            /// <summary>
            ///     The requested block alignment, stored in the first shard.
            /// </summary>
            public readonly int BlockAlignment;

            /// <summary>
            ///     The aligned block length, stored in the first shard.
            /// </summary>
            public readonly int AlignedLength;

            /// <summary>
            ///     Initializes the shard with its fixed block layout.
            /// </summary>
            /// <param name="blockIndexMultiplier">The fixed-point block index multiplier.</param>
            /// <param name="alignment">The backing alignment in bytes.</param>
            /// <param name="stride">The distance between consecutive blocks in bytes.</param>
            /// <param name="initialBits">The bitmap state after reserving the first block of a slab.</param>
            /// <param name="slabMask">The mask for address bits within a slab.</param>
            /// <param name="headerOffset">The slab header offset in bytes.</param>
            /// <param name="slabBytes">The backing allocation size in bytes per slab.</param>
            /// <param name="length">The usable block length in bytes, or zero outside the first shard.</param>
            /// <param name="blockAlignment">The requested block alignment in bytes, or zero outside the first shard.</param>
            /// <param name="alignedLength">The aligned block length in bytes, or zero outside the first shard.</param>
            private State(uint blockIndexMultiplier, nuint alignment, nuint stride, nuint initialBits, nuint slabMask, nuint headerOffset, nuint slabBytes, int length, int blockAlignment, int alignedLength)
            {
                this = default;
                BlockIndexMultiplier = blockIndexMultiplier;
                Alignment = alignment;
                Stride = stride;
                InitialBits = initialBits;
                SlabMask = slabMask;
                HeaderOffset = headerOffset;
                SlabBytes = slabBytes;
                Length = length;
                BlockAlignment = blockAlignment;
                AlignedLength = alignedLength;
            }

            /// <summary>
            ///     Creates an empty shard for the specified block layout.
            /// </summary>
            /// <param name="blockIndexMultiplier">The fixed-point block index multiplier.</param>
            /// <param name="alignment">The backing alignment in bytes.</param>
            /// <param name="stride">The distance between consecutive blocks in bytes.</param>
            /// <param name="initialBits">The bitmap state after reserving the first block of a slab.</param>
            /// <param name="slabMask">The mask for address bits within a slab.</param>
            /// <param name="headerOffset">The slab header offset in bytes.</param>
            /// <param name="slabBytes">The backing allocation size in bytes per slab.</param>
            /// <param name="length">The usable block length in bytes, or zero outside the first shard.</param>
            /// <param name="blockAlignment">The requested block alignment in bytes, or zero outside the first shard.</param>
            /// <param name="alignedLength">The aligned block length in bytes, or zero outside the first shard.</param>
            /// <returns>The initialized shard.</returns>
            public static State Create(uint blockIndexMultiplier, nuint alignment, nuint stride, nuint initialBits, nuint slabMask, nuint headerOffset, nuint slabBytes, int length, int blockAlignment, int alignedLength) => new(blockIndexMultiplier, alignment, stride, initialBits, slabMask, headerOffset, slabBytes, length, blockAlignment, alignedLength);
        }
    }
}