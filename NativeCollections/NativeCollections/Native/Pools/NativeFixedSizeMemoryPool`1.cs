using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Represents a fixed-capacity pool of reusable unmanaged blocks.
    /// </summary>
    /// <typeparam name="T">The unmanaged element type of each block.</typeparam>
    /// <remarks>
    ///     All blocks are initially available. Rental order is unspecified. Reset invalidates outstanding rentals.
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    [NativeCollection(FromType.None)]
    public readonly unsafe struct NativeFixedSizeMemoryPool<T> : IIsCreated, IDisposable, IEquatable<NativeFixedSizeMemoryPool<T>> where T : unmanaged
    {
        /// <summary>
        ///     The base-two logarithm of the number of bits in a bitmap word.
        /// </summary>
        private const int WORD_SHIFT = 5;

        /// <summary>
        ///     The number of bits in a bitmap word.
        /// </summary>
        private const int WORD_BITS = 1 << WORD_SHIFT;

        /// <summary>
        ///     The mask for a bit position within a bitmap word.
        /// </summary>
        private const int WORD_MASK = WORD_BITS - 1;

        /// <summary>
        ///     The start of the element storage and backing allocation.
        /// </summary>
        private readonly T* _buffer;

        /// <summary>
        ///     The leaf words followed by the optional hint and directory.
        /// </summary>
        private readonly uint* _words;

        /// <summary>
        ///     The number of blocks.
        /// </summary>
        private readonly int _capacity;

        /// <summary>
        ///     The number of internal nodes in the implicit directory tree.
        /// </summary>
        private readonly int _directoryCount;

        /// <summary>
        ///     Initializes a pool over its element storage and bitmap.
        /// </summary>
        /// <param name="buffer">The start of the element storage and backing allocation.</param>
        /// <param name="words">The leaf words followed by the hint and directory.</param>
        /// <param name="capacity">The number of blocks.</param>
        /// <param name="directoryCount">The number of internal nodes in the implicit directory tree.</param>
        private NativeFixedSizeMemoryPool(T* buffer, uint* words, int capacity, int directoryCount)
        {
            _buffer = buffer;
            _words = words;
            _capacity = capacity;
            _directoryCount = directoryCount;
        }

        /// <summary>
        ///     Creates a fixed-size memory pool with all blocks initially available.
        /// </summary>
        /// <param name="capacity">The requested number of blocks. The minimum effective capacity is two.</param>
        /// <returns>The initialized pool.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="capacity" /> is negative.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when the byte count required for the blocks exceeds the maximum native-sized
        ///     unsigned value.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when rounding the representable block-storage byte count up to the bitmap
        ///     alignment exceeds the maximum native-sized unsigned value.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when adding the occupancy bitmap storage to the representable aligned
        ///     block-storage size exceeds the maximum native-sized unsigned value.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when using the built-in native allocator and the required byte count plus alignment and
        ///     allocation metadata exceeds the maximum native-sized unsigned value in the .NET Standard 2.1 or .NET 5
        ///     builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when using the built-in native allocator and the required allocation size is representable as a
        ///     native-sized unsigned value but exceeds the maximum native-sized signed value in the .NET Standard 2.1
        ///     or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        public static NativeFixedSizeMemoryPool<T> Create(int capacity)
        {
            ThrowHelpers.ThrowIfNegative(capacity, ExceptionArgument.capacity);
            capacity = Math.Max(capacity, 2);
            var wordCount = I32.FromU32Unchecked(U32.FromI32Unchecked(capacity).WrappingAdd(U32.FromI32Unchecked(WORD_MASK)) >> WORD_SHIFT);
            var tailWords = wordCount.WrappingSub(1);
            var directoryCount = 0;
            for (var width = 1; width < tailWords; width <<= WORD_SHIFT)
                directoryCount = directoryCount.WrappingAdd(width);

            var alignment = MathHelpers.Max(UnsafeUtilities.AlignOf<T>(), UnsafeUtilities.AlignOf<uint>());
            var payloadBytes = Usize.FromI32Unchecked(capacity) * Usize.FromI32Unchecked(Unsafe.SizeOf<T>());
            var bitmapOffset = UnsafeUtilities.AlignUp(payloadBytes, UnsafeUtilities.AlignOf<uint>());
            var storageBytes = Usize.FromI32Unchecked(GetStorageWords(wordCount, directoryCount)).WrappingMul(Usize.FromI32Unchecked(Unsafe.SizeOf<uint>()));
            var buffer = (T*)NativeMemoryAllocator.AlignedAlloc(bitmapOffset + storageBytes, alignment);
            var words = UnsafeHelpers.AddByteOffset<uint>(buffer, Isize.FromUsizeUnchecked(bitmapOffset));
            var pool = new NativeFixedSizeMemoryPool<T>(buffer, words, capacity, directoryCount);
            pool.Reset();
            return pool;
        }

        /// <summary>
        ///     Gets a value that indicates whether this has been allocated or initialized.
        /// </summary>
        public bool IsCreated => _buffer != null;

        /// <summary>
        ///     Gets the total number of blocks.
        /// </summary>
        public int Capacity => _capacity;

        /// <summary>
        ///     Makes all blocks available and invalidates outstanding rentals.
        /// </summary>
        public void Reset()
        {
            if (_capacity == 0)
                return;

            var wordCount = I32.FromU32Unchecked(U32.FromI32Unchecked(_capacity).WrappingAdd(U32.FromI32Unchecked(WORD_MASK)) >> WORD_SHIFT);
            var tailWords = wordCount.WrappingSub(1);
            var remainder = _capacity & WORD_MASK;
            var last = remainder == 0 ? uint.MaxValue : (1U << remainder).WrappingSub(1U);
            if (wordCount == 1)
            {
                Unsafe.AsRef<uint>(_words) = last;
                return;
            }

            var storageWords = GetStorageWords(wordCount, _directoryCount);
            UnsafeUtilities.Set(ref Unsafe.AsRef<byte>(_words), byte.MaxValue, Usize.FromI32Unchecked(storageWords).WrappingMul(Usize.FromI32Unchecked(Unsafe.SizeOf<uint>())));
            Unsafe.Add(ref Unsafe.AsRef<uint>(_words), Isize.FromI32Unchecked(tailWords)) = last;
            if (_directoryCount == 0)
                return;

            Unsafe.Add(ref Unsafe.AsRef<uint>(_words), Isize.FromI32Unchecked(wordCount)) = 0U;
            var directory = UnsafeHelpers.Add<uint>(_words, Isize.FromI32Unchecked(wordCount.WrappingAdd(1)));
            var nodes = tailWords;
            var start = _directoryCount;
            while (start != 0)
            {
                var endBits = nodes & WORD_MASK;
                nodes = nodes.WrappingAdd(WORD_MASK) >> WORD_SHIFT;
                var width = start.WrappingSub(1) >> WORD_SHIFT;
                if (endBits != 0)
                {
                    var lastNode = width.WrappingAdd(nodes.WrappingSub(1));
                    Unsafe.Add(ref Unsafe.AsRef<uint>(directory), Isize.FromI32Unchecked(lastNode)) = (1U << endBits).WrappingSub(1U);
                }

                start = width;
            }
        }

        /// <summary>
        ///     Calculates the bitmap allocation including the optional directory and hint.
        /// </summary>
        /// <param name="wordCount">The number of leaf words.</param>
        /// <param name="directoryCount">The number of logical directory nodes.</param>
        /// <returns>The number of stored words.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int GetStorageWords(int wordCount, int directoryCount)
        {
            if (directoryCount == 0)
                return wordCount;

            var lastLevel = directoryCount.WrappingSub(1) >> WORD_SHIFT;
            var lastLevelCount = wordCount.WrappingSub(1).WrappingAdd(WORD_MASK) >> WORD_SHIFT;
            return wordCount.WrappingAdd(lastLevel).WrappingAdd(lastLevelCount).WrappingAdd(1);
        }

        /// <summary>
        ///     Attempts to retrieve a single block from the pool.
        /// </summary>
        /// <param name="ptr">The rented block on success, or null on failure.</param>
        /// <returns>Whether a block was rented.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryRent(out T* ptr)
        {
            if (_capacity != 0)
            {
                ref var first = ref Unsafe.AsRef<uint>(_words);
                var free = first;
                if (free != 0U)
                {
                    first = free & free.WrappingSub(1U);
                    ptr = UnsafeHelpers.Add<T>(_buffer, Isize.FromI32Unchecked(BitOperationsHelpers.TrailingZeroCount(free)));
                    return true;
                }

                if (_capacity > WORD_BITS && TryRentTail(out var index))
                {
                    ptr = UnsafeHelpers.Add<T>(_buffer, Isize.FromI32Unchecked(index));
                    return true;
                }
            }

            ptr = null;
            return false;
        }

        /// <summary>
        ///     Attempts to return a block rented from this pool.
        /// </summary>
        /// <param name="ptr">The pointer to the start of the rented block.</param>
        /// <returns>Whether the block became available.</returns>
        /// <remarks>Foreign, interior, and already available block pointers are rejected.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryReturn(T* ptr)
        {
            var byteOffset = Usize.FromIsizeUnchecked(UnsafeHelpers.ByteOffset(_buffer, ptr));
            var elementSize = Usize.FromI32Unchecked(Unsafe.SizeOf<T>());
            var slot = byteOffset / elementSize;
            var elementMask = elementSize.WrappingSub(Usize.FromI32Unchecked(1));
            var misaligned = Environment.Is64BitProcess && (elementSize & elementMask) == Usize.FromI32Unchecked(0) ? (byteOffset & elementMask) != Usize.FromI32Unchecked(0) : slot.WrappingMul(elementSize) != byteOffset;
            if (slot >= Usize.FromI32Unchecked(_capacity) || misaligned)
                return false;

            var index = I32.FromUsizeUnchecked(slot);
            var wordIndex = index >> WORD_SHIFT;
            ref var leaf = ref Unsafe.Add(ref Unsafe.AsRef<uint>(_words), Isize.FromI32Unchecked(wordIndex));
            var free = leaf;
            var mask = 1U << (index & WORD_MASK);
            if ((free & mask) != 0U)
                return false;

            leaf = free | mask;
            if (free == 0U && wordIndex != 0 && _directoryCount != 0)
                PublishLeaf(wordIndex);

            return true;
        }

        /// <summary>
        ///     Rents a block index beyond the first leaf, using the cached node index or the directory.
        /// </summary>
        /// <param name="index">The rented index on success, or zero on failure.</param>
        /// <returns>Whether an index was rented.</returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool TryRentTail(out int index)
        {
            var wordCount = I32.FromU32Unchecked(U32.FromI32Unchecked(_capacity).WrappingAdd(U32.FromI32Unchecked(WORD_MASK)) >> WORD_SHIFT);
            var hintAddress = UnsafeHelpers.Add<uint>(_words, Isize.FromI32Unchecked(wordCount));
            var directory = UnsafeHelpers.Add<uint>(hintAddress, Isize.FromI32Unchecked(1));
            var nodeIndex = _directoryCount == 0 ? 0 : Unsafe.AsRef<int>(hintAddress);
            while (nodeIndex < _directoryCount)
            {
                var candidates = Unsafe.Add(ref Unsafe.AsRef<uint>(directory), Isize.FromI32Unchecked(nodeIndex));
                if (candidates == 0U)
                {
                    index = default;
                    return false;
                }

                nodeIndex = (nodeIndex << WORD_SHIFT).WrappingAdd(BitOperationsHelpers.TrailingZeroCount(candidates)).WrappingAdd(1);
            }

            var wordIndex = nodeIndex.WrappingSub(_directoryCount).WrappingAdd(1);
            ref var leaf = ref Unsafe.Add(ref Unsafe.AsRef<uint>(_words), Isize.FromI32Unchecked(wordIndex));
            var free = leaf;
            if (free == 0U)
            {
                index = default;
                return false;
            }

            var next = free & free.WrappingSub(1U);
            leaf = next;
            index = (wordIndex << WORD_SHIFT) | BitOperationsHelpers.TrailingZeroCount(free);
            if (_directoryCount != 0)
            {
                Unsafe.AsRef<int>(hintAddress) = next == 0U ? 0 : nodeIndex;
                if (next == 0U)
                {
                    while (true)
                    {
                        nodeIndex = nodeIndex.WrappingSub(1);
                        var mask = 1U << (nodeIndex & WORD_MASK);
                        nodeIndex >>= WORD_SHIFT;
                        ref var entry = ref Unsafe.Add(ref Unsafe.AsRef<uint>(directory), Isize.FromI32Unchecked(nodeIndex));
                        entry &= ~mask;

                        if (entry != 0U || nodeIndex == 0)
                            break;
                    }
                }
            }

            return true;
        }

        /// <summary>
        ///     Records a newly available leaf and propagates availability through empty ancestors.
        /// </summary>
        /// <param name="wordIndex">The index of the leaf that gained an available slot.</param>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private void PublishLeaf(int wordIndex)
        {
            var wordCount = I32.FromU32Unchecked(U32.FromI32Unchecked(_capacity).WrappingAdd(U32.FromI32Unchecked(WORD_MASK)) >> WORD_SHIFT);
            var hintAddress = UnsafeHelpers.Add<uint>(_words, Isize.FromI32Unchecked(wordCount));
            var directory = UnsafeHelpers.Add<uint>(hintAddress, Isize.FromI32Unchecked(1));
            var nodeIndex = _directoryCount.WrappingAdd(wordIndex.WrappingSub(1));
            Unsafe.AsRef<int>(hintAddress) = nodeIndex;
            while (true)
            {
                nodeIndex = nodeIndex.WrappingSub(1);
                var mask = 1U << (nodeIndex & WORD_MASK);
                nodeIndex >>= WORD_SHIFT;
                ref var entry = ref Unsafe.Add(ref Unsafe.AsRef<uint>(directory), Isize.FromI32Unchecked(nodeIndex));
                var before = entry;
                entry = before | mask;

                if (before != 0U || nodeIndex == 0)
                    break;
            }
        }

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public bool Equals(NativeFixedSizeMemoryPool<T> other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public override bool Equals(object? obj) => obj is NativeFixedSizeMemoryPool<T> other && other.Equals(this);

        /// <summary>
        ///     Returns the hash code for this instance.
        /// </summary>
        /// <returns>The hash code for this instance.</returns>
        public override int GetHashCode() => NativeHashCode.GetHashCode(this);

        /// <summary>
        ///     Returns the string representation of this instance.
        /// </summary>
        /// <returns>The string representation of this instance.</returns>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        public override string ToString() => SR.Format("NativeFixedSizeMemoryPool<{0}>", SR.GetTypeName(typeof(T)));

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(NativeFixedSizeMemoryPool<T> left, NativeFixedSizeMemoryPool<T> right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(NativeFixedSizeMemoryPool<T> left, NativeFixedSizeMemoryPool<T> right) => !left.Equals(right);

        /// <summary>
        ///     Performs application-defined tasks associated with
        ///     freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        public void Dispose() => NativeMemoryAllocator.AlignedFree(_buffer);
    }
}