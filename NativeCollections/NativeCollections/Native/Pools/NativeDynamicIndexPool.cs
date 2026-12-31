using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Represents a pool of reusable non-negative indices that grows on demand.
    /// </summary>
    /// <remarks>
    ///     Indices are tracked by bitmap words of 32 slots. The first rent allocates the table whose word count
    ///     was chosen by <see cref="Create" />, and the table doubles when every allocated word is occupied, so
    ///     the pool can eventually address each index in the range [0..<see cref="int.MaxValue" />]. A rented
    ///     index stays unique until it is returned, and rental selects an available index in unspecified order.
    ///     On 64-bit targets the word being rented from is cached in the state instead of the table.
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    [NativeCollection(FromType.None)]
    public readonly unsafe struct NativeDynamicIndexPool : IIsCreated, IDisposable, IEquatable<NativeDynamicIndexPool>
    {
        /// <summary>
        ///     The base-two logarithm of the number of bits in a bitmap word.
        /// </summary>
        private const int WORD_SHIFT = 5;

        /// <summary>
        ///     The mask for a bit position within a bitmap word.
        /// </summary>
        private const int WORD_MASK = (1 << WORD_SHIFT) - 1;

        /// <summary>
        ///     The number of bitmap words that cover every non-negative index.
        /// </summary>
        private const int WORD_LIMIT = 1 << (31 - WORD_SHIFT);

        /// <summary>
        ///     The minimum word capacity for initializing the table incrementally.
        /// </summary>
        private const int LAZY_TABLE_WORDS = 1 << 14;

        /// <summary>
        ///     The shared native state.
        /// </summary>
        private readonly State* _state;

        /// <summary>
        ///     Initializes a pool over an allocated state.
        /// </summary>
        /// <param name="state">The shared pool state.</param>
        private NativeDynamicIndexPool(State* state) => _state = state;

        /// <summary>
        ///     Creates a pool whose word table is sized for at least the requested number of indices.
        /// </summary>
        /// <param name="capacity">The minimum number of indices the pool must hold without growing.</param>
        /// <returns>The initialized pool.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="capacity" /> is negative.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <remarks>
        ///     Only the shared state is allocated here; the bitmap words are allocated on the first rent. The
        ///     requested count is rounded up to whole words and then to the next power of two, with a minimum of
        ///     one word, so the pool can hand out at least <paramref name="capacity" /> indices before the table
        ///     grows.
        /// </remarks>
        public static NativeDynamicIndexPool Create(int capacity)
        {
            ThrowHelpers.ThrowIfNegative(capacity, ExceptionArgument.capacity);
            var requested = U32.FromI32Unchecked(capacity).WrappingAdd(U32.FromI32Unchecked(WORD_MASK)) >> WORD_SHIFT;
            var leaves = I32.FromU32Unchecked(BitOperationsHelpers.RoundUpToPowerOf2(Math.Max(requested, 1U)));
            var state = NativeMemoryAllocator.AlignedAlloc<State>(Usize.FromI32Unchecked(1));
            Unsafe.AsRef<State>(state) = State.Create(leaves);
            return new NativeDynamicIndexPool(state);
        }

        /// <summary>
        ///     Gets a value that indicates whether this has been allocated or initialized.
        /// </summary>
        public bool IsCreated => _state != null;

        /// <summary>
        ///     Attempts to rent an available index, growing the pool when its initialized words are full.
        /// </summary>
        /// <param name="index">The rented index on success, or zero on failure.</param>
        /// <returns>Whether an index was rented.</returns>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when allocating or growing the word table fails and the configured abort
        ///     callback returns.
        /// </exception>
        /// <remarks>
        ///     Returns <see langword="false" /> when every non-negative index is rented. The lowest free slot
        ///     of the selected word is used, so rental order is unspecified. Returned indices can be rented again.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryRent(out int index) => Environment.Is64BitProcess ? TryRentCached(out index) : TryRentUncached(out index);

        /// <summary>
        ///     Attempts to rent an index using the cached bitmap layout.
        /// </summary>
        /// <param name="index">The rented index on success, or zero on failure.</param>
        /// <returns>Whether an index was rented.</returns>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when allocating or growing the word table fails and the configured abort
        ///     callback returns.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool TryRentCached(out int index)
        {
            var state = _state;
            var free = state->CurrentFree;
            if (free == 0U)
                return TryRentSlow(state, out index);

            state->CurrentFree = free & free.WrappingSub(1U);
            index = (state->Current << WORD_SHIFT) | BitOperationsHelpers.TrailingZeroCount(free);
            return true;
        }

        /// <summary>
        ///     Attempts to rent an index using the table-backed bitmap layout.
        /// </summary>
        /// <param name="index">The rented index on success, or zero on failure.</param>
        /// <returns>Whether an index was rented.</returns>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when allocating or growing the word table fails and the configured abort
        ///     callback returns.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool TryRentUncached(out int index)
        {
            var state = _state;
            var current = state->Current;
            if (current == 0)
                return TryRentNewWord(state, out index);

            var words = state->Words;
            var wordIndex = current.WrappingSub(1);
            ref var word = ref Unsafe.Add(ref Unsafe.AsRef<uint>(words), Isize.FromI32Unchecked(wordIndex));
            var free = word;
            var remaining = free & free.WrappingSub(1U);
            word = remaining;
            if (remaining == 0U)
            {
                var count = state->Available;
                if (count == 0)
                {
                    state->Current = 0;
                }
                else
                {
                    count = count.WrappingSub(1);
                    state->Available = count;
                    var offset = state->Capacity.WrappingAdd(count);
                    state->Current = I32.FromU32Unchecked(Unsafe.Add(ref Unsafe.AsRef<uint>(words), Isize.FromI32Unchecked(offset)));
                }
            }

            index = (wordIndex << WORD_SHIFT) | BitOperationsHelpers.TrailingZeroCount(free);
            return true;
        }

        /// <summary>
        ///     Attempts to rent from a queued word or initialize the next untouched word.
        /// </summary>
        /// <param name="state">The shared pool state.</param>
        /// <param name="index">The rented index on success, or zero on failure.</param>
        /// <returns>Whether an index was rented.</returns>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when allocating or growing the word table fails and the configured abort
        ///     callback returns.
        /// </exception>
        /// <remarks>
        ///     A queued word becomes the cached word, and its table entry is cleared so that its free slots live
        ///     in <see cref="State.CurrentFree" />. This path is used on 64-bit targets, where the cached word
        ///     stays outside the table.
        /// </remarks>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool TryRentSlow(State* state, out int index)
        {
            var count = state->Available;
            if (count == 0)
                return TryRentNewWord(state, out index);

            count = count.WrappingSub(1);
            var words = state->Words;
            var offset = state->Capacity.WrappingAdd(count);
            var wordIndex = I32.FromU32Unchecked(Unsafe.Add(ref Unsafe.AsRef<uint>(words), Isize.FromI32Unchecked(offset)));
            ref var word = ref Unsafe.Add(ref Unsafe.AsRef<uint>(words), Isize.FromI32Unchecked(wordIndex));
            var free = word;
            word = 0U;
            state->Available = count;
            state->Current = wordIndex;
            state->CurrentFree = free & free.WrappingSub(1U);
            index = (wordIndex << WORD_SHIFT) | BitOperationsHelpers.TrailingZeroCount(free);
            return true;
        }

        /// <summary>
        ///     Attempts to return an index rented from this pool.
        /// </summary>
        /// <param name="index">The index to return.</param>
        /// <returns>Whether the index transitioned from rented to available.</returns>
        /// <remarks>
        ///     An index that was never rented, is negative, or is already available is rejected. The index may
        ///     be returned through any copy of the pool.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryReturn(int index) => Environment.Is64BitProcess ? TryReturnCached(index) : TryReturnUncached(index);

        /// <summary>
        ///     Attempts to return an index using the cached bitmap layout.
        /// </summary>
        /// <param name="index">The index to return.</param>
        /// <returns>Whether the index was rented and became available.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool TryReturnCached(int index)
        {
            var state = _state;
            var leaf = U32.FromI32Unchecked(index) >> WORD_SHIFT;
            if (leaf >= U32.FromI32Unchecked(state->Initialized))
                return false;

            var position = I32.FromU32Unchecked(leaf);
            var mask = 1U << (index & WORD_MASK);
            if (position == state->Current)
            {
                var cached = state->CurrentFree;
                if ((cached & mask) != 0U)
                    return false;

                state->CurrentFree = cached | mask;
                return true;
            }

            var words = state->Words;
            ref var word = ref Unsafe.Add(ref Unsafe.AsRef<uint>(words), Isize.FromI32Unchecked(position));
            var free = word;
            if ((free & mask) != 0U)
                return false;

            word = free | mask;
            if (free == 0U)
            {
                var count = state->Available;
                var slot = state->Capacity.WrappingAdd(count);
                Unsafe.Add(ref Unsafe.AsRef<uint>(words), Isize.FromI32Unchecked(slot)) = leaf;
                state->Available = count.WrappingAdd(1);
            }

            return true;
        }

        /// <summary>
        ///     Attempts to return an index using the table-backed bitmap layout.
        /// </summary>
        /// <param name="index">The index to return.</param>
        /// <returns>Whether the index was rented and became available.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool TryReturnUncached(int index)
        {
            var state = _state;
            var leaf = U32.FromI32Unchecked(index) >> WORD_SHIFT;
            if (leaf >= U32.FromI32Unchecked(state->Initialized))
                return false;

            var words = state->Words;
            var position = I32.FromU32Unchecked(leaf);
            ref var word = ref Unsafe.Add(ref Unsafe.AsRef<uint>(words), Isize.FromI32Unchecked(position));
            var mask = 1U << (index & WORD_MASK);
            var free = word;
            if ((free & mask) != 0U)
                return false;

            word = free | mask;
            if (free == 0U)
            {
                var current = state->Current;
                if (current != 0)
                {
                    var count = state->Available;
                    var slot = state->Capacity.WrappingAdd(count);
                    Unsafe.Add(ref Unsafe.AsRef<uint>(words), Isize.FromI32Unchecked(slot)) = U32.FromI32Unchecked(current);
                    state->Available = count.WrappingAdd(1);
                }

                state->Current = position.WrappingAdd(1);
            }

            return true;
        }

        /// <summary>
        ///     Attempts to initialize the next untouched bitmap word and rent its first slot.
        /// </summary>
        /// <param name="state">The shared pool state.</param>
        /// <param name="index">The rented index on success, or zero on failure.</param>
        /// <returns>Whether an index was rented.</returns>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when allocating or growing the word table fails and the configured abort
        ///     callback returns.
        /// </exception>
        /// <remarks>
        ///     The allocation stores the bitmap words followed by a stack of queued non-full words. It is
        ///     allocated on the first rent and doubled when all allocated words are occupied. A large table
        ///     marks the previously issued words as fully occupied on growth and initializes the remaining
        ///     words when they are first issued.
        /// </remarks>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool TryRentNewWord(State* state, out int index)
        {
            var wordIndex = state->Initialized;
            var words = state->Words;
            var capacity = state->Capacity;
            if (words == null || wordIndex == capacity)
            {
                if (wordIndex == WORD_LIMIT)
                {
                    index = default;
                    return false;
                }

                if (words != null)
                    capacity <<= 1;

                words = capacity < LAZY_TABLE_WORDS ? NativeMemoryAllocator.AlignedAllocZeroed<uint>(Usize.FromI32Unchecked(capacity << 1)) : AllocateTable(capacity, wordIndex);
                NativeMemoryAllocator.AlignedFree(state->Words);
                state->Words = words;
                state->Capacity = capacity;
            }

            state->Initialized = wordIndex.WrappingAdd(1);
            if (Environment.Is64BitProcess)
            {
                if (capacity >= LAZY_TABLE_WORDS)
                    Unsafe.Add(ref Unsafe.AsRef<uint>(words), Isize.FromI32Unchecked(wordIndex)) = 0U;

                state->Current = wordIndex;
                state->CurrentFree = uint.MaxValue ^ 1U;
            }
            else
            {
                Unsafe.Add(ref Unsafe.AsRef<uint>(words), Isize.FromI32Unchecked(wordIndex)) = uint.MaxValue ^ 1U;
                state->Current = state->Initialized;
            }

            index = wordIndex << WORD_SHIFT;
            return true;
        }

        /// <summary>
        ///     Allocates a bitmap and availability stack, marking the previously issued words as fully occupied.
        /// </summary>
        /// <param name="capacity">The new number of bitmap words.</param>
        /// <param name="issuedWords">The number of earlier bitmap words, all occupied.</param>
        /// <returns>The base address of the new table.</returns>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <remarks>
        ///     The remaining words and the stack slots are initialized before they are first read.
        /// </remarks>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static uint* AllocateTable(int capacity, int issuedWords)
        {
            var words = NativeMemoryAllocator.AlignedAlloc<uint>(Usize.FromI32Unchecked(capacity << 1));
            if (issuedWords != 0)
            {
                var bytes = Usize.FromI32Unchecked(issuedWords).WrappingMul(Usize.FromI32Unchecked(Unsafe.SizeOf<uint>()));
                UnsafeUtilities.Set(ref Unsafe.AsRef<byte>(words), U8.FromI32Unchecked(0), bytes);
            }

            return words;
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

            NativeMemoryAllocator.AlignedFree(state->Words);
            NativeMemoryAllocator.AlignedFree(state);
        }

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public bool Equals(NativeDynamicIndexPool other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public override bool Equals(object? obj) => obj is NativeDynamicIndexPool other && other.Equals(this);

        /// <summary>
        ///     Returns the hash code for this instance.
        /// </summary>
        /// <returns>The hash code for this instance.</returns>
        public override int GetHashCode() => NativeHashCode.GetHashCode(this);

        /// <summary>
        ///     Returns the string representation of this instance.
        /// </summary>
        /// <returns>The string representation of this instance.</returns>
        public override string ToString() => "NativeDynamicIndexPool";

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(NativeDynamicIndexPool left, NativeDynamicIndexPool right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(NativeDynamicIndexPool left, NativeDynamicIndexPool right) => !left.Equals(right);

        /// <summary>
        ///     The shared bitmap storage and its cursors.
        /// </summary>
        /// <remarks>
        ///     <see cref="Words" /> points to <see cref="Capacity" /> bitmap words followed by
        ///     <see cref="Capacity" /> slots that hold a stack of queued non-full words. On 64-bit targets the
        ///     cached word keeps its free slots in <see cref="CurrentFree" /> and its table entry is zero.
        /// </remarks>
        [StructLayout(LayoutKind.Sequential)]
        private struct State
        {
            /// <summary>
            ///     The bitmap words followed by the stack of queued non-full words.
            /// </summary>
            public uint* Words;

            /// <summary>
            ///     The capacity of the word table in words.
            /// </summary>
            public int Capacity;

            /// <summary>
            ///     The number of bitmap words initialized so far.
            /// </summary>
            public int Initialized;

            /// <summary>
            ///     The number of queued non-full words held by the stack.
            /// </summary>
            public int Available;

            /// <summary>
            ///     The cached bitmap word index on 64-bit, or its one-based table index on 32-bit.
            /// </summary>
            public int Current;

            /// <summary>
            ///     The available slots in the cached word on 64-bit, where its table entry is zero.
            /// </summary>
            public uint CurrentFree;

            /// <summary>
            ///     Initializes the pool before its table is allocated.
            /// </summary>
            /// <param name="capacity">The number of bitmap words reserved for the first table allocation.</param>
            private State(int capacity)
            {
                this = default;
                Capacity = capacity;
            }

            /// <summary>
            ///     Creates an empty state with the specified initial table capacity.
            /// </summary>
            /// <param name="capacity">The number of bitmap words reserved for the first table allocation.</param>
            /// <returns>The initialized pool state.</returns>
            public static State Create(int capacity) => new(capacity);
        }
    }
}