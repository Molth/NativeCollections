using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using static NativeCollections.PaddingHelpers;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Represents a fixed-capacity pool of concurrently rented indices.
    /// </summary>
    /// <remarks>
    ///     Indices are in the range [0..capacity - 1].
    ///     Operations do not impose an ordering.
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    [NativeCollection(FromType.None)]
    public readonly unsafe struct NativeConcurrentIndexPool : IIsCreated, IDisposable, IEquatable<NativeConcurrentIndexPool>
    {
        /// <summary>
        ///     The minimum number of bitmap words that use a directory.
        /// </summary>
        private const nuint DIRECTORY_THRESHOLD = 256;

        /// <summary>
        ///     The minimum number of lower directory words that use an upper directory.
        /// </summary>
        private const nuint ROOT_THRESHOLD = 256;

        /// <summary>
        ///     The minimum number of upper directory words that use a final directory on 32-bit processes.
        /// </summary>
        private const nuint TOP_THRESHOLD = 32;

        /// <summary>
        ///     The bitmap words followed by a search hint and the directory words.
        /// </summary>
        private readonly Word* _words;

        /// <summary>
        ///     The number of selectable indices.
        /// </summary>
        private readonly nuint _capacity;

        /// <summary>
        ///     The number of bitmap words.
        /// </summary>
        private readonly nuint _wordCount;

        /// <summary>
        ///     The mask for selecting a preferred starting word.
        /// </summary>
        private readonly nuint _preferredMask;

        /// <summary>
        ///     Initializes a pool with its backing storage and dimensions.
        /// </summary>
        /// <param name="words">The bitmap words, the search hint, and the directory words.</param>
        /// <param name="capacity">The number of indices in the pool.</param>
        /// <param name="count">The number of bitmap words.</param>
        /// <param name="preferredMask">The mask for selecting a preferred starting word.</param>
        private NativeConcurrentIndexPool(Word* words, nuint capacity, nuint count, nuint preferredMask)
        {
            _words = words;
            _capacity = capacity;
            _wordCount = count;
            _preferredMask = preferredMask;
        }

        /// <summary>
        ///     Creates a pool with all indices available.
        /// </summary>
        /// <param name="capacity">The number of indices.</param>
        /// <returns>The initialized pool.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="capacity" /> is negative.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when multiplying the number of backing words by their padded stride overflows a native
        ///     unsigned integer.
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
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static NativeConcurrentIndexPool Create(int capacity)
        {
            ThrowHelpers.ThrowIfNegative(capacity, ExceptionArgument.capacity);
            var nativeCapacity = Usize.FromI32Unchecked(capacity);
            var one = Usize.FromI32Unchecked(1);
            var bits = Usize.FromI32Unchecked(Unsafe.SizeOf<nuint>() << 3);
            var remainder = nativeCapacity & bits.WrappingSub(one);
            var count = nativeCapacity / bits;
            if (remainder != Usize.FromI32Unchecked(0))
                count = count.WrappingAdd(one);

            var groupCount = count >= DIRECTORY_THRESHOLD ? count.WrappingAdd(bits.WrappingSub(one)) / bits : Usize.FromI32Unchecked(0);
            var rootCount = groupCount >= ROOT_THRESHOLD ? groupCount.WrappingAdd(bits.WrappingSub(one)) / bits : Usize.FromI32Unchecked(0);
            var topCount = !Environment.Is64BitProcess && rootCount >= TOP_THRESHOLD ? rootCount.WrappingAdd(bits.WrappingSub(one)) / bits : Usize.FromI32Unchecked(0);
            var allocated = count.WrappingAdd(one).WrappingAdd(groupCount).WrappingAdd(rootCount).WrappingAdd(topCount);
            var alignment = Usize.FromI32Unchecked(CACHE_LINE_SIZE);
            var words = (Word*)NativeMemoryAllocator.AlignedAlloc(allocated * alignment, alignment);
            for (var i = Usize.FromI32Unchecked(0); i < count; i = i.WrappingAdd(one))
            {
                var free = ~Usize.FromI32Unchecked(0);
                if (i == count.WrappingSub(one) && remainder != Usize.FromI32Unchecked(0))
                    free = (one << I32.FromUsizeUnchecked(remainder)).WrappingSub(one);

                var word = UnsafeHelpers.Add<Word>(words, Isize.FromUsizeUnchecked(i));
                Unsafe.AsRef<Word>(word) = Word.Create(free, count);
            }

            Unsafe.AsRef<Word>(UnsafeHelpers.Add<Word>(words, Isize.FromUsizeUnchecked(count))) = default;

            var directory = UnsafeHelpers.Add<Word>(words, Isize.FromUsizeUnchecked(count.WrappingAdd(one)));
            for (var group = Usize.FromI32Unchecked(0); group < groupCount; group = group.WrappingAdd(one))
            {
                var remaining = count.WrappingSub(group.WrappingMul(bits));
                var maskBits = remaining >= bits ? ~Usize.FromI32Unchecked(0) : (one << I32.FromUsizeUnchecked(remaining)).WrappingSub(one);
                Unsafe.AsRef<Word>(UnsafeHelpers.Add<Word>(directory, Isize.FromUsizeUnchecked(group))) = Word.Create(maskBits, Usize.FromI32Unchecked(0));
            }

            var root = UnsafeHelpers.Add<Word>(directory, Isize.FromUsizeUnchecked(groupCount));
            for (var i = Usize.FromI32Unchecked(0); i < rootCount; i = i.WrappingAdd(one))
            {
                var remaining = groupCount.WrappingSub(i.WrappingMul(bits));
                var maskBits = remaining >= bits ? ~Usize.FromI32Unchecked(0) : (one << I32.FromUsizeUnchecked(remaining)).WrappingSub(one);
                Unsafe.AsRef<Word>(UnsafeHelpers.Add<Word>(root, Isize.FromUsizeUnchecked(i))) = Word.Create(maskBits, Usize.FromI32Unchecked(0));
            }

            var top = UnsafeHelpers.Add<Word>(root, Isize.FromUsizeUnchecked(rootCount));
            for (var i = Usize.FromI32Unchecked(0); i < topCount; i = i.WrappingAdd(one))
            {
                var remaining = rootCount.WrappingSub(i.WrappingMul(bits));
                var maskBits = remaining >= bits ? ~Usize.FromI32Unchecked(0) : (one << I32.FromUsizeUnchecked(remaining)).WrappingSub(one);
                Unsafe.AsRef<Word>(UnsafeHelpers.Add<Word>(top, Isize.FromUsizeUnchecked(i))) = Word.Create(maskBits, Usize.FromI32Unchecked(0));
            }

            var preferred = MathHelpers.Min(MathHelpers.Max(count, one), Usize.FromI32Unchecked(64));
            var mask = (one << BitOperationsHelpers.Log2(preferred)).WrappingSub(one);
            return new NativeConcurrentIndexPool(words, nativeCapacity, count, mask);
        }

        /// <summary>
        ///     Gets a value that indicates whether this has been allocated or initialized.
        /// </summary>
        public bool IsCreated => _words != null;

        /// <summary>
        ///     Gets the number of indices.
        /// </summary>
        public int Capacity => I32.FromUsizeUnchecked(_capacity);

        /// <summary>
        ///     Attempts to rent an available index.
        /// </summary>
        /// <param name="index">The rented index on success, or zero on failure.</param>
        /// <returns>Whether an index was rented.</returns>
        /// <remarks>
        ///     A failed attempt does not provide an availability snapshot when other operations are in progress.
        ///     An index returned concurrently may become visible to a later attempt.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryRent(out int index)
        {
            var result = TryRentCore(out var nativeIndex);
            index = I32.FromUsizeUnchecked(nativeIndex);
            return result;
        }

        /// <summary>
        ///     Attempts to claim a free index using the preferred word and, if necessary, the fallback search.
        /// </summary>
        /// <param name="index">The rented index on success, or zero on failure.</param>
        /// <returns>Whether an index was claimed.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool TryRentCore(out nuint index)
        {
            var count = _wordCount;
            if (count == Usize.FromI32Unchecked(0))
            {
                index = default;
                return false;
            }

            var shift = Environment.Is64BitProcess ? 6 : 5;
            var wordIndex = count == Usize.FromI32Unchecked(1) ? Usize.FromI32Unchecked(0) : Usize.FromU32Unchecked(U32.FromI32Unchecked(Environment.CurrentManagedThreadId)) & _preferredMask;
            var word = UnsafeHelpers.Add<Word>(_words, Isize.FromUsizeUnchecked(wordIndex));
            if (TryTake(word, out var bit))
            {
                index = (wordIndex << shift) | Usize.FromI32Unchecked(bit);
                return true;
            }

            var recent = word->Recent.Load(Ordering.Relaxed);
            if (recent < count && recent != wordIndex && TryTake(UnsafeHelpers.Add<Word>(_words, Isize.FromUsizeUnchecked(recent)), out var reused))
            {
                index = (recent << shift) | Usize.FromI32Unchecked(reused);
                return true;
            }

            return TryRentSlow(wordIndex, shift, out index);
        }

        /// <summary>
        ///     Searches the other bitmap words for an available index.
        /// </summary>
        /// <param name="start">The word already inspected.</param>
        /// <param name="shift">The base-two logarithm of the word size in bits.</param>
        /// <param name="index">The rented index on success, or zero on failure.</param>
        /// <returns>Whether an index was claimed.</returns>
        /// <remarks>
        ///     When a directory is present, first probe a word offset from the shared hint by the preferred
        ///     word index. A successful probe is cached in the preferred word to spread repeated rentals.
        /// </remarks>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool TryRentSlow(nuint start, int shift, out nuint index)
        {
            var one = Usize.FromI32Unchecked(1);
            var count = _wordCount;
            var hint = UnsafeHelpers.Add<Word>(_words, Isize.FromUsizeUnchecked(count));
            if (count == one)
            {
                index = default;
                return false;
            }

            var dispersed = one << (Unsafe.SizeOf<nuint>() << 3).WrappingSub(1);
            var previous = hint->Bits.Load(Ordering.Relaxed);
            if ((previous & dispersed) != Usize.FromI32Unchecked(0))
                return TryRentDispersed(start, count, shift, out index);

            var spread = count < DIRECTORY_THRESHOLD;
            if (!spread)
            {
                var alternate = previous.WrappingAdd(start).WrappingAdd(one);
                if (alternate >= count)
                    alternate = alternate.WrappingSub(count);

                if (alternate != start && TryTake(UnsafeHelpers.Add<Word>(_words, Isize.FromUsizeUnchecked(alternate)), out var alternateBit))
                {
                    UnsafeHelpers.Add<Word>(_words, Isize.FromUsizeUnchecked(start))->Recent.Store(alternate, Ordering.Relaxed);
                    index = (alternate << shift) | Usize.FromI32Unchecked(alternateBit);
                    return true;
                }
            }

            if (previous != start && TryTake(UnsafeHelpers.Add<Word>(_words, Isize.FromUsizeUnchecked(previous)), out var hintedBit, spread))
            {
                index = (previous << shift) | Usize.FromI32Unchecked(hintedBit);
                return true;
            }

            if (!spread)
                return TryRentFromDirectory(hint, previous, shift, out index);

            var current = previous;
            for (var left = count.WrappingSub(one); left != Usize.FromI32Unchecked(0); left = left.WrappingSub(one))
            {
                current = current.WrappingAdd(one);
                if (current == count)
                    current = Usize.FromI32Unchecked(0);

                if (current == start)
                    continue;

                if (TryTake(UnsafeHelpers.Add<Word>(_words, Isize.FromUsizeUnchecked(current)), out var bit, true))
                {
                    hint->Bits.Store(current, Ordering.Relaxed);
                    index = (current << shift) | Usize.FromI32Unchecked(bit);
                    return true;
                }
            }

            hint->Bits.Store(previous | dispersed, Ordering.Relaxed);
            return TryRentDispersed(start, count, shift, out index);
        }

        /// <summary>
        ///     Searches the directory of words that may have available indices.
        /// </summary>
        /// <param name="hint">The location of the most recent successful search.</param>
        /// <param name="previous">The last word found by a search.</param>
        /// <param name="shift">The base-two logarithm of the number of bits in a word.</param>
        /// <param name="index">The rented index on success, or zero on failure.</param>
        /// <returns>Whether an index was claimed.</returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool TryRentFromDirectory(Word* hint, nuint previous, int shift, out nuint index)
        {
            var one = Usize.FromI32Unchecked(1);
            var count = _wordCount;
            var bits = one << shift;
            var groupCount = count.WrappingAdd(bits.WrappingSub(one)) >> shift;
            var group = previous >> shift;
            var directory = UnsafeHelpers.Add<Word>(hint, Isize.FromI32Unchecked(1));
            if (groupCount >= ROOT_THRESHOLD)
            {
                if (!Environment.Is64BitProcess)
                {
                    var rootCount = groupCount.WrappingAdd(bits.WrappingSub(one)) >> shift;
                    if (rootCount >= TOP_THRESHOLD)
                        return TryRentFromTop(hint, directory, groupCount, bits, previous, shift, rootCount, out index);
                }

                return TryRentFromRoot(hint, directory, groupCount, bits, previous, shift, out index);
            }

            for (var left = groupCount; left != Usize.FromI32Unchecked(0); left = left.WrappingSub(one))
            {
                var summary = UnsafeHelpers.Add<Word>(directory, Isize.FromUsizeUnchecked(group));
                var candidates = summary->Bits.Load(Ordering.Acquire);
                while (candidates != Usize.FromI32Unchecked(0))
                {
                    var position = BitOperationsHelpers.TrailingZeroCount(candidates);
                    var candidate = (group << shift) | Usize.FromI32Unchecked(position);
                    var word = UnsafeHelpers.Add<Word>(_words, Isize.FromUsizeUnchecked(candidate));
                    if (TryTake(word, out var bit))
                    {
                        if (candidate != previous)
                            hint->Bits.Store(candidate, Ordering.Relaxed);

                        index = (candidate << shift) | Usize.FromI32Unchecked(bit);
                        return true;
                    }

                    var mask = one << position;
                    summary->Bits.And(~mask);
                    if (word->Bits.Load(Ordering.Acquire) != Usize.FromI32Unchecked(0))
                        summary->Bits.Or(mask);

                    candidates &= candidates.WrappingSub(one);
                }

                group = group.WrappingAdd(one);
                if (group == groupCount)
                    group = Usize.FromI32Unchecked(0);
            }

            index = default;
            return false;
        }

        /// <summary>
        ///     Searches the upper directory for groups with possible availability.
        /// </summary>
        /// <param name="hint">The most recent successful search.</param>
        /// <param name="directory">The lower directory.</param>
        /// <param name="groupCount">The number of lower directory words.</param>
        /// <param name="bits">The number of bits in a word.</param>
        /// <param name="previous">The previously selected leaf word.</param>
        /// <param name="shift">The base-two logarithm of the word bit count.</param>
        /// <param name="index">The rented index on success, or zero on failure.</param>
        /// <returns>Whether an index was claimed.</returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool TryRentFromRoot(Word* hint, Word* directory, nuint groupCount, nuint bits, nuint previous, int shift, out nuint index)
        {
            var one = Usize.FromI32Unchecked(1);
            var root = UnsafeHelpers.Add<Word>(directory, Isize.FromUsizeUnchecked(groupCount));
            var rootCount = groupCount.WrappingAdd(bits.WrappingSub(one)) >> shift;
            var rootIndex = previous >> shift >> shift;
            for (var left = rootCount; left != Usize.FromI32Unchecked(0); left = left.WrappingSub(one))
            {
                var entry = UnsafeHelpers.Add<Word>(root, Isize.FromUsizeUnchecked(rootIndex));
                var candidates = entry->Bits.Load(Ordering.Acquire);
                while (candidates != Usize.FromI32Unchecked(0))
                {
                    var position = BitOperationsHelpers.TrailingZeroCount(candidates);
                    var group = (rootIndex << shift) | Usize.FromI32Unchecked(position);
                    var summary = UnsafeHelpers.Add<Word>(directory, Isize.FromUsizeUnchecked(group));
                    var words = summary->Bits.Load(Ordering.Acquire);
                    if (words != Usize.FromI32Unchecked(0) && TryRentGroup(hint, directory, groupCount, group, previous, shift, summary, words, out index))
                        return true;

                    if (summary->Bits.Load(Ordering.Acquire) == Usize.FromI32Unchecked(0))
                    {
                        var mask = one << position;
                        entry->Bits.And(~mask);
                        if (summary->Bits.Load(Ordering.Acquire) != Usize.FromI32Unchecked(0))
                            entry->Bits.Or(mask);
                    }

                    candidates &= candidates.WrappingSub(one);
                }

                rootIndex = rootIndex.WrappingAdd(one);
                if (rootIndex == rootCount)
                    rootIndex = Usize.FromI32Unchecked(0);
            }

            index = default;
            return false;
        }

        /// <summary>
        ///     Searches the final directory for upper words with possible availability.
        /// </summary>
        /// <param name="hint">The most recent successful search.</param>
        /// <param name="directory">The lower directory.</param>
        /// <param name="groupCount">The number of lower directory words.</param>
        /// <param name="bits">The number of bits in a word.</param>
        /// <param name="previous">The previously selected leaf word.</param>
        /// <param name="shift">The base-two logarithm of the word bit count.</param>
        /// <param name="rootCount">The number of upper directory words.</param>
        /// <param name="index">The rented index on success, or zero on failure.</param>
        /// <returns>Whether an index was claimed.</returns>
        private bool TryRentFromTop(Word* hint, Word* directory, nuint groupCount, nuint bits, nuint previous, int shift, nuint rootCount, out nuint index)
        {
            var one = Usize.FromI32Unchecked(1);
            var root = UnsafeHelpers.Add<Word>(directory, Isize.FromUsizeUnchecked(groupCount));
            var top = UnsafeHelpers.Add<Word>(root, Isize.FromUsizeUnchecked(rootCount));
            var topCount = rootCount.WrappingAdd(bits.WrappingSub(one)) >> shift;
            var topIndex = previous >> shift >> shift >> shift;
            for (var left = topCount; left != Usize.FromI32Unchecked(0); left = left.WrappingSub(one))
            {
                var summary = UnsafeHelpers.Add<Word>(top, Isize.FromUsizeUnchecked(topIndex));
                var candidates = summary->Bits.Load(Ordering.Acquire);
                while (candidates != Usize.FromI32Unchecked(0))
                {
                    var position = BitOperationsHelpers.TrailingZeroCount(candidates);
                    var rootIndex = (topIndex << shift) | Usize.FromI32Unchecked(position);
                    var entry = UnsafeHelpers.Add<Word>(root, Isize.FromUsizeUnchecked(rootIndex));
                    var groups = entry->Bits.Load(Ordering.Acquire);
                    if (groups != Usize.FromI32Unchecked(0) && TryRentRootEntry(hint, directory, groupCount, previous, shift, rootIndex, entry, groups, out index))
                        return true;

                    if (groups == Usize.FromI32Unchecked(0) || entry->Bits.Load(Ordering.Acquire) == Usize.FromI32Unchecked(0))
                    {
                        var mask = one << position;
                        summary->Bits.And(~mask);
                        if (entry->Bits.Load(Ordering.Acquire) != Usize.FromI32Unchecked(0))
                            summary->Bits.Or(mask);
                    }

                    candidates &= candidates.WrappingSub(one);
                }

                topIndex = topIndex.WrappingAdd(one);
                if (topIndex == topCount)
                    topIndex = Usize.FromI32Unchecked(0);
            }

            index = default;
            return false;
        }

        /// <summary>
        ///     Tries to claim an index from one upper directory word.
        /// </summary>
        /// <param name="hint">The most recent successful search.</param>
        /// <param name="directory">The lower directory.</param>
        /// <param name="groupCount">The number of lower directory words.</param>
        /// <param name="previous">The previously selected leaf word.</param>
        /// <param name="shift">The base-two logarithm of the word bit count.</param>
        /// <param name="rootIndex">The index of the upper directory word.</param>
        /// <param name="entry">The upper directory word.</param>
        /// <param name="candidates">The non-zero snapshot of the word.</param>
        /// <param name="index">The rented index on success, or zero on failure.</param>
        /// <returns>Whether an index was claimed.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool TryRentRootEntry(Word* hint, Word* directory, nuint groupCount, nuint previous, int shift, nuint rootIndex, Word* entry, nuint candidates, out nuint index)
        {
            var one = Usize.FromI32Unchecked(1);
            while (candidates != Usize.FromI32Unchecked(0))
            {
                var position = BitOperationsHelpers.TrailingZeroCount(candidates);
                var group = (rootIndex << shift) | Usize.FromI32Unchecked(position);
                var summary = UnsafeHelpers.Add<Word>(directory, Isize.FromUsizeUnchecked(group));
                var words = summary->Bits.Load(Ordering.Acquire);
                if (words != Usize.FromI32Unchecked(0) && TryRentGroup(hint, directory, groupCount, group, previous, shift, summary, words, out index))
                    return true;

                if (words == Usize.FromI32Unchecked(0) || summary->Bits.Load(Ordering.Acquire) == Usize.FromI32Unchecked(0))
                {
                    var mask = one << position;
                    entry->Bits.And(~mask);
                    if (summary->Bits.Load(Ordering.Acquire) != Usize.FromI32Unchecked(0) && entry->Bits.Or(mask) == Usize.FromI32Unchecked(0))
                        PublishRoot(directory, groupCount, rootIndex, shift);
                }

                candidates &= candidates.WrappingSub(one);
            }

            index = default;
            return false;
        }

        /// <summary>
        ///     Tries to claim an index in one group of the lower directory.
        /// </summary>
        /// <param name="hint">The most recent successful search.</param>
        /// <param name="directory">The lower directory.</param>
        /// <param name="groupCount">The number of lower directory words.</param>
        /// <param name="group">The group index.</param>
        /// <param name="previous">The previously selected leaf word.</param>
        /// <param name="shift">The base-two logarithm of the word bit count.</param>
        /// <param name="summary">The lower directory word for this group.</param>
        /// <param name="candidates">The non-zero snapshot of the word.</param>
        /// <param name="index">The rented index on success, or zero on failure.</param>
        /// <returns>Whether an index was claimed.</returns>
        private bool TryRentGroup(Word* hint, Word* directory, nuint groupCount, nuint group, nuint previous, int shift, Word* summary, nuint candidates, out nuint index)
        {
            var one = Usize.FromI32Unchecked(1);
            while (candidates != Usize.FromI32Unchecked(0))
            {
                var position = BitOperationsHelpers.TrailingZeroCount(candidates);
                var candidate = (group << shift) | Usize.FromI32Unchecked(position);
                var word = UnsafeHelpers.Add<Word>(_words, Isize.FromUsizeUnchecked(candidate));
                if (TryTake(word, out var bit))
                {
                    if (candidate != previous)
                        hint->Bits.Store(candidate, Ordering.Relaxed);

                    index = (candidate << shift) | Usize.FromI32Unchecked(bit);
                    return true;
                }

                var mask = one << position;
                summary->Bits.And(~mask);
                if (word->Bits.Load(Ordering.Acquire) != Usize.FromI32Unchecked(0))
                {
                    summary->Bits.Or(mask);
                    PublishGroup(directory, groupCount, group, shift);
                }

                candidates &= candidates.WrappingSub(one);
            }

            index = default;
            return false;
        }

        /// <summary>
        ///     Searches bitmap words in a strided order over a power-of-two range.
        /// </summary>
        /// <param name="start">The preferred word already examined.</param>
        /// <param name="count">The number of words.</param>
        /// <param name="shift">The base-two logarithm of the word size in bits.</param>
        /// <param name="index">The rented index on success, or zero on failure.</param>
        /// <returns>Whether an index was claimed.</returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool TryRentDispersed(nuint start, nuint count, int shift, out nuint index)
        {
            var one = Usize.FromI32Unchecked(1);
            var range = BitOperationsHelpers.RoundUpToPowerOf2(count);
            var mask = range.WrappingSub(one);
            var step = (count >> 1) | (count >> 2) | one;
            var preferred = UnsafeHelpers.Add<Word>(_words, Isize.FromUsizeUnchecked(start));
            var word = start;
            for (var left = mask; left != Usize.FromI32Unchecked(0); left = left.WrappingSub(one))
            {
                word = word.WrappingAdd(step) & mask;
                if (word >= count)
                    continue;

                var candidate = UnsafeHelpers.Add<Word>(_words, Isize.FromUsizeUnchecked(word));
                if (TryTake(candidate, out var bit))
                {
                    preferred->Recent.Store(word, Ordering.Relaxed);
                    if (candidate->Bits.Load(Ordering.Relaxed) != Usize.FromI32Unchecked(0))
                        UnsafeHelpers.Add<Word>(_words, Isize.FromUsizeUnchecked(count))->Bits.Store(word, Ordering.Relaxed);

                    index = (word << shift) | Usize.FromI32Unchecked(bit);
                    return true;
                }
            }

            index = default;
            return false;
        }

        /// <summary>
        ///     Atomically clears the lowest available bit of a word.
        /// </summary>
        /// <param name="word">The word to inspect.</param>
        /// <param name="bit">The claimed bit position on success.</param>
        /// <param name="leaveOne">Whether to leave the last free bit available.</param>
        /// <returns>Whether a bit was claimed.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool TryTake(Word* word, out int bit, bool leaveOne = false)
        {
            var snapshot = word->Bits.Load(Ordering.Relaxed);
            while (snapshot != Usize.FromI32Unchecked(0))
            {
                var next = snapshot & snapshot.WrappingSub(Usize.FromI32Unchecked(1));
                if (leaveOne && next == Usize.FromI32Unchecked(0))
                    break;

                var observed = word->Bits.CompareExchange(next, snapshot);
                if (observed == snapshot)
                {
                    bit = BitOperationsHelpers.TrailingZeroCount(snapshot);
                    return true;
                }

                snapshot = observed;
            }

            bit = default;
            return false;
        }

        /// <summary>
        ///     Attempts to return an index rented from this pool.
        /// </summary>
        /// <param name="index">The index to return. Stop using it before returning it.</param>
        /// <returns>Whether the index transitioned from rented to available.</returns>
        /// <remarks>
        ///     An out-of-range or currently available index returns false. The index does not encode a rental generation.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryReturn(int index) => TryReturnCore(Usize.FromI32Unchecked(index));

        /// <summary>
        ///     Attempts to mark the specified index available and publishes newly available words to the directory when enabled.
        /// </summary>
        /// <param name="index">The native-sized index to return. Values outside the pool's range are rejected.</param>
        /// <returns>Whether the index transitioned from rented to available.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool TryReturnCore(nuint index)
        {
            if (index >= _capacity)
                return false;

            var shift = Environment.Is64BitProcess ? 6 : 5;
            var word = UnsafeHelpers.Add<Word>(_words, Isize.FromUsizeUnchecked(index >> shift));
            var bit = Usize.FromI32Unchecked(1) << I32.FromUsizeUnchecked(index & Usize.FromI32Unchecked((1 << shift).WrappingSub(1)));
            var previous = word->Bits.Or(bit);
            if (previous == Usize.FromI32Unchecked(0) && _wordCount >= DIRECTORY_THRESHOLD)
                PublishWord(index >> shift, shift);

            return (previous & bit) == Usize.FromI32Unchecked(0);
        }

        /// <summary>
        ///     Marks a word as a candidate after its first available index is published.
        /// </summary>
        /// <param name="wordIndex">The index of the word that was empty.</param>
        /// <param name="shift">The base-two logarithm of the number of bits in a word.</param>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private void PublishWord(nuint wordIndex, int shift)
        {
            var group = wordIndex >> shift;
            var one = Usize.FromI32Unchecked(1);
            var bits = one << shift;
            var groupCount = _wordCount.WrappingAdd(bits.WrappingSub(one)) >> shift;
            var directory = UnsafeHelpers.Add<Word>(_words, Isize.FromUsizeUnchecked(_wordCount.WrappingAdd(one)));
            var summary = UnsafeHelpers.Add<Word>(directory, Isize.FromUsizeUnchecked(group));
            var mask = one << I32.FromUsizeUnchecked(wordIndex & bits.WrappingSub(one));
            if ((summary->Bits.Load(Ordering.Acquire) & mask) == Usize.FromI32Unchecked(0))
            {
                summary->Bits.Or(mask);
                if (groupCount >= ROOT_THRESHOLD)
                    PublishGroup(directory, groupCount, group, shift);
            }

            if (groupCount >= ROOT_THRESHOLD)
            {
                var preferred = Usize.FromU32Unchecked(U32.FromI32Unchecked(Environment.CurrentManagedThreadId)) & _preferredMask;
                UnsafeHelpers.Add<Word>(_words, Isize.FromUsizeUnchecked(preferred))->Recent.Store(wordIndex, Ordering.Relaxed);
            }
        }

        /// <summary>
        ///     Publishes a lower directory group in the upper directory.
        /// </summary>
        /// <param name="directory">The lower directory.</param>
        /// <param name="groupCount">The number of lower directory words.</param>
        /// <param name="group">The group index.</param>
        /// <param name="shift">The base-two logarithm of the word bit count.</param>
        private static void PublishGroup(Word* directory, nuint groupCount, nuint group, int shift)
        {
            var one = Usize.FromI32Unchecked(1);
            var root = UnsafeHelpers.Add<Word>(directory, Isize.FromUsizeUnchecked(groupCount));
            var entry = UnsafeHelpers.Add<Word>(root, Isize.FromUsizeUnchecked(group >> shift));
            var mask = one << I32.FromUsizeUnchecked(group & (one << shift).WrappingSub(one));
            if ((entry->Bits.Load(Ordering.Acquire) & mask) != Usize.FromI32Unchecked(0))
                return;

            if (Environment.Is64BitProcess || groupCount <= TOP_THRESHOLD.WrappingSub(one) << shift)
            {
                entry->Bits.Or(mask);
                return;
            }

            if (entry->Bits.Or(mask) == Usize.FromI32Unchecked(0))
                PublishRoot(directory, groupCount, group >> shift, shift);
        }

        /// <summary>
        ///     Publishes an upper directory word that became non-zero.
        /// </summary>
        /// <param name="directory">The lower directory.</param>
        /// <param name="groupCount">The number of lower directory words.</param>
        /// <param name="rootIndex">The index of the upper directory word.</param>
        /// <param name="shift">The base-two logarithm of the word bit count.</param>
        private static void PublishRoot(Word* directory, nuint groupCount, nuint rootIndex, int shift)
        {
            var one = Usize.FromI32Unchecked(1);
            var bits = one << shift;
            var rootCount = groupCount.WrappingAdd(bits.WrappingSub(one)) >> shift;
            if (rootCount >= TOP_THRESHOLD)
            {
                var root = UnsafeHelpers.Add<Word>(directory, Isize.FromUsizeUnchecked(groupCount));
                var top = UnsafeHelpers.Add<Word>(root, Isize.FromUsizeUnchecked(rootCount));
                var summary = UnsafeHelpers.Add<Word>(top, Isize.FromUsizeUnchecked(rootIndex >> shift));
                var bit = one << I32.FromUsizeUnchecked(rootIndex & bits.WrappingSub(one));
                if ((summary->Bits.Load(Ordering.Acquire) & bit) == Usize.FromI32Unchecked(0))
                    summary->Bits.Or(bit);
            }
        }

        /// <summary>
        ///     Performs application-defined tasks associated with
        ///     freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        public void Dispose() => NativeMemoryAllocator.AlignedFree(_words);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public bool Equals(NativeConcurrentIndexPool other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public override bool Equals(object? obj) => obj is NativeConcurrentIndexPool other && other.Equals(this);

        /// <summary>
        ///     Returns the hash code for this instance.
        /// </summary>
        /// <returns>The hash code for this instance.</returns>
        public override int GetHashCode() => NativeHashCode.GetHashCode(this);

        /// <summary>
        ///     Returns the string representation of this instance.
        /// </summary>
        /// <returns>The string representation of this instance.</returns>
        public override string ToString() => "NativeConcurrentIndexPool";

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(NativeConcurrentIndexPool left, NativeConcurrentIndexPool right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(NativeConcurrentIndexPool left, NativeConcurrentIndexPool right) => !left.Equals(right);

        /// <summary>
        ///     Isolates a bitmap word from adjacent atomic words.
        /// </summary>
        [StructLayout(LayoutKind.Sequential, Size = CACHE_LINE_SIZE)]
        private struct Word
        {
            /// <summary>
            ///     The currently available indices within this word.
            /// </summary>
            public UnsafeAtomicUsize Bits;

            /// <summary>
            ///     The last alternate word used by renters preferring this word.
            /// </summary>
            public UnsafeAtomicUsize Recent;

            /// <summary>
            ///     Initializes the bitmap and alternate-word hint.
            /// </summary>
            /// <param name="bits">The initial bitmap of available indices or directory children.</param>
            /// <param name="recent">The initial alternate-word hint, or zero for a directory word.</param>
            private Word(UnsafeAtomicUsize bits, UnsafeAtomicUsize recent)
            {
                Bits = bits;
                Recent = recent;
            }

            /// <summary>
            ///     Creates an isolated bitmap word with the specified initial state.
            /// </summary>
            /// <param name="bits">The initial bitmap of available indices or directory children.</param>
            /// <param name="recent">The initial alternate-word hint, or zero for a directory word.</param>
            /// <returns>The initialized bitmap word.</returns>
            public static Word Create(nuint bits, nuint recent) => new(UnsafeAtomicUsize.Create(bits), UnsafeAtomicUsize.Create(recent));
        }
    }
}