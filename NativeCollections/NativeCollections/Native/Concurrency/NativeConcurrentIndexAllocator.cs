using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using static NativeCollections.PaddingHelpers;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Represents a fixed-capacity allocator of index slots that can be occupied or vacated concurrently.
    /// </summary>
    /// <remarks>
    ///     Operations select indices in the range [0..capacity - 1] in unspecified order.
    ///     Leaf bitmaps record occupancy. Directory bits indicate possible candidates and may remain
    ///     set until a search clears them.
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    [NativeCollection(FromType.None)]
    public readonly unsafe struct NativeConcurrentIndexAllocator : IIsCreated, IDisposable, IEquatable<NativeConcurrentIndexAllocator>
    {
        /// <summary>
        ///     The maximum number of preferred leaf words and the start of the packed region on 64-bit processes.
        /// </summary>
        /// <remarks>
        ///     Preferred leaves use separate cache lines. On 32-bit processes, this isolation applies to every leaf.
        /// </remarks>
        private const nuint PADDED_LEAVES = 128;

        /// <summary>
        ///     The odd stride between lower directory scan starts.
        /// </summary>
        private const nuint SEARCH_STRIDE = 9;

        /// <summary>
        ///     The maximum number of directory search frames reserved on the stack.
        /// </summary>
        /// <remarks>
        ///     Each directory level consumes at least five index bits.
        ///     Twelve frames cover every supported native word size.
        /// </remarks>
        private const int MAX_SEARCH_LEVELS = 12;

        /// <summary>
        ///     The level descriptors, from the leaf level through the root,
        ///     at the start of the backing allocation.
        /// </summary>
        private readonly Level* _levels;

        /// <summary>
        ///     The number of selectable indices.
        /// </summary>
        private readonly nuint _capacity;

        /// <summary>
        ///     The valid bits in the final leaf word.
        /// </summary>
        private readonly nuint _tailMask;

        /// <summary>
        ///     The mask that maps a managed thread id to a preferred leaf word.
        /// </summary>
        private readonly nuint _preferredMask;

        /// <summary>
        ///     The number of levels, including the leaf level.
        /// </summary>
        private readonly nuint _height;

        /// <summary>
        ///     Initializes the allocator with its native storage and search parameters.
        /// </summary>
        /// <param name="levels">The start of the backing allocation and its level descriptors.</param>
        /// <param name="capacity">The number of index slots.</param>
        /// <param name="tailMask">The valid bits in the final leaf word.</param>
        /// <param name="preferredMask">The mask for selecting a preferred leaf.</param>
        /// <param name="height">The number of levels, including the leaf level.</param>
        private NativeConcurrentIndexAllocator(Level* levels, nuint capacity, nuint tailMask, nuint preferredMask, nuint height)
        {
            _levels = levels;
            _capacity = capacity;
            _tailMask = tailMask;
            _preferredMask = preferredMask;
            _height = height;
        }

        /// <summary>
        ///     Creates an allocator with all indices available.
        /// </summary>
        /// <param name="capacity">The number of indices.</param>
        /// <returns>The initialized allocator.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="capacity" /> is negative.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when calculating the combined size of the level descriptors and padded
        ///     and packed nodes overflows a native unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when using the built-in native allocator and the required byte count plus alignment
        ///     and allocation metadata exceeds the maximum native-sized unsigned value in the .NET Standard 2.1
        ///     or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when using the built-in native allocator and the required allocation size is representable as a
        ///     native-sized unsigned value but exceeds the maximum native-sized signed value in the .NET Standard 2.1
        ///     or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        /// <remarks>
        ///     The backing allocation stores the level descriptors, padded nodes, and any packed leaf words in that order.
        /// </remarks>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static NativeConcurrentIndexAllocator Create(int capacity)
        {
            ThrowHelpers.ThrowIfNegative(capacity, ExceptionArgument.capacity);
            var nativeCapacity = Usize.FromI32Unchecked(capacity);
            var shift = Environment.Is64BitProcess ? 6 : 5;
            var one = Usize.FromI32Unchecked(1);
            var wordMask = (one << shift).WrappingSub(one);
            var leafCount = (nativeCapacity >> shift).WrappingAdd((nativeCapacity & wordMask) == Usize.FromI32Unchecked(0) ? Usize.FromI32Unchecked(0) : one);
            var preferredCount = MathHelpers.Min(leafCount, PADDED_LEAVES);
            var padded = Environment.Is64BitProcess ? preferredCount : leafCount;
            var packedCount = leafCount.WrappingSub(padded);
            var total = padded;
            var height = 1;
            for (var count = leafCount; count > one;)
            {
                count = count.WrappingAdd(wordMask) >> shift;
                total = total.WrappingAdd(count);
                height = height.WrappingAdd(1);
            }

            var alignment = Usize.FromI32Unchecked(CACHE_LINE_SIZE);
            var header = Usize.FromI32Unchecked(height.WrappingMul(Unsafe.SizeOf<Level>())).WrappingAdd(alignment.WrappingSub(one)) & ~alignment.WrappingSub(one);
            var paddedBytes = total * alignment + header;
            var packedBytes = packedCount.WrappingMul(Usize.FromI32Unchecked(Unsafe.SizeOf<UnsafeAtomicUsize>()));
            var levels = (Level*)NativeMemoryAllocator.AlignedAlloc(paddedBytes + packedBytes, alignment);
            var packedLeaves = (UnsafeAtomicUsize*)UnsafeHelpers.AddByteOffset<byte>(levels, Isize.FromUsizeUnchecked(paddedBytes));
            var nodes = (Node*)UnsafeHelpers.AddByteOffset<byte>(levels, Isize.FromUsizeUnchecked(header));
            Unsafe.AsRef<Level>(levels) = Level.From(nodes, leafCount);
            var zero = Usize.FromI32Unchecked(0);
            for (var i = zero; i < padded; i = i.WrappingAdd(one))
            {
                var node = UnsafeHelpers.Add<Node>(nodes, Isize.FromUsizeUnchecked(i));
                var packed = i == zero && packedCount != zero ? packedLeaves : null;
                Unsafe.AsRef<Node>(node) = Node.Create(i < preferredCount ? leafCount : zero, packed);
            }

            if (packedBytes != zero)
                UnsafeUtilities.Set(ref Unsafe.AsRef<byte>(packedLeaves), U8.FromI32Unchecked(0), packedBytes);

            nodes = UnsafeHelpers.Add<Node>(nodes, Isize.FromUsizeUnchecked(padded));
            var childCount = leafCount;
            var nodeCount = leafCount.WrappingAdd(wordMask) >> shift;
            for (var level = 1; level < height; level = level.WrappingAdd(1))
            {
                var entry = UnsafeHelpers.Add<Level>(levels, Isize.FromI32Unchecked(level));
                Unsafe.AsRef<Level>(entry) = Level.From(nodes, nodeCount);
                for (var i = Usize.FromI32Unchecked(0); i < nodeCount; i = i.WrappingAdd(one))
                {
                    var node = UnsafeHelpers.Add<Node>(nodes, Isize.FromUsizeUnchecked(i));
                    var remaining = childCount.WrappingSub(i << shift);
                    var free = remaining > wordMask ? ~zero : (one << I32.FromUsizeUnchecked(remaining)).WrappingSub(one);
                    Unsafe.AsRef<Node>(node) = Node.Create(free, null);
                }

                nodes = UnsafeHelpers.Add<Node>(nodes, Isize.FromUsizeUnchecked(nodeCount));
                childCount = nodeCount;
                nodeCount = nodeCount.WrappingAdd(wordMask) >> shift;
            }

            var remainder = nativeCapacity & wordMask;
            var tailMask = remainder == Usize.FromI32Unchecked(0) ? ~Usize.FromI32Unchecked(0) : (one << I32.FromUsizeUnchecked(remainder)).WrappingSub(one);
            var preferred = MathHelpers.Max(preferredCount, one);
            var preferredMask = (one << BitOperationsHelpers.Log2(preferred)).WrappingSub(one);
            return new NativeConcurrentIndexAllocator(levels, nativeCapacity, tailMask, preferredMask, Usize.FromI32Unchecked(height));
        }

        /// <summary>
        ///     Gets a value that indicates whether this has been allocated or initialized.
        /// </summary>
        public bool IsCreated => _levels != null;

        /// <summary>
        ///     Gets the number of indices.
        /// </summary>
        public int Capacity => I32.FromUsizeUnchecked(_capacity);

        /// <summary>
        ///     Selects an available index and atomically marks it occupied.
        /// </summary>
        /// <param name="index">The selected index on success, or zero on failure.</param>
        /// <returns>Whether an index was acquired.</returns>
        /// <remarks>
        ///     A failed attempt may miss a free slot when operations overlap.
        ///     The caller can retry.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryAcquire(out int index)
        {
            var result = TryChange(true, out var nativeIndex);
            index = I32.FromUsizeUnchecked(nativeIndex);
            return result;
        }

        /// <summary>
        ///     Selects an occupied index and atomically makes it available.
        /// </summary>
        /// <param name="index">The selected index on success, or zero on failure.</param>
        /// <returns>Whether an index was released.</returns>
        /// <remarks>
        ///     A failed attempt may miss an occupied slot when operations overlap.
        ///     The caller can retry.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryRelease(out int index)
        {
            var result = TryChange(false, out var nativeIndex);
            index = I32.FromUsizeUnchecked(nativeIndex);
            return result;
        }

        /// <summary>
        ///     Tries the preferred leaf before searching the directory for a slot to change.
        /// </summary>
        /// <param name="occupy">Whether to select a free slot for acquisition.</param>
        /// <param name="index">The selected index on success, or zero on failure.</param>
        /// <returns>Whether a slot changed state.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool TryChange(bool occupy, out nuint index)
        {
            if (_capacity != Usize.FromI32Unchecked(0))
            {
                var shift = Environment.Is64BitProcess ? 6 : 5;
                var preferred = _preferredMask == Usize.FromI32Unchecked(0) ? Usize.FromI32Unchecked(0) : Usize.FromU32Unchecked(U32.FromI32Unchecked(Environment.CurrentManagedThreadId)) & _preferredMask;
                var leaf = UnsafeHelpers.Add<Node>(_levels->Nodes, Isize.FromUsizeUnchecked(preferred));
                if (TryChangeLeaf(&leaf->Occupied, preferred, shift, occupy, out index))
                    return true;

                if (_height > Usize.FromI32Unchecked(1))
                    return TrySearch(I32.FromUsizeUnchecked(_height).WrappingSub(1), preferred, shift, occupy, out index);
            }

            index = default;
            return false;
        }

        /// <summary>
        ///     Atomically changes the lowest eligible slot in a leaf and
        ///     publishes newly available candidates for the opposite operation.
        /// </summary>
        /// <param name="leaf">The leaf occupancy bitmap.</param>
        /// <param name="word">The word index within its level.</param>
        /// <param name="shift">The base-two logarithm of the number of bits in a bitmap word.</param>
        /// <param name="occupy">Whether to select a free slot for acquisition.</param>
        /// <param name="index">The selected index on success, or zero on failure.</param>
        /// <returns>Whether a slot changed state.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool TryChangeLeaf(UnsafeAtomicUsize* leaf, nuint word, int shift, bool occupy, out nuint index)
        {
            var valid = word == _levels->Count.WrappingSub(Usize.FromI32Unchecked(1)) ? _tailMask : ~Usize.FromI32Unchecked(0);
            var snapshot = leaf->Load(Ordering.Relaxed);
            while (true)
            {
                var candidates = occupy ? ~snapshot & valid : snapshot;
                if (candidates == Usize.FromI32Unchecked(0))
                {
                    index = default;
                    return false;
                }

                var position = BitOperationsHelpers.TrailingZeroCount(candidates);
                var next = snapshot ^ (Usize.FromI32Unchecked(1) << position);
                var observed = leaf->CompareExchange(next, snapshot);
                if (observed == snapshot)
                {
                    if (_height > Usize.FromI32Unchecked(1) && (occupy ? snapshot == Usize.FromI32Unchecked(0) : snapshot == valid))
                        Publish(0, word, shift, !occupy);

                    index = (word << shift) | Usize.FromI32Unchecked(position);
                    return true;
                }

                snapshot = observed;
            }
        }

        /// <summary>
        ///     Tries alternate leaves before searching candidate subtrees in depth-first order.
        /// </summary>
        /// <param name="level">The root level, with level zero reserved for leaves.</param>
        /// <param name="preferred">The preferred leaf index used to choose scan starts and store the alternate hint.</param>
        /// <param name="shift">The base-two logarithm of the number of bits in a bitmap word.</param>
        /// <param name="occupy">Whether to select a free slot for acquisition.</param>
        /// <param name="index">The selected index on success, or zero on failure.</param>
        /// <returns>Whether a slot changed state.</returns>
        /// <remarks>
        ///     On 64-bit processes, the search probes one more leaf along
        ///     the scan stride after a packed alternate misses.
        ///     The root scan starts within its actual child count.
        ///     Below the root, an odd stride spreads neighboring preferred
        ///     leaf indices across the bitmap word.
        ///     On descent, the search saves the remaining candidate bits.
        ///     On ascent, it recovers the parent index from the child
        ///     index and resumes the saved scan.
        /// </remarks>
        [MethodImpl(MethodImplOptions.NoInlining)]
        [SkipLocalsInit]
        private bool TrySearch(int level, nuint preferred, int shift, bool occupy, out nuint index)
        {
            var zero = Usize.FromI32Unchecked(0);
            var entry = UnsafeHelpers.Add<Level>(_levels, Isize.FromI32Unchecked(level));
            var node = entry->Nodes;
            var flags = occupy ? &node->Free : &node->Occupied;
            var candidates = flags->Load(Ordering.Acquire);
            if (candidates == zero)
            {
                index = default;
                return false;
            }

            var preferredLeaf = UnsafeHelpers.Add<Node>(_levels->Nodes, Isize.FromUsizeUnchecked(preferred));
            var recent = preferredLeaf->Free.Load(Ordering.Relaxed);
            if (recent < _levels->Count && TryChangeLeaf(GetLeaf(recent), recent, shift, occupy, out index))
                return true;

            if (Environment.Is64BitProcess && recent >= PADDED_LEAVES && TryStrideLeaf(preferredLeaf, recent, shift, occupy, out index))
                return true;

            var scratch = stackalloc byte[MAX_SEARCH_LEVELS.WrappingMul(Unsafe.SizeOf<SearchFrame>())];
            var frames = (SearchFrame*)scratch;
            var one = Usize.FromI32Unchecked(1);
            var top = level;
            var word = zero;
            var wordMask = (one << shift).WrappingSub(one);
            var suffixMask = ~zero << I32.FromUsizeUnchecked(preferred.WrappingMul(SEARCH_STRIDE) & wordMask);
            var rootChildren = UnsafeHelpers.Add<Level>(_levels, Isize.FromI32Unchecked(top.WrappingSub(1)))->Count;
            var rootSuffixMask = ~zero << I32.FromUsizeUnchecked(preferred % rootChildren);
            var searchMask = rootSuffixMask;
            while (true)
            {
                while (candidates != zero)
                {
                    var suffix = candidates & searchMask;
                    var position = BitOperationsHelpers.TrailingZeroCount(suffix != zero ? suffix : candidates);
                    var mask = one << position;
                    candidates &= ~mask;
                    var childWord = (word << shift) | Usize.FromI32Unchecked(position);
                    if (level == 1)
                    {
                        if (TryChangeLeaf(GetLeaf(childWord), childWord, shift, occupy, out index))
                        {
                            preferredLeaf->Free.Store(childWord, Ordering.Relaxed);
                            return true;
                        }

                        Prune(flags, 0, childWord, mask, shift, occupy);
                        continue;
                    }

                    UnsafeHelpers.Add<SearchFrame>(frames, Isize.FromI32Unchecked(level))->Remaining = candidates;
                    level = level.WrappingSub(1);
                    searchMask = suffixMask;
                    word = childWord;
                    entry = UnsafeHelpers.Add<Level>(_levels, Isize.FromI32Unchecked(level));
                    node = UnsafeHelpers.Add<Node>(entry->Nodes, Isize.FromUsizeUnchecked(word));
                    flags = occupy ? &node->Free : &node->Occupied;
                    candidates = flags->Load(Ordering.Acquire);
                }

                if (level == top)
                {
                    index = default;
                    return false;
                }

                var child = word;
                var childLevel = level;
                word >>= shift;
                level = level.WrappingAdd(1);
                searchMask = level == top ? rootSuffixMask : suffixMask;
                entry = UnsafeHelpers.Add<Level>(_levels, Isize.FromI32Unchecked(level));
                node = UnsafeHelpers.Add<Node>(entry->Nodes, Isize.FromUsizeUnchecked(word));
                flags = occupy ? &node->Free : &node->Occupied;
                Prune(flags, childLevel, child, one << I32.FromUsizeUnchecked(child & wordMask), shift, occupy);
                candidates = UnsafeHelpers.Add<SearchFrame>(frames, Isize.FromI32Unchecked(level))->Remaining;
            }
        }

        /// <summary>
        ///     Probes the next packed leaf along the directory scan stride and remembers it on success.
        /// </summary>
        /// <param name="preferredLeaf">The leaf that stores the alternate hint.</param>
        /// <param name="recent">The previously tried alternate leaf.</param>
        /// <param name="shift">The base-two logarithm of the number of bits in a bitmap word.</param>
        /// <param name="occupy">Whether to select a free slot for acquisition.</param>
        /// <param name="index">The selected index on success, or zero on failure.</param>
        /// <returns>Whether a slot changed state.</returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool TryStrideLeaf(Node* preferredLeaf, nuint recent, int shift, bool occupy, out nuint index)
        {
            var next = recent.WrappingAdd(SEARCH_STRIDE);
            if (next < _levels->Count && TryChangeLeaf(GetLeaf(next), next, shift, occupy, out index))
            {
                preferredLeaf->Free.Store(next, Ordering.Relaxed);
                return true;
            }

            index = default;
            return false;
        }

        /// <summary>
        ///     Removes a stale directory bit and republishes it if the child becomes searchable during the removal.
        /// </summary>
        /// <param name="flags">The parent directory bitmap for this operation.</param>
        /// <param name="childLevel">The level of the child being checked.</param>
        /// <param name="child">The child index within its level.</param>
        /// <param name="mask">The bit representing the child in the parent bitmap.</param>
        /// <param name="shift">The base-two logarithm of the number of bits in a bitmap word.</param>
        /// <param name="occupy">Whether to select a free slot for acquisition.</param>
        private void Prune(UnsafeAtomicUsize* flags, int childLevel, nuint child, nuint mask, int shift, bool occupy)
        {
            if (!HasCandidates(childLevel, child, occupy))
            {
                flags->And(~mask);
                if (HasCandidates(childLevel, child, occupy))
                    Publish(childLevel, child, shift, occupy);
            }
        }

        /// <summary>
        ///     Resolves a leaf index to its occupancy bitmap in the isolated or packed region.
        /// </summary>
        /// <param name="word">The word index within its level.</param>
        /// <returns>A pointer to the occupancy bitmap.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private UnsafeAtomicUsize* GetLeaf(nuint word)
        {
            var nodes = _levels->Nodes;
            return !Environment.Is64BitProcess || word < PADDED_LEAVES ? &UnsafeHelpers.Add<Node>(nodes, Isize.FromUsizeUnchecked(word))->Occupied : UnsafeHelpers.Add<UnsafeAtomicUsize>(nodes->PackedLeaves, Isize.FromUsizeUnchecked(word.WrappingSub(PADDED_LEAVES)));
        }

        /// <summary>
        ///     Checks whether a leaf has an eligible slot or a directory word reports a possible candidate.
        /// </summary>
        /// <param name="level">The bitmap level, with zero denoting a leaf.</param>
        /// <param name="word">The word index within its level.</param>
        /// <param name="occupy">Whether to select a free slot for acquisition.</param>
        /// <returns>Whether the bitmap reports a candidate for the selected operation.</returns>
        private bool HasCandidates(int level, nuint word, bool occupy)
        {
            if (level == 0)
            {
                var occupied = GetLeaf(word)->Load(Ordering.Acquire);
                return occupy ? occupied != (word == _levels->Count.WrappingSub(Usize.FromI32Unchecked(1)) ? _tailMask : ~Usize.FromI32Unchecked(0)) : occupied != Usize.FromI32Unchecked(0);
            }

            var entry = UnsafeHelpers.Add<Level>(_levels, Isize.FromI32Unchecked(level));
            var node = UnsafeHelpers.Add<Node>(entry->Nodes, Isize.FromUsizeUnchecked(word));
            return (occupy ? node->Free.Load(Ordering.Acquire) : node->Occupied.Load(Ordering.Acquire)) != Usize.FromI32Unchecked(0);
        }

        /// <summary>
        ///     Publishes a candidate bit in the parent and propagates
        ///     availability while each parent changes from empty to nonempty.
        /// </summary>
        /// <param name="level">The level of the child to publish.</param>
        /// <param name="word">The word index within its level.</param>
        /// <param name="shift">The base-two logarithm of the number of bits in a bitmap word.</param>
        /// <param name="occupy">Whether the newly available candidate is a free slot.</param>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private void Publish(int level, nuint word, int shift, bool occupy)
        {
            var one = Usize.FromI32Unchecked(1);
            var wordMask = (one << shift).WrappingSub(one);
            for (level = level.WrappingAdd(1); level < I32.FromUsizeUnchecked(_height); level = level.WrappingAdd(1))
            {
                var mask = one << I32.FromUsizeUnchecked(word & wordMask);
                word >>= shift;
                var entry = UnsafeHelpers.Add<Level>(_levels, Isize.FromI32Unchecked(level));
                var node = UnsafeHelpers.Add<Node>(entry->Nodes, Isize.FromUsizeUnchecked(word));
                var flags = occupy ? &node->Free : &node->Occupied;
                if ((flags->Load(Ordering.Acquire) & mask) != Usize.FromI32Unchecked(0) || flags->Or(mask) != Usize.FromI32Unchecked(0))
                    break;
            }
        }

        /// <summary>
        ///     Performs application-defined tasks associated with
        ///     freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        public void Dispose() => NativeMemoryAllocator.AlignedFree(_levels);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public bool Equals(NativeConcurrentIndexAllocator other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public override bool Equals(object? obj) => obj is NativeConcurrentIndexAllocator other && other.Equals(this);

        /// <summary>
        ///     Returns the hash code for this instance.
        /// </summary>
        /// <returns>The hash code for this instance.</returns>
        public override int GetHashCode() => NativeHashCode.GetHashCode(this);

        /// <summary>
        ///     Returns the string representation of this instance.
        /// </summary>
        /// <returns>The string representation of this instance.</returns>
        public override string ToString() => "NativeConcurrentIndexAllocator";

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(NativeConcurrentIndexAllocator left, NativeConcurrentIndexAllocator right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(NativeConcurrentIndexAllocator left, NativeConcurrentIndexAllocator right) => !left.Equals(right);

        /// <summary>
        ///     Stores the unvisited candidates of a suspended directory scan.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct SearchFrame
        {
            /// <summary>
            ///     The candidate bits left in the saved snapshot.
            /// </summary>
            public nuint Remaining;
        }

        /// <summary>
        ///     Describes the storage and logical node count of one bitmap level.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private readonly struct Level
        {
            /// <summary>
            ///     The start of the padded nodes for this level.
            /// </summary>
            public readonly Node* Nodes;

            /// <summary>
            ///     The logical node count, including any packed leaves in level zero.
            /// </summary>
            public readonly nuint Count;

            /// <summary>
            ///     Initializes the level descriptor with its backing storage.
            /// </summary>
            /// <param name="nodes">The start of the padded nodes for this level.</param>
            /// <param name="count">The logical node count, including any packed leaves.</param>
            private Level(Node* nodes, nuint count)
            {
                Nodes = nodes;
                Count = count;
            }

            /// <summary>
            ///     Describes a level backed by the specified nodes.
            /// </summary>
            /// <param name="nodes">The start of the padded nodes for this level.</param>
            /// <param name="count">The logical node count, including any packed leaves.</param>
            /// <returns>The level descriptor.</returns>
            public static Level From(Node* nodes, nuint count) => new(nodes, count);
        }

        /// <summary>
        ///     Stores an isolated leaf or a directory node.
        /// </summary>
        [StructLayout(LayoutKind.Sequential, Size = CACHE_LINE_SIZE)]
        private struct Node
        {
            /// <summary>
            ///     The occupied slots in a leaf, or the children that may contain occupied slots in a directory node.
            /// </summary>
            public UnsafeAtomicUsize Occupied;

            /// <summary>
            ///     The children that may contain free slots in a directory node.
            ///     In a preferred leaf, stores the last successful
            ///     alternate leaf index, with the leaf count as the sentinel.
            /// </summary>
            public UnsafeAtomicUsize Free;

            /// <summary>
            ///     The base address of the packed occupancy words,
            ///     stored in the first leaf when the packed region exists.
            /// </summary>
            public readonly UnsafeAtomicUsize* PackedLeaves;

            /// <summary>
            ///     Initializes an unoccupied leaf or directory node.
            /// </summary>
            /// <param name="free">The initial free-child bits or the preferred leaf hint.</param>
            /// <param name="packedLeaves">The packed occupancy storage for the first leaf, or null.</param>
            private Node(UnsafeAtomicUsize free, UnsafeAtomicUsize* packedLeaves)
            {
                Occupied = default;
                Free = free;
                PackedLeaves = packedLeaves;
            }

            /// <summary>
            ///     Creates a node before the allocator is published.
            /// </summary>
            /// <param name="free">The initial free-child bits or the preferred leaf hint.</param>
            /// <param name="packedLeaves">The packed occupancy storage for the first leaf, or null.</param>
            /// <returns>The initialized node.</returns>
            public static Node Create(nuint free, UnsafeAtomicUsize* packedLeaves) => new(UnsafeAtomicUsize.Create(free), packedLeaves);
        }
    }
}