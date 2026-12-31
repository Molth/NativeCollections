using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Represents a fixed-capacity pool of reusable indices.
    /// </summary>
    /// <remarks>
    ///     All indices are initially available. Rental selects an available index in the range [0..capacity - 1] in
    ///     unspecified
    ///     order.
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    [StackallocCollection(FromType.None)]
    public readonly unsafe struct StackallocIndexPool : IIsCreated, IEquatable<StackallocIndexPool>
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
        ///     The leaf words followed by an optional cached directory node index and the directory words.
        /// </summary>
        private readonly uint* _words;

        /// <summary>
        ///     The number of selectable indices.
        /// </summary>
        private readonly int _capacity;

        /// <summary>
        ///     The number of internal nodes in the implicit tree.
        /// </summary>
        private readonly int _directoryCount;

        /// <summary>
        ///     Initializes a pool over its native storage and tree dimensions.
        /// </summary>
        /// <param name="words">The bitmap words, cached node index, and directory words.</param>
        /// <param name="capacity">The number of selectable indices.</param>
        /// <param name="directoryCount">The number of internal nodes in the implicit tree.</param>
        private StackallocIndexPool(uint* words, int capacity, int directoryCount)
        {
            _words = words;
            _capacity = capacity;
            _directoryCount = directoryCount;
        }

        /// <summary>
        ///     Calculates the minimum number of bytes required to store a specified number of
        ///     indices, taking into account alignment requirements for the underlying buffer.
        /// </summary>
        /// <param name="capacity">The number of indices to store. Must be non-negative.</param>
        /// <returns>
        ///     The required buffer byte count, including worst-case alignment padding, for storing
        ///     <paramref name="capacity" /> indices with proper alignment.
        /// </returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="capacity" /> is negative.
        /// </exception>
        public static int GetByteCount(int capacity) => GetLayout(capacity, out _, out _, out _);

        /// <summary>
        ///     Initializes the caller-owned buffer with all indices available.
        /// </summary>
        /// <param name="buffer">The caller-owned storage.</param>
        /// <param name="capacity">The number of indices.</param>
        /// <returns>The initialized pool.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="capacity" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="buffer" /> is shorter than the size returned by <see cref="GetByteCount" />.
        /// </exception>
        public static StackallocIndexPool FromBytes([MustBePinned] Span<byte> buffer, int capacity)
        {
            var byteCount = GetLayout(capacity, out var wordCount, out var directoryCount, out var storageWords);
            ThrowHelpers.ThrowIfLessThan(buffer.Length, byteCount, ExceptionArgument.buffer);
            var words = (uint*)NativeArray<byte>.FromBytes(buffer, UnsafeUtilities.AlignOf<uint>()).Buffer;
            var remainder = capacity & WORD_MASK;
            var last = capacity != 0 && remainder == 0 ? uint.MaxValue : (1U << remainder).WrappingSub(1U);
            if (wordCount == 1)
            {
                Unsafe.AsRef<uint>(words) = last;
                return new StackallocIndexPool(words, capacity, directoryCount);
            }

            var tailWords = wordCount.WrappingSub(1);
            UnsafeUtilities.Set(ref Unsafe.AsRef<byte>(words), byte.MaxValue, Usize.FromI32Unchecked(storageWords).WrappingMul(Usize.FromI32Unchecked(Unsafe.SizeOf<uint>())));
            Unsafe.Add(ref Unsafe.AsRef<uint>(words), Isize.FromI32Unchecked(tailWords)) = last;
            if (directoryCount != 0)
            {
                Unsafe.Add(ref Unsafe.AsRef<uint>(words), Isize.FromI32Unchecked(wordCount)) = 0U;
                var directory = UnsafeHelpers.Add<uint>(words, Isize.FromI32Unchecked(wordCount.WrappingAdd(1)));
                var nodes = tailWords;
                var start = directoryCount;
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

            return new StackallocIndexPool(words, capacity, directoryCount);
        }

        /// <summary>
        ///     Computes the bitmap layout for the specified capacity.
        /// </summary>
        /// <param name="capacity">The number of indices.</param>
        /// <param name="wordCount">The number of leaf words.</param>
        /// <param name="directoryCount">The number of internal nodes in the implicit tree.</param>
        /// <param name="storageWords">The number of words used by the leaves, the hint, and the directory.</param>
        /// <returns>The required buffer size in bytes, including worst-case alignment padding.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="capacity" /> is negative.
        /// </exception>
        private static int GetLayout(int capacity, out int wordCount, out int directoryCount, out int storageWords)
        {
            ThrowHelpers.ThrowIfNegative(capacity, ExceptionArgument.capacity);
            wordCount = Math.Max(1, I32.FromU32Unchecked(U32.FromI32Unchecked(capacity).WrappingAdd(U32.FromI32Unchecked(WORD_MASK)) >> WORD_SHIFT));
            var tailWords = wordCount.WrappingSub(1);
            directoryCount = 0;
            for (var width = 1; width < tailWords; width <<= WORD_SHIFT)
                directoryCount = directoryCount.WrappingAdd(width);

            var directoryWords = directoryCount == 0 ? 0 : (directoryCount.WrappingSub(1) >> WORD_SHIFT).WrappingAdd(tailWords.WrappingAdd(WORD_MASK) >> WORD_SHIFT);
            storageWords = wordCount.WrappingAdd(directoryWords).WrappingAdd(directoryCount == 0 ? 0 : 1);
            var bytes = Usize.FromI32Unchecked(storageWords).WrappingMul(Usize.FromI32Unchecked(Unsafe.SizeOf<uint>()));
            return I32.FromUsizeUnchecked(bytes.WrappingAdd(UnsafeUtilities.AlignOf<uint>().WrappingSub(Usize.FromI32Unchecked(1))));
        }

        /// <summary>
        ///     Gets a value that indicates whether this has been allocated or initialized.
        /// </summary>
        public bool IsCreated => _words != null;

        /// <summary>
        ///     Gets the number of indices.
        /// </summary>
        public int Capacity => _capacity;

        /// <summary>
        ///     Attempts to rent an available index.
        /// </summary>
        /// <param name="index">The rented index on success, or zero on failure.</param>
        /// <returns>Whether an index was rented.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryRent(out int index)
        {
            if (_capacity != 0)
            {
                ref var first = ref Unsafe.AsRef<uint>(_words);
                var free = first;
                if (free != 0U)
                {
                    first = free & free.WrappingSub(1U);
                    index = BitOperationsHelpers.TrailingZeroCount(free);
                    return true;
                }

                if (_capacity > WORD_BITS)
                    return TryRentTail(out index);
            }

            index = default;
            return false;
        }

        /// <summary>
        ///     Attempts to return an index rented from this pool.
        /// </summary>
        /// <param name="index">The index to return.</param>
        /// <returns>Whether the index transitioned from rented to available.</returns>
        /// <remarks>Out-of-range and already available indices are rejected.</remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryReturn(int index)
        {
            if (U32.FromI32Unchecked(index) >= U32.FromI32Unchecked(_capacity))
                return false;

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
        ///     Rents an index beyond the first leaf, using the cached node index or the directory.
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
        public bool Equals(StackallocIndexPool other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public override bool Equals(object? obj) => obj is StackallocIndexPool other && other.Equals(this);

        /// <summary>
        ///     Returns the hash code for this instance.
        /// </summary>
        /// <returns>The hash code for this instance.</returns>
        public override int GetHashCode() => NativeHashCode.GetHashCode(this);

        /// <summary>
        ///     Returns the string representation of this instance.
        /// </summary>
        /// <returns>The string representation of this instance.</returns>
        public override string ToString() => "StackallocIndexPool";

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(StackallocIndexPool left, StackallocIndexPool right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(StackallocIndexPool left, StackallocIndexPool right) => !left.Equals(right);
    }
}