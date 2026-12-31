using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using static NativeCollections.PaddingHelpers;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Represents a paged linear allocator that supports concurrent allocation and release.
    /// </summary>
    /// <remarks>
    ///     Multiple threads may allocate and free blocks concurrently on the same allocator.
    ///     A block may be freed only after its allocation has returned and all accesses to it have ended.
    ///     For blocks smaller than the standard page size, allocation tries a cache-line-aligned shard.
    ///     A busy shard is skipped. If all shards are busy, the request uses dedicated backing storage.
    ///     Blocks can be freed in any order.
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    [NativeCollection(FromType.Community | FromType.C)]
    public readonly unsafe struct NativeConcurrentLinearAllocator : IIsCreated, IDisposable, IEquatable<NativeConcurrentLinearAllocator>
    {
        /// <summary>
        ///     The default size of a standard backing page in bytes.
        /// </summary>
        private const nuint DEFAULT_PAGE_BYTES = 64 * 1024;

        /// <summary>
        ///     The number of allocation shards.
        /// </summary>
        private const uint SHARD_COUNT = 16U;

        /// <summary>
        ///     The mask used to select a shard.
        /// </summary>
        private const uint SHARD_MASK = SHARD_COUNT - 1U;

        /// <summary>
        ///     The shared array of allocation shards.
        /// </summary>
        private readonly Shard* _shards;

        /// <summary>
        ///     Initializes the allocator with its shard storage.
        /// </summary>
        /// <param name="shards">The initialized shards.</param>
        private NativeConcurrentLinearAllocator(Shard* shards) => _shards = shards;

        /// <summary>
        ///     Creates a linear allocator with the specified standard page size.
        /// </summary>
        /// <param name="initialCapacity">The standard backing page size in bytes, including metadata, or zero to use 64 KiB.</param>
        /// <returns>The initialized allocator.</returns>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static NativeConcurrentLinearAllocator Create(nuint initialCapacity = 0)
        {
            var alignment = Usize.FromI32Unchecked(CACHE_LINE_SIZE);
            var bytes = alignment.WrappingMul(Usize.FromU32Unchecked(SHARD_COUNT));
            var shards = (Shard*)NativeMemoryAllocator.AlignedAllocZeroed(bytes, alignment);
            var pageBytes = initialCapacity == Usize.FromI32Unchecked(0) ? DEFAULT_PAGE_BYTES : initialCapacity;
            var emptyShard = Shard.Create(pageBytes);
            for (var index = 0U; index < SHARD_COUNT; index = index.WrappingAdd(1U))
                Unsafe.AsRef<Shard>(UnsafeHelpers.Add<Shard>(shards, Isize.FromU32Unchecked(index))) = emptyShard;

            return new NativeConcurrentLinearAllocator(shards);
        }

        /// <summary>
        ///     Allocates aligned storage for unmanaged elements.
        /// </summary>
        /// <param name="elementCount">The number of elements. Zero still reserves storage.</param>
        /// <typeparam name="T">The unmanaged element type.</typeparam>
        /// <returns>The address of the allocated storage.</returns>
        /// <exception cref="OverflowException">
        ///     Thrown when calculating the element byte count overflows a native unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when calculating the page size including the header and alignment padding overflows a native unsigned
        ///     integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when using the built-in native allocator and the required byte count plus alignment
        ///     and allocation metadata exceeds the maximum native-sized unsigned value in the .NET Standard 2.1
        ///     or .NET 5 builds.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when using the built-in native allocator and the required allocation size is representable as a
        ///     native-sized unsigned value but exceeds the maximum native-sized signed value in the .NET Standard 2.1
        ///     or .NET 5 builds.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        /// <remarks>The contents of the returned storage are unspecified.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T* AlignedAlloc<T>(nuint elementCount) where T : unmanaged
        {
            var byteCount = elementCount * Usize.FromI32Unchecked(Unsafe.SizeOf<T>());
            return (T*)AlignedAlloc(byteCount, UnsafeUtilities.AlignOf<T>());
        }

        /// <summary>
        ///     Allocates aligned storage for unmanaged elements and clears the requested bytes.
        /// </summary>
        /// <param name="elementCount">The number of elements. Zero reserves storage and performs no writes.</param>
        /// <typeparam name="T">The unmanaged element type.</typeparam>
        /// <returns>The address of the allocated storage.</returns>
        /// <exception cref="OverflowException">
        ///     Thrown when calculating the element byte count overflows a native unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when calculating the page size including the header and alignment padding overflows a native unsigned
        ///     integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when using the built-in native allocator and the required byte count plus alignment
        ///     and allocation metadata exceeds the maximum native-sized unsigned value in the .NET Standard 2.1
        ///     or .NET 5 builds.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when using the built-in native allocator and the required allocation size is representable as a
        ///     native-sized unsigned value but exceeds the maximum native-sized signed value in the .NET Standard 2.1
        ///     or .NET 5 builds.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T* AlignedAllocZeroed<T>(nuint elementCount) where T : unmanaged
        {
            var byteCount = elementCount * Usize.FromI32Unchecked(Unsafe.SizeOf<T>());
            return (T*)AlignedAllocZeroed(byteCount, UnsafeUtilities.AlignOf<T>());
        }

        /// <summary>
        ///     Allocates aligned unmanaged storage.
        /// </summary>
        /// <param name="byteCount">The requested byte count. Zero still reserves storage.</param>
        /// <param name="alignment">The required non-zero power-of-two alignment in bytes.</param>
        /// <returns>The address of the allocated storage.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown when <paramref name="alignment" /> is zero.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when <paramref name="alignment" /> is non-zero and is not a power of two.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when adding the page header and alignment padding to the requested byte count overflows a native unsigned
        ///     integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when using the built-in native allocator and the required byte count plus alignment
        ///     and allocation metadata exceeds the maximum native-sized unsigned value in the .NET Standard 2.1
        ///     or .NET 5 builds.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when using the built-in native allocator and the required allocation size is representable as a
        ///     native-sized unsigned value but exceeds the maximum native-sized signed value in the .NET Standard 2.1
        ///     or .NET 5 builds.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        /// <remarks>The contents of the returned storage are unspecified.</remarks>
        public void* AlignedAlloc(nuint byteCount, nuint alignment)
        {
            ThrowHelpers.ThrowIfAlignmentNotBePow2(alignment, ExceptionArgument.alignment);
            var one = Usize.FromI32Unchecked(1);
            var size = MathHelpers.Max(byteCount, one);
            var mask = MathHelpers.Max(alignment, Usize.FromI32Unchecked(Unsafe.SizeOf<nuint>())).WrappingSub(one);
            var shards = _shards;
            var start = U32.FromI32Unchecked(Environment.CurrentManagedThreadId) & SHARD_MASK;
            var shard = UnsafeHelpers.Add<Shard>(shards, Isize.FromU32Unchecked(start));
            if (size >= shard->State.PageBytes)
                return AllocateDedicated(size, mask);

            if (shard->Claim.Exchange(1U) == 0U)
                return AllocateClaimed(shard, size, mask);

            return AllocateContended(shards, start, size, mask);
        }

        /// <summary>
        ///     Allocates aligned unmanaged storage and clears the requested bytes.
        /// </summary>
        /// <param name="byteCount">The requested byte count. Zero reserves storage and performs no writes.</param>
        /// <param name="alignment">The required non-zero power-of-two alignment in bytes.</param>
        /// <returns>The address of the allocated storage.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown when <paramref name="alignment" /> is zero.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when <paramref name="alignment" /> is non-zero and is not a power of two.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when adding the page header and alignment padding to the requested byte count overflows a native unsigned
        ///     integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when using the built-in native allocator and the required byte count plus alignment
        ///     and allocation metadata exceeds the maximum native-sized unsigned value in the .NET Standard 2.1
        ///     or .NET 5 builds.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when using the built-in native allocator and the required allocation size is representable as a
        ///     native-sized unsigned value but exceeds the maximum native-sized signed value in the .NET Standard 2.1
        ///     or .NET 5 builds.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        public void* AlignedAllocZeroed(nuint byteCount, nuint alignment)
        {
            var ptr = AlignedAlloc(byteCount, alignment);
            UnsafeUtilities.Set(ref Unsafe.AsRef<byte>(ptr), U8.FromI32Unchecked(0), byteCount);
            return ptr;
        }

        /// <summary>
        ///     Frees a live block allocated by this allocator.
        /// </summary>
        /// <param name="ptr">The original address of a block whose accesses have finished.</param>
        /// <remarks>May be called concurrently with allocation calls and with frees of other blocks.</remarks>
        public void AlignedFree(void* ptr)
        {
            var prefix = UnsafeHelpers.SubtractByteOffset<nuint>(ptr, Isize.FromI32Unchecked(Unsafe.SizeOf<nuint>()));
            Release((Page*)Unsafe.AsRef<nuint>(prefix), Usize.FromI32Unchecked(1));
        }

        /// <summary>
        ///     Searches the remaining shards once before using a dedicated allocation.
        /// </summary>
        /// <param name="shards">The shard array.</param>
        /// <param name="start">The index of the unavailable preferred shard.</param>
        /// <param name="size">The non-zero number of bytes to reserve.</param>
        /// <param name="mask">The effective alignment minus one.</param>
        /// <returns>The aligned block address.</returns>
        /// <exception cref="OverflowException">
        ///     Thrown when adding the page header and alignment padding to the requested byte count overflows a native unsigned
        ///     integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when using the built-in native allocator and the required byte count plus alignment
        ///     and allocation metadata exceeds the maximum native-sized unsigned value in the .NET Standard 2.1
        ///     or .NET 5 builds.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when using the built-in native allocator and the required allocation size is representable as a
        ///     native-sized unsigned value but exceeds the maximum native-sized signed value in the .NET Standard 2.1
        ///     or .NET 5 builds.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void* AllocateContended(Shard* shards, uint start, nuint size, nuint mask)
        {
            for (var offset = 1U; offset < SHARD_COUNT; offset = offset.WrappingAdd(1U))
            {
                var index = start.WrappingAdd(offset) & SHARD_MASK;
                var shard = UnsafeHelpers.Add<Shard>(shards, Isize.FromU32Unchecked(index));
                if (shard->Claim.Load(Ordering.Relaxed) == 0U && shard->Claim.CompareExchange(1U, 0U) == 0U)
                    return AllocateClaimed(shard, size, mask);
            }

            return AllocateDedicated(size, mask);
        }

        /// <summary>
        ///     Allocates from the claimed shard and releases the claim on exit.
        /// </summary>
        /// <param name="shard">The claimed shard.</param>
        /// <param name="size">The non-zero number of bytes to reserve.</param>
        /// <param name="mask">The effective alignment minus one.</param>
        /// <returns>The aligned block address.</returns>
        /// <exception cref="OverflowException">
        ///     Thrown when adding the page header and alignment padding to the requested byte count overflows a native unsigned
        ///     integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when using the built-in native allocator and the required byte count plus alignment
        ///     and allocation metadata exceeds the maximum native-sized unsigned value in the .NET Standard 2.1
        ///     or .NET 5 builds.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when using the built-in native allocator and the required allocation size is representable as a
        ///     native-sized unsigned value but exceeds the maximum native-sized signed value in the .NET Standard 2.1
        ///     or .NET 5 builds.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void* AllocateClaimed(Shard* shard, nuint size, nuint mask)
        {
            var state = &shard->State;
            var page = state->Current;
            if (page != null)
            {
                var result = Reserve(page, state->PageBytes, ref state->Cursor, size, mask);
                if (result != null)
                {
                    state->UnusedReferences = state->UnusedReferences.WrappingSub(Usize.FromI32Unchecked(1));
                    shard->Claim.Store(0U, Ordering.Release);
                    return result;
                }
            }

            return RefillClaimed(shard, size, mask);
        }

        /// <summary>
        ///     Refills a claimed shard and releases its claim even if allocation fails.
        /// </summary>
        /// <param name="shard">The claimed shard.</param>
        /// <param name="size">The non-zero number of bytes to reserve.</param>
        /// <param name="mask">The effective alignment minus one.</param>
        /// <returns>The aligned block address.</returns>
        /// <exception cref="OverflowException">
        ///     Thrown when adding the page header and alignment padding to the requested byte count overflows a native unsigned
        ///     integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when using the built-in native allocator and the required byte count plus alignment
        ///     and allocation metadata exceeds the maximum native-sized unsigned value in the .NET Standard 2.1
        ///     or .NET 5 builds.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when using the built-in native allocator and the required allocation size is representable as a
        ///     native-sized unsigned value but exceeds the maximum native-sized signed value in the .NET Standard 2.1
        ///     or .NET 5 builds.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void* RefillClaimed(Shard* shard, nuint size, nuint mask)
        {
            try
            {
                return Refill(&shard->State, size, mask);
            }
            finally
            {
                shard->Claim.Store(0U, Ordering.Release);
            }
        }

        /// <summary>
        ///     Performs application-defined tasks associated with
        ///     freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        public void Dispose()
        {
            var shards = _shards;
            if (shards == null)
                return;

            for (var index = 0U; index < SHARD_COUNT; index = index.WrappingAdd(1U))
            {
                var state = &UnsafeHelpers.Add<Shard>(shards, Isize.FromU32Unchecked(index))->State;
                if (state->Current != null)
                    Release(state->Current, state->UnusedReferences);
            }

            NativeMemoryAllocator.AlignedFree(shards);
        }

        /// <summary>
        ///     Gets a value that indicates whether this has been allocated or initialized.
        /// </summary>
        public bool IsCreated => _shards != null;

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public bool Equals(NativeConcurrentLinearAllocator other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public override bool Equals(object? obj) => obj is NativeConcurrentLinearAllocator other && other.Equals(this);

        /// <summary>
        ///     Returns the hash code for this instance.
        /// </summary>
        /// <returns>The hash code for this instance.</returns>
        public override int GetHashCode() => NativeHashCode.GetHashCode(this);

        /// <summary>
        ///     Returns the string representation of this instance.
        /// </summary>
        /// <returns>The string representation of this instance.</returns>
        public override string ToString() => "NativeConcurrentLinearAllocator";

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(NativeConcurrentLinearAllocator left, NativeConcurrentLinearAllocator right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(NativeConcurrentLinearAllocator left, NativeConcurrentLinearAllocator right) => !left.Equals(right);

        /// <summary>
        ///     Reserves aligned storage and writes its owning page address immediately before the block.
        /// </summary>
        /// <param name="page">The page to allocate from.</param>
        /// <param name="capacity">The total backing allocation size in bytes.</param>
        /// <param name="cursor">The next available byte offset from the page base. Advances only on success.</param>
        /// <param name="size">The non-zero number of bytes to reserve.</param>
        /// <param name="mask">The effective alignment minus one.</param>
        /// <returns>The aligned block address, or null if the remaining space is insufficient.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void* Reserve(Page* page, nuint capacity, ref nuint cursor, nuint size, nuint mask)
        {
            var prefixBytes = Usize.FromI32Unchecked(Unsafe.SizeOf<nuint>());
            var remaining = capacity.WrappingSub(cursor);
            var start = cursor.WrappingAdd(prefixBytes);
            var address = Usize.FromPtrUnchecked(page);
            var padding = address.WrappingAdd(start).WrappingNeg() & mask;
            var overhead = prefixBytes.WrappingAdd(padding);
            if (overhead > remaining || size > remaining.WrappingSub(overhead))
                return null;

            var offset = start.WrappingAdd(padding);
            var prefix = UnsafeHelpers.AddByteOffset<nuint>(page, Isize.FromUsizeUnchecked(offset.WrappingSub(prefixBytes)));
            Unsafe.AsRef<nuint>(prefix) = Usize.FromPtrUnchecked(page);
            cursor = offset.WrappingAdd(size);
            return UnsafeHelpers.AddByteOffset(page, Isize.FromUsizeUnchecked(offset));
        }

        /// <summary>
        ///     Allocates a block with independently reclaimable backing storage.
        /// </summary>
        /// <param name="size">The non-zero number of bytes to reserve.</param>
        /// <param name="mask">The effective alignment minus one.</param>
        /// <returns>The aligned block address.</returns>
        /// <exception cref="OverflowException">
        ///     Thrown when adding the page header and alignment padding to the requested byte count overflows a native unsigned
        ///     integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when using the built-in native allocator and the required byte count plus alignment
        ///     and allocation metadata exceeds the maximum native-sized unsigned value in the .NET Standard 2.1
        ///     or .NET 5 builds.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when using the built-in native allocator and the required allocation size is representable as a
        ///     native-sized unsigned value but exceeds the maximum native-sized signed value in the .NET Standard 2.1
        ///     or .NET 5 builds.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void* AllocateDedicated(nuint size, nuint mask)
        {
            var cursor = Usize.FromI32Unchecked(Unsafe.SizeOf<Page>());
            var overhead = cursor.WrappingAdd(Usize.FromI32Unchecked(Unsafe.SizeOf<nuint>())).WrappingAdd(mask);
            var capacity = overhead + size;
            var page = (Page*)NativeMemoryAllocator.AlignedAlloc(capacity, UnsafeUtilities.AlignOf<Page>());
            Unsafe.AsRef<Page>(page) = Page.Create(Usize.FromI32Unchecked(1));
            return Reserve(page, capacity, ref cursor, size, mask);
        }

        /// <summary>
        ///     Allocates from a reset current page, a new standard page, or a dedicated allocation.
        /// </summary>
        /// <param name="state">The allocator state, accessed by the allocation caller.</param>
        /// <param name="size">The non-zero number of bytes to reserve.</param>
        /// <param name="mask">The effective alignment minus one.</param>
        /// <returns>The aligned block address.</returns>
        /// <exception cref="OverflowException">
        ///     Thrown when adding the page header and alignment padding to the requested byte count overflows a native unsigned
        ///     integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when using the built-in native allocator and the required byte count plus alignment
        ///     and allocation metadata exceeds the maximum native-sized unsigned value in the .NET Standard 2.1
        ///     or .NET 5 builds.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when using the built-in native allocator and the required allocation size is representable as a
        ///     native-sized unsigned value but exceeds the maximum native-sized signed value in the .NET Standard 2.1
        ///     or .NET 5 builds.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        /// <remarks>A dedicated allocation leaves the current standard page in place.</remarks>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void* Refill(State* state, nuint size, nuint mask)
        {
            var one = Usize.FromI32Unchecked(1);
            var first = Usize.FromI32Unchecked(Unsafe.SizeOf<Page>());
            var current = state->Current;
            var budget = ~Usize.FromI32Unchecked(0);
            var unused = state->UnusedReferences;
            if (current != null && current->References.Load(Ordering.Acquire) == unused)
            {
                var reset = first;
                var reused = Reserve(current, state->PageBytes, ref reset, size, mask);
                if (reused != null)
                {
                    current->References.Store(budget, Ordering.Relaxed);
                    state->UnusedReferences = budget.WrappingSub(one);
                    state->Cursor = reset;
                    return reused;
                }
            }

            var overhead = first.WrappingAdd(Usize.FromI32Unchecked(Unsafe.SizeOf<nuint>())).WrappingAdd(mask);
            var required = overhead + size;
            var dedicated = required > state->PageBytes;
            var capacity = dedicated ? required : state->PageBytes;
            var page = (Page*)NativeMemoryAllocator.AlignedAlloc(capacity, UnsafeUtilities.AlignOf<Page>());
            Unsafe.AsRef<Page>(page) = Page.Create(dedicated ? one : budget);
            var cursor = first;
            var result = Reserve(page, capacity, ref cursor, size, mask);
            if (!dedicated)
            {
                state->Current = page;
                state->Cursor = cursor;
                state->UnusedReferences = budget.WrappingSub(one);
                if (current != null)
                    Release(current, unused);
            }

            return result;
        }

        /// <summary>
        ///     Drops references and releases the backing page if the count reaches zero.
        /// </summary>
        /// <param name="page">The referenced page.</param>
        /// <param name="count">The number of references to drop.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void Release(Page* page, nuint count)
        {
            if (page->References.Sub(count) == Usize.FromI32Unchecked(0))
                NativeMemoryAllocator.AlignedFree(page);
        }

        /// <summary>
        ///     Stores the state used by the allocation call that owns the shard.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct State
        {
            /// <summary>
            ///     The page used for standard allocations, or null before the first standard allocation.
            /// </summary>
            public Page* Current;

            /// <summary>
            ///     The next available byte offset from the current page base.
            /// </summary>
            public nuint Cursor;

            /// <summary>
            ///     The current page references reserved for future allocations and returned together on retirement.
            /// </summary>
            public nuint UnusedReferences;

            /// <summary>
            ///     The size of a standard backing page in bytes, including metadata.
            /// </summary>
            public readonly nuint PageBytes;

            /// <summary>
            ///     Initializes the page size and starts without an active page.
            /// </summary>
            /// <param name="pageBytes">The size of a standard backing page in bytes, including metadata.</param>
            private State(nuint pageBytes)
            {
                this = default;
                PageBytes = pageBytes;
            }

            /// <summary>
            ///     Creates the page allocation state for an empty shard.
            /// </summary>
            /// <param name="pageBytes">The size of a standard backing page in bytes, including metadata.</param>
            /// <returns>The initialized allocation state.</returns>
            public static State Create(nuint pageBytes) => new(pageBytes);
        }

        /// <summary>
        ///     Stores the metadata preceding the storage within a backing allocation.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct Page
        {
            /// <summary>
            ///     The live block references plus the unused allocation references while the page is current.
            /// </summary>
            public UnsafeAtomicUsize References;

            /// <summary>
            ///     Initializes the reference count before the page is used.
            /// </summary>
            /// <param name="references">The initial reference count, including any reserved allocation references.</param>
            private Page(UnsafeAtomicUsize references) => References = references;

            /// <summary>
            ///     Creates a page header with the specified reference count.
            /// </summary>
            /// <param name="references">The initial reference count, including any reserved allocation references.</param>
            /// <returns>The initialized page header.</returns>
            public static Page Create(nuint references) => new(UnsafeAtomicUsize.Create(references));
        }

        /// <summary>
        ///     Stores one independently claimed allocation lane.
        /// </summary>
        [StructLayout(LayoutKind.Sequential, Size = CACHE_LINE_SIZE)]
        private struct Shard
        {
            /// <summary>
            ///     The exclusive claim on the shard's allocation cursor.
            /// </summary>
            public UnsafeAtomicU32 Claim;

            /// <summary>
            ///     The page cursor and reference accounting used while this shard is claimed.
            /// </summary>
            public State State;

            /// <summary>
            ///     Initializes an unclaimed shard.
            /// </summary>
            /// <param name="state">The initialized allocation state.</param>
            private Shard(State state)
            {
                Claim = default;
                State = state;
            }

            /// <summary>
            ///     Creates an empty allocation shard.
            /// </summary>
            /// <param name="pageBytes">The size of a standard backing page in bytes, including metadata.</param>
            /// <returns>The initialized shard.</returns>
            public static Shard Create(nuint pageBytes) => new(State.Create(pageBytes));
        }
    }
}