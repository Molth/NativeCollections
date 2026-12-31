using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Represents a fixed-capacity allocator that selects indices to acquire or release.
    /// </summary>
    /// <remarks>
    ///     All indices are initially available. Operations select indices in the range [0..capacity - 1] in unspecified order.
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    [StackallocCollection(FromType.None)]
    public readonly unsafe struct StackallocIndexAllocator : IIsCreated, IEquatable<StackallocIndexAllocator>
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
        ///     The leaf words followed by an optional cached directory node index and the directory nodes.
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
        ///     Initializes an allocator over its native storage and tree dimensions.
        /// </summary>
        /// <param name="words">The leaf words, cached node index, and directory nodes.</param>
        /// <param name="capacity">The number of selectable indices.</param>
        /// <param name="directoryCount">The number of internal nodes in the implicit tree.</param>
        private StackallocIndexAllocator(uint* words, int capacity, int directoryCount)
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
        public static int GetByteCount(int capacity) => GetLayout(capacity, out _, out _, out _, out _);

        /// <summary>
        ///     Initializes the caller-owned buffer with all indices available.
        /// </summary>
        /// <param name="buffer">The caller-owned storage.</param>
        /// <param name="capacity">The number of indices.</param>
        /// <returns>The initialized allocator.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="capacity" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="buffer" /> is shorter than the size returned by <see cref="GetByteCount" />.
        /// </exception>
        public static StackallocIndexAllocator FromBytes([MustBePinned] Span<byte> buffer, int capacity)
        {
            var byteCount = GetLayout(capacity, out var wordCount, out var directoryCount, out var storageWords, out var directoryWords);
            ThrowHelpers.ThrowIfLessThan(buffer.Length, byteCount, ExceptionArgument.buffer);
            var words = (uint*)NativeArray<byte>.FromBytes(buffer, UnsafeUtilities.AlignOf<uint>()).Buffer;
            if (wordCount == 1)
            {
                Unsafe.AsRef<uint>(words) = 0U;
                return new StackallocIndexAllocator(words, capacity, directoryCount);
            }

            var leafAndHintWords = storageWords.WrappingSub(directoryWords << 1);
            UnsafeUtilities.Set(ref Unsafe.AsRef<byte>(words), U8.FromI32Unchecked(0), Usize.FromI32Unchecked(leafAndHintWords).WrappingMul(Usize.FromI32Unchecked(Unsafe.SizeOf<uint>())));
            if (directoryCount != 0)
            {
                var tailWords = wordCount.WrappingSub(1);
                var directory = (DirectoryWord*)UnsafeHelpers.Add<uint>(words, Isize.FromI32Unchecked(leafAndHintWords));
                UnsafeUtilities.Fill(ref Unsafe.AsRef<byte>(directory), DirectoryWord.From(uint.MaxValue, 0U), Usize.FromI32Unchecked(directoryWords));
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
                        UnsafeHelpers.Add<DirectoryWord>(directory, Isize.FromI32Unchecked(lastNode))->Free = (1U << endBits).WrappingSub(1U);
                    }

                    start = width;
                }
            }

            return new StackallocIndexAllocator(words, capacity, directoryCount);
        }

        /// <summary>
        ///     Computes the bitmap layout for the specified capacity.
        /// </summary>
        /// <param name="capacity">The number of indices.</param>
        /// <param name="wordCount">The number of leaf words.</param>
        /// <param name="directoryCount">The number of internal nodes in the implicit tree.</param>
        /// <param name="storageWords">The number of words used by the leaves, the hint, and the directory.</param>
        /// <param name="directoryWords">The number of words used by the free and occupied directory nodes.</param>
        /// <returns>The required buffer size in bytes, including worst-case alignment padding.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="capacity" /> is negative.
        /// </exception>
        private static int GetLayout(int capacity, out int wordCount, out int directoryCount, out int storageWords, out int directoryWords)
        {
            ThrowHelpers.ThrowIfNegative(capacity, ExceptionArgument.capacity);
            wordCount = Math.Max(1, I32.FromU32Unchecked(U32.FromI32Unchecked(capacity).WrappingAdd(U32.FromI32Unchecked(WORD_MASK)) >> WORD_SHIFT));
            var tailWords = wordCount.WrappingSub(1);
            directoryCount = 0;
            for (var width = 1; width < tailWords; width <<= WORD_SHIFT)
                directoryCount = directoryCount.WrappingAdd(width);

            directoryWords = directoryCount == 0 ? 0 : (directoryCount.WrappingSub(1) >> WORD_SHIFT).WrappingAdd(tailWords.WrappingAdd(WORD_MASK) >> WORD_SHIFT);
            storageWords = wordCount.WrappingAdd(directoryWords << 1).WrappingAdd(directoryCount == 0 ? 0 : 1);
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
        ///     Selects an available index and marks it occupied.
        /// </summary>
        /// <param name="index">The selected index on success, or zero on failure.</param>
        /// <returns>Whether an index was acquired.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryAcquire(out int index) => TryChange(true, out index);

        /// <summary>
        ///     Selects an occupied index and makes it available.
        /// </summary>
        /// <param name="index">The selected index on success, or zero on failure.</param>
        /// <returns>Whether an index was released.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryRelease(out int index) => TryChange(false, out index);

        /// <summary>
        ///     Changes one index in the first leaf and, when that leaf has no eligible bit,
        ///     continues through the directory.
        /// </summary>
        /// <param name="acquire">Whether to select a free index.</param>
        /// <param name="index">The selected index on success, or zero on failure.</param>
        /// <returns>Whether an index changed state.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool TryChange(bool acquire, out int index)
        {
            if (_capacity != 0)
            {
                ref var first = ref Unsafe.AsRef<uint>(_words);
                var occupied = first;
                var valid = _capacity >= WORD_BITS ? uint.MaxValue : (1U << _capacity).WrappingSub(1U);
                var candidates = acquire ? valid & ~occupied : occupied;
                if (candidates != 0U)
                {
                    first = acquire ? occupied | occupied.WrappingAdd(1U) : occupied & occupied.WrappingSub(1U);
                    index = BitOperationsHelpers.TrailingZeroCount(candidates);
                    return true;
                }

                if (_capacity > WORD_BITS)
                    return TryChangeTail(acquire, out index);
            }

            index = default;
            return false;
        }

        /// <summary>
        ///     Selects a leaf from the exact directory and propagates changes in subtree availability.
        /// </summary>
        /// <param name="acquire">Whether to select a free index.</param>
        /// <param name="index">The selected index on success, or zero on failure.</param>
        /// <returns>Whether an index changed state.</returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool TryChangeTail(bool acquire, out int index)
        {
            var wordCount = I32.FromU32Unchecked(U32.FromI32Unchecked(_capacity).WrappingAdd(U32.FromI32Unchecked(WORD_MASK)) >> WORD_SHIFT);
            var hintAddress = UnsafeHelpers.Add<uint>(_words, Isize.FromI32Unchecked(wordCount));
            var directory = (DirectoryWord*)UnsafeHelpers.Add<uint>(hintAddress, Isize.FromI32Unchecked(1));
            ref var hint = ref Unsafe.AsRef<int>(hintAddress);
            var cached = _directoryCount == 0 ? 0 : hint;
            var nodeIndex = cached;
            while (true)
            {
                while (nodeIndex < _directoryCount)
                {
                    var node = UnsafeHelpers.Add<DirectoryWord>(directory, Isize.FromI32Unchecked(nodeIndex));
                    var candidates = acquire ? node->Free : node->Occupied;
                    if (candidates == 0U)
                    {
                        index = default;
                        return false;
                    }

                    nodeIndex = (nodeIndex << WORD_SHIFT).WrappingAdd(BitOperationsHelpers.TrailingZeroCount(candidates)).WrappingAdd(1);
                }

                var wordIndex = nodeIndex.WrappingSub(_directoryCount).WrappingAdd(1);
                ref var word = ref Unsafe.Add(ref Unsafe.AsRef<uint>(_words), Isize.FromI32Unchecked(wordIndex));
                var occupied = word;
                var remaining = _capacity.WrappingSub(wordIndex << WORD_SHIFT);
                var valid = remaining >= WORD_BITS ? uint.MaxValue : (1U << remaining).WrappingSub(1U);
                var available = acquire ? valid & ~occupied : occupied;
                if (available == 0U)
                {
                    if (cached != 0 && nodeIndex == cached)
                    {
                        nodeIndex = 0;
                        continue;
                    }

                    index = default;
                    return false;
                }

                var next = acquire ? occupied | occupied.WrappingAdd(1U) : occupied & occupied.WrappingSub(1U);
                word = next;
                index = (wordIndex << WORD_SHIFT) | BitOperationsHelpers.TrailingZeroCount(available);
                if (_directoryCount != 0)
                {
                    if (cached != nodeIndex)
                        hint = nodeIndex;

                    if (acquire)
                    {
                        if (occupied == 0U)
                            UpdateDirectory(directory, nodeIndex, false, true);

                        if (next == valid)
                            UpdateDirectory(directory, nodeIndex, true, false);
                    }
                    else
                    {
                        if (next == 0U)
                            UpdateDirectory(directory, nodeIndex, false, false);

                        if (occupied == valid)
                            UpdateDirectory(directory, nodeIndex, true, true);
                    }
                }

                return true;
            }
        }

        /// <summary>
        ///     Updates a child bit and propagates a change between empty and nonempty directory words.
        /// </summary>
        /// <param name="directory">The root of the implicit tree.</param>
        /// <param name="child">The child whose availability changed.</param>
        /// <param name="free">Whether to update the free directory.</param>
        /// <param name="available">The new availability of the child.</param>
        private static void UpdateDirectory(DirectoryWord* directory, int child, bool free, bool available)
        {
            while (child != 0)
            {
                child = child.WrappingSub(1);
                var bit = 1U << (child & WORD_MASK);
                child >>= WORD_SHIFT;
                var parent = UnsafeHelpers.Add<DirectoryWord>(directory, Isize.FromI32Unchecked(child));
                var before = free ? parent->Free : parent->Occupied;
                var after = available ? before | bit : before & ~bit;
                if (free)
                    parent->Free = after;
                else
                    parent->Occupied = after;

                if (before == 0U == (after == 0U))
                    return;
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
        public bool Equals(StackallocIndexAllocator other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public override bool Equals(object? obj) => obj is StackallocIndexAllocator other && other.Equals(this);

        /// <summary>
        ///     Returns the hash code for this instance.
        /// </summary>
        /// <returns>The hash code for this instance.</returns>
        public override int GetHashCode() => NativeHashCode.GetHashCode(this);

        /// <summary>
        ///     Returns the string representation of this instance.
        /// </summary>
        /// <returns>The string representation of this instance.</returns>
        public override string ToString() => "StackallocIndexAllocator";

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(StackallocIndexAllocator left, StackallocIndexAllocator right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(StackallocIndexAllocator left, StackallocIndexAllocator right) => !left.Equals(right);

        /// <summary>
        ///     Stores the free and occupied child bits of one directory node.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct DirectoryWord
        {
            /// <summary>
            ///     The child bits with at least one free slot.
            /// </summary>
            public uint Free;

            /// <summary>
            ///     The child bits with at least one occupied slot.
            /// </summary>
            public uint Occupied;

            /// <summary>
            ///     Initializes a directory node with its child bits.
            /// </summary>
            /// <param name="free">The child bits with at least one free slot.</param>
            /// <param name="occupied">The child bits with at least one occupied slot.</param>
            private DirectoryWord(uint free, uint occupied)
            {
                Free = free;
                Occupied = occupied;
            }

            /// <summary>
            ///     Creates a directory node from its child bits.
            /// </summary>
            /// <param name="free">The child bits with at least one free slot.</param>
            /// <param name="occupied">The child bits with at least one occupied slot.</param>
            /// <returns>The initialized directory node.</returns>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static DirectoryWord From(uint free, uint occupied) => new(free, occupied);
        }
    }
}