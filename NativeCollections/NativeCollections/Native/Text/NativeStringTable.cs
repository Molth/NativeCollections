using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Represents a table of interned ordinal UTF-16 strings accessible by text or id.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Ids start at one, follow insertion order, and are never reused. Text, ids, and spans remain valid
    ///         across insertion and growth for the lifetime of the table.
    ///     </para>
    ///     <para>Implementation by OpenAI Codex.</para>
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    [NativeCollection(FromType.None)]
    public readonly unsafe struct NativeStringTable : IIsCreated, IDisposable, IEquatable<NativeStringTable>
    {
        /// <summary>
        ///     The minimum number of hash buckets.
        /// </summary>
        private const int MIN_BUCKETS = 16;

        /// <summary>
        ///     The maximum entry count at the load limit of the largest supported index.
        /// </summary>
        private const int MAX_CAPACITY = 3 << 28;

        /// <summary>
        ///     The largest entry number that fits in a two-byte bucket.
        /// </summary>
        private const int NARROW_LIMIT = ushort.MaxValue;

        /// <summary>
        ///     The shortest text worth comparing for overlapping storage.
        /// </summary>
        private const int MIN_SHARE_LENGTH = 8;

        /// <summary>
        ///     The exponent of the first additional entry page's length.
        /// </summary>
        private const int PAGE_SHIFT = 3;

        /// <summary>
        ///     The initial entry page length for a table created without a reservation.
        /// </summary>
        private const int PAGE_LENGTH = 1 << PAGE_SHIFT;

        /// <summary>
        ///     The number of additional entry pages needed to cover the supported capacity.
        /// </summary>
        private const int DIRECTORY_LENGTH = 30 - PAGE_SHIFT;

        /// <summary>
        ///     The first shared text block's minimum length in UTF-16 code units.
        /// </summary>
        private const int MIN_TEXT_BLOCK = 64;

        /// <summary>
        ///     The largest shared text block length in UTF-16 code units.
        /// </summary>
        private const int MAX_TEXT_BLOCK = 16384;

        /// <summary>
        ///     The maximum string length that starts a new shared text block.
        /// </summary>
        private const int MAX_SHARED_TEXT = 2048;

        /// <summary>
        ///     The high bit of each byte in a probe group.
        /// </summary>
        private const ulong CONTROL_HIGH_BITS = 0x8080808080808080UL;

        /// <summary>
        ///     The owned native state.
        /// </summary>
        private readonly State* _state;

        /// <summary>
        ///     Initializes the owner of a native state.
        /// </summary>
        /// <param name="state">The initialized state.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private NativeStringTable(State* state) => _state = state;

        /// <summary>
        ///     Creates a new instance of the class with the specified initial capacity.
        /// </summary>
        /// <param name="capacity">The initial number of entries that the instance can hold. Must be non-negative.</param>
        /// <returns>A native string table with the specified initial capacity.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="capacity" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="capacity" /> is greater than 805,306,368.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required entry byte count exceeds the maximum native-sized unsigned integer on a 32-bit process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required entry byte count fits in a native-sized unsigned integer but adding the state
        ///     size exceeds that range on a 32-bit process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required entry storage allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required index allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <remarks>
        ///     The requested capacity is clamped to a minimum of 8.
        /// </remarks>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static NativeStringTable Create(int capacity = 0)
        {
            ThrowHelpers.ThrowIfGreaterThan(U32.FromI32Unchecked(capacity), U32.FromI32Unchecked(MAX_CAPACITY), ExceptionArgument.capacity);

            var reserved = Math.Max(capacity, PAGE_LENGTH);
            var stateBytes = Usize.FromI32Unchecked(Unsafe.SizeOf<State>());
            var entryBytes = Usize.FromI32Unchecked(reserved) * Usize.FromI32Unchecked(Unsafe.SizeOf<Entry>());
            var storageBytes = stateBytes + entryBytes;
            var minimumBuckets = reserved.WrappingAdd(reserved.WrappingAdd(2) / 3);
            var buckets = I32.FromU32Unchecked(BitOperationsHelpers.RoundUpToPowerOf2(U32.FromI32Unchecked(Math.Max(MIN_BUCKETS, minimumBuckets))));
            var index = AllocateIndex(buckets);
            var state = (State*)NativeMemoryAllocator.AlignedAlloc(storageBytes, UnsafeUtilities.AlignOf<State>());
            Unsafe.AsRef<State>(state) = default;
            state->Index = index;
            state->NextEntry = UnsafeHelpers.AddByteOffset<Entry>(state, Isize.FromUsizeUnchecked(stateBytes));
            state->InitialCapacity = reserved;
            state->EntryCapacity = reserved;
            return new NativeStringTable(state);
        }

        /// <summary>
        ///     Gets a value that indicates whether this has been allocated or initialized.
        /// </summary>
        public bool IsCreated => _state != null;

        /// <summary>
        ///     Gets the number of elements contained in this.
        /// </summary>
        public int Count => _state->Count;

        /// <summary>
        ///     Gets a value that indicates whether this is empty.
        /// </summary>
        public bool IsEmpty => _state->Count == 0;

        /// <summary>
        ///     Interns the specified text, copying it into this if it is new.
        /// </summary>
        /// <param name="text">The UTF-16 code units to intern.</param>
        /// <returns>The id of the interned text.</returns>
        /// <exception cref="OverflowException">
        ///     Thrown when the byte length of <paramref name="text" /> exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the bucket count cannot be doubled.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required index identifier byte count exceeds the maximum native-sized unsigned integer on a 32-bit
        ///     process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required index allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required text allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int Intern(ReadOnlySpan<char> text)
        {
            var state = _state;
            var hashCode = U32.FromI32Unchecked(NativeHashCode.GetHashCode(text));
            var result = Find(state, text, hashCode);
            var id = result > 0 ? result : Insert(state, text, hashCode, ~result);
            return id;
        }

        /// <summary>
        ///     Gets the id associated with the specified text.
        /// </summary>
        /// <param name="text">The text to locate in this.</param>
        /// <param name="id">
        ///     When this method returns, contains the id associated with the specified text, if the text is found;
        ///     otherwise, the default value for the type of the <paramref name="id" /> parameter.
        /// </param>
        /// <returns>
        ///     <see langword="true" /> if this contains the specified text; otherwise, <see langword="false" />.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryGetId(ReadOnlySpan<char> text, out int id)
        {
            var state = _state;
            if (state->Count != 0 && text.Length <= int.MaxValue / Unsafe.SizeOf<char>())
            {
                var result = Find(state, text, U32.FromI32Unchecked(NativeHashCode.GetHashCode(text)));
                if (result > 0)
                {
                    id = result;
                    return true;
                }
            }

            id = default;
            return false;
        }

        /// <summary>
        ///     Gets the text associated with the specified id.
        /// </summary>
        /// <param name="id">The id of the text to get.</param>
        /// <param name="text">
        ///     When this method returns, contains the text associated with the specified id, if the id is found;
        ///     otherwise, an empty span.
        /// </param>
        /// <returns>
        ///     <see langword="true" /> if this contains the specified id; otherwise, <see langword="false" />.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryGetText(int id, out ReadOnlySpan<char> text)
        {
            var state = _state;
            var index = id.WrappingSub(1);
            if (U32.FromI32Unchecked(index) < U32.FromI32Unchecked(state->Count))
            {
                var page = FindPage(state, index, out var offset);
                ref var entry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(page), Isize.FromI32Unchecked(offset));
                text = GetText(ref entry);
                return true;
            }

            text = default;
            return false;
        }

        /// <summary>
        ///     Performs application-defined tasks associated with
        ///     freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Dispose() => Box.Drop(_state);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(NativeStringTable other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public override bool Equals(object? obj) => obj is NativeStringTable other && other.Equals(this);

        /// <summary>
        ///     Returns the hash code for this instance.
        /// </summary>
        /// <returns>The hash code for this instance.</returns>
        public override int GetHashCode() => NativeHashCode.GetHashCode(this);

        /// <summary>
        ///     Returns the string representation of this instance.
        /// </summary>
        /// <returns>The string representation of this instance.</returns>
        public override string ToString() => "NativeStringTable";

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(NativeStringTable left, NativeStringTable right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(NativeStringTable left, NativeStringTable right) => !left.Equals(right);

        /// <summary>
        ///     Determines the entry page for a zero-based index.
        /// </summary>
        /// <param name="state">The table state.</param>
        /// <param name="index">The zero-based entry index.</param>
        /// <param name="offset">The index relative to the returned page.</param>
        /// <returns>The page address.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Entry* FindPage(State* state, int index, out int offset)
        {
            var tail = index.WrappingSub(state->InitialCapacity);
            if (tail < 0)
            {
                offset = index;
                return UnsafeHelpers.AddByteOffset<Entry>(state, Isize.FromI32Unchecked(Unsafe.SizeOf<State>()));
            }

            var ordinal = tail.WrappingAdd(PAGE_LENGTH);
            var shift = BitOperationsHelpers.Log2(U32.FromI32Unchecked(ordinal));
            offset = ordinal ^ (1 << shift);
            return (Entry*)Unsafe.Add(ref Unsafe.AsRef<nuint>(state->Pages), Isize.FromI32Unchecked(shift.WrappingSub(PAGE_SHIFT)));
        }

        /// <summary>
        ///     Allocates the next entry page without moving the earlier pages.
        /// </summary>
        /// <param name="state">The owner of the pages.</param>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <remarks>
        ///     Page lengths double from eight entries, and the first call also allocates the page directory.
        /// </remarks>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AddEntryPage(State* state)
        {
            var index = state->PageCount;
            var capacity = Math.Min(PAGE_LENGTH << index, MAX_CAPACITY.WrappingSub(state->EntryCapacity));
            var page = NativeMemoryAllocator.AlignedAlloc<Entry>(Usize.FromI32Unchecked(capacity));
            if (index == 0)
                state->Pages = NativeMemoryAllocator.AlignedAlloc<nuint>(Usize.FromI32Unchecked(DIRECTORY_LENGTH));

            Unsafe.Add(ref Unsafe.AsRef<nuint>(state->Pages), Isize.FromI32Unchecked(index)) = Usize.FromPtrUnchecked(page);
            state->NextEntry = page;
            state->PageCount = index.WrappingAdd(1);
            state->EntryCapacity = state->EntryCapacity.WrappingAdd(capacity);
        }

        /// <summary>
        ///     Saves text in an immutable range owned by the table.
        /// </summary>
        /// <param name="state">The owner of the text blocks.</param>
        /// <param name="text">The text to copy.</param>
        /// <returns>The stored address, or null for empty text.</returns>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required text allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static char* SaveText(State* state, ReadOnlySpan<char> text)
        {
            var length = text.Length;
            if (length == 0)
                return null;

            var recentLength = state->RecentLength;
            if (length >= MIN_SHARE_LENGTH && recentLength >= MIN_SHARE_LENGTH && length != recentLength && TryShare(state, text, out var shared))
                return shared;

            if (length > state->Remaining)
                return SaveInNewBlock(state, text);

            var address = state->Cursor;
            text.CopyTo(MemoryMarshal.CreateSpan(ref Unsafe.AsRef<char>(address), length));
            state->Cursor = UnsafeHelpers.Add<char>(address, Isize.FromI32Unchecked(length));
            state->Remaining = state->Remaining.WrappingSub(length);
            state->RecentText = address;
            state->RecentLength = length;
            return address;
        }

        /// <summary>
        ///     Reuses a contiguous prefix or suffix of the last stored range, or extends that range in place.
        /// </summary>
        /// <param name="state">The owner of the text blocks.</param>
        /// <param name="text">The text to save.</param>
        /// <param name="address">The shared start on success.</param>
        /// <returns><see langword="true" /> if the range could be shared; otherwise, <see langword="false" />.</returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool TryShare(State* state, ReadOnlySpan<char> text, out char* address)
        {
            var length = text.Length;
            var recent = state->RecentText;
            var recentLength = state->RecentLength;
            var source = MemoryMarshal.CreateReadOnlySpan(ref Unsafe.AsRef<char>(recent), recentLength);
            if (length < recentLength)
            {
                if (text.SequenceEqual(source.Slice(0, length)))
                {
                    address = recent;
                    return true;
                }

                var offset = recentLength.WrappingSub(length);
                if (text.SequenceEqual(source.Slice(offset)))
                {
                    address = UnsafeHelpers.Add<char>(recent, Isize.FromI32Unchecked(offset));
                    return true;
                }
            }
            else
            {
                var tailLength = length.WrappingSub(recentLength);
                if (tailLength <= state->Remaining && UnsafeHelpers.Add<char>(recent, Isize.FromI32Unchecked(recentLength)) == state->Cursor && source.SequenceEqual(text.Slice(0, recentLength)))
                {
                    text.Slice(recentLength).CopyTo(MemoryMarshal.CreateSpan(ref Unsafe.AsRef<char>(state->Cursor), tailLength));
                    state->Cursor = UnsafeHelpers.Add<char>(state->Cursor, Isize.FromI32Unchecked(tailLength));
                    state->Remaining = state->Remaining.WrappingSub(tailLength);
                    state->RecentLength = length;
                    address = recent;
                    return true;
                }
            }

            address = null;
            return false;
        }

        /// <summary>
        ///     Saves text in a new shared block or a dedicated large block.
        /// </summary>
        /// <param name="state">The owner of the text blocks.</param>
        /// <param name="text">The text to copy.</param>
        /// <returns>The stored address.</returns>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required text allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static char* SaveInNewBlock(State* state, ReadOnlySpan<char> text)
        {
            var length = text.Length;
            var shared = length <= MAX_SHARED_TEXT;
            var capacity = shared ? Math.Max(length, Math.Max(MIN_TEXT_BLOCK, Math.Min(MAX_TEXT_BLOCK, state->BlockLength.WrappingMul(2)))) : length;
            var bytes = Usize.FromI32Unchecked(Unsafe.SizeOf<TextBlock>()) + Usize.FromI32Unchecked(capacity) * Usize.FromI32Unchecked(Unsafe.SizeOf<char>());
            var block = (TextBlock*)NativeMemoryAllocator.AlignedAlloc(bytes, UnsafeUtilities.AlignOf<TextBlock>());
            block->Next = state->Blocks;
            state->Blocks = block;
            var address = UnsafeHelpers.AddByteOffset<char>(block, Isize.FromI32Unchecked(Unsafe.SizeOf<TextBlock>()));
            text.CopyTo(MemoryMarshal.CreateSpan(ref Unsafe.AsRef<char>(address), length));
            if (shared)
            {
                state->Cursor = UnsafeHelpers.Add<char>(address, Isize.FromI32Unchecked(length));
                state->Remaining = capacity.WrappingSub(length);
                state->BlockLength = capacity;
            }

            state->RecentText = address;
            state->RecentLength = length;
            return address;
        }

        /// <summary>
        ///     Inserts a string that is absent from the index.
        /// </summary>
        /// <param name="state">The table state.</param>
        /// <param name="text">The code units to copy.</param>
        /// <param name="hashCode">The text hash code.</param>
        /// <param name="bucket">The vacant bucket returned by the lookup.</param>
        /// <returns>The new one-based entry number.</returns>
        /// <exception cref="OverflowException">
        ///     Thrown when the bucket count cannot be doubled.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required index identifier byte count exceeds the maximum native-sized unsigned integer on a 32-bit
        ///     process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required index allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required text allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int Insert(State* state, ReadOnlySpan<char> text, uint hashCode, int bucket)
        {
            var count = state->Count;
            ref var index = ref state->Index;
            if (count == index.Capacity)
            {
                var capacity = index.Mask.WrappingAdd(1) * 2;
                GrowIndex(state, capacity);
                bucket = FindVacant(ref index, hashCode);
            }

            if (count == state->EntryCapacity)
                AddEntryPage(state);

            var next = state->NextEntry;
            ref var entry = ref Unsafe.AsRef<Entry>(next);
            entry.Length = text.Length;
            entry.HashCode = hashCode;
            if (text.Length != 0 && text.Length <= Unsafe.SizeOf<nuint>() / Unsafe.SizeOf<char>())
                text.CopyTo(MemoryMarshal.CreateSpan(ref Unsafe.As<nuint, char>(ref entry.Data), text.Length));
            else
                entry.Data = Usize.FromPtrUnchecked(SaveText(state, text));

            var id = count.WrappingAdd(1);
            Publish(ref index, bucket, hashCode, id);
            state->NextEntry = UnsafeHelpers.Add<Entry>(next, Isize.FromI32Unchecked(1));
            state->Count = id;
            return id;
        }

        /// <summary>
        ///     Allocates a zeroed index block with an extra control group for wrapped loads.
        /// </summary>
        /// <param name="buckets">The power-of-two bucket count.</param>
        /// <returns>The empty index.</returns>
        /// <exception cref="OverflowException">
        ///     Thrown when the required index identifier byte count exceeds the maximum native-sized unsigned integer on a 32-bit
        ///     process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required index allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Index AllocateIndex(int buckets)
        {
            var capacity = buckets.WrappingSub(buckets >> 2);
            var slotSize = capacity <= NARROW_LIMIT ? Unsafe.SizeOf<ushort>() : Unsafe.SizeOf<int>();
            var idBytes = Usize.FromI32Unchecked(buckets) * Usize.FromI32Unchecked(slotSize);
            var controlBytes = Usize.FromI32Unchecked(buckets.WrappingAdd(Unsafe.SizeOf<nuint>()));
            var bytes = idBytes + controlBytes;
            var ids = (byte*)NativeMemoryAllocator.AlignedAllocZeroed(bytes, UnsafeUtilities.AlignOf<int>());
            var controls = UnsafeHelpers.AddByteOffset<byte>(ids, Isize.FromUsizeUnchecked(idBytes));
            return Index.Create(ids, controls, buckets.WrappingSub(1), capacity);
        }

        /// <summary>
        ///     Rebuilds the bucket index without moving the entries or hashing the text again.
        /// </summary>
        /// <param name="state">The owner of the index.</param>
        /// <param name="buckets">The new bucket count.</param>
        /// <exception cref="OverflowException">
        ///     Thrown when the required index identifier byte count exceeds the maximum native-sized unsigned integer on a 32-bit
        ///     process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required index allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void GrowIndex(State* state, int buckets)
        {
            var replacement = AllocateIndex(buckets);
            var count = state->Count;
            var start = Math.Min(count, state->InitialCapacity);
            var initial = UnsafeHelpers.AddByteOffset<Entry>(state, Isize.FromI32Unchecked(Unsafe.SizeOf<State>()));
            PublishPage(ref replacement, initial, 0, start);
            for (var i = 0; start < count; i = i.WrappingAdd(1))
            {
                var page = (Entry*)Unsafe.Add(ref Unsafe.AsRef<nuint>(state->Pages), Isize.FromI32Unchecked(i));
                var pageLength = Math.Min(PAGE_LENGTH << i, count.WrappingSub(start));
                PublishPage(ref replacement, page, start, pageLength);
                start = start.WrappingAdd(pageLength);
            }

            NativeMemoryAllocator.AlignedFree(state->Index.Ids);
            state->Index = replacement;
        }

        /// <summary>
        ///     Adds the populated entries from one page to a rebuilt index.
        /// </summary>
        /// <param name="index">The rebuilt index.</param>
        /// <param name="page">The entry page.</param>
        /// <param name="start">The table-wide index of the first entry in the page.</param>
        /// <param name="count">The number of occupied entries in the page.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void PublishPage(ref Index index, Entry* page, int start, int count)
        {
            ref var entries = ref Unsafe.AsRef<Entry>(page);
            for (var i = 0; i < count; i = i.WrappingAdd(1))
            {
                var hashCode = Unsafe.Add(ref entries, Isize.FromI32Unchecked(i)).HashCode;
                Publish(ref index, FindVacant(ref index, hashCode), hashCode, start.WrappingAdd(i).WrappingAdd(1));
            }
        }

        /// <summary>
        ///     Probes an allocated index for a text key.
        /// </summary>
        /// <param name="state">The table state.</param>
        /// <param name="text">The query.</param>
        /// <param name="hashCode">The text hash code.</param>
        /// <returns>The matching id, or the complement of an empty bucket.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int Find(State* state, ReadOnlySpan<char> text, uint hashCode)
        {
            ref var index = ref state->Index;
            var start = I32.FromU32Unchecked(hashCode) & index.Mask;
            var narrow = index.Capacity <= NARROW_LIMIT;
            var tag = Unsafe.AddByteOffset(ref Unsafe.AsRef<byte>(index.Controls), Isize.FromI32Unchecked(start));
            if (I32.FromU8Unchecked(tag) == 0)
                return ~start;

            if (tag.Equals(Fingerprint(hashCode)))
            {
                var id = narrow ? I32.FromU16Unchecked(Unsafe.Add(ref Unsafe.AsRef<ushort>(index.Ids), Isize.FromI32Unchecked(start))) : Unsafe.Add(ref Unsafe.AsRef<int>(index.Ids), Isize.FromI32Unchecked(start));
                if (Matches(state, id, text, hashCode))
                    return id;
            }

            return narrow ? FindInGroups(state, ref Unsafe.AsRef<ushort>(index.Ids), text, hashCode, start) : FindInGroups(state, ref Unsafe.AsRef<int>(index.Ids), text, hashCode, start);
        }

        /// <summary>
        ///     Converts either bucket representation into a one-based entry number.
        /// </summary>
        /// <param name="slot">The occupied or zero bucket.</param>
        /// <typeparam name="TSlot">The bucket's native representation.</typeparam>
        /// <returns>The decoded bucket value.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int DecodeId<TSlot>(TSlot slot) where TSlot : unmanaged => Unsafe.SizeOf<TSlot>() == Unsafe.SizeOf<ushort>() ? I32.FromU16Unchecked(Unsafe.As<TSlot, ushort>(ref slot)) : Unsafe.As<TSlot, int>(ref slot);

        /// <summary>
        ///     Probes control groups after the first bucket has been checked.
        /// </summary>
        /// <param name="state">The table state.</param>
        /// <param name="ids">The first bucket.</param>
        /// <param name="text">The query.</param>
        /// <param name="hashCode">The text hash code.</param>
        /// <param name="position">The first bucket in the probe sequence.</param>
        /// <typeparam name="TSlot">The bucket's native representation.</typeparam>
        /// <returns>The matching id, or the complement of an empty bucket.</returns>
        /// <remarks>
        ///     Fingerprint filtering follows the control-byte layout in the
        ///     <see href="https://abseil.io/about/design/swisstables">Swiss Tables design notes</see>.
        /// </remarks>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int FindInGroups<TSlot>(State* state, ref TSlot ids, ReadOnlySpan<char> text, uint hashCode, int position) where TSlot : unmanaged
        {
            ref var index = ref state->Index;
            ref var controls = ref Unsafe.AsRef<byte>(index.Controls);
            var highBits = Usize.FromU64Unchecked(CONTROL_HIGH_BITS);
            var ones = highBits >> 7;
            var pattern = Usize.FromU8Unchecked(Fingerprint(hashCode)).WrappingMul(ones);
            var laneMask = ~Usize.FromI32Unchecked(0xFF);
            var step = 0;
            while (true)
            {
                var group = BinaryPrimitivesHelpers.ReadUsizeLe(ref Unsafe.AddByteOffset(ref controls, Isize.FromI32Unchecked(position)));
                var difference = group ^ pattern;
                var matches = difference.WrappingSub(ones) & ~difference & highBits & laneMask;
                while (matches != Usize.FromI32Unchecked(0))
                {
                    var lane = BitOperationsHelpers.TrailingZeroCount(matches) >> 3;
                    var bucket = position.WrappingAdd(lane) & index.Mask;
                    var id = DecodeId(Unsafe.Add(ref ids, Isize.FromI32Unchecked(bucket)));
                    if (Matches(state, id, text, hashCode))
                        return id;

                    matches &= matches.WrappingSub(Usize.FromI32Unchecked(1));
                }

                var empty = ~group & highBits;
                if (empty != Usize.FromI32Unchecked(0))
                    return ~(position.WrappingAdd(BitOperationsHelpers.TrailingZeroCount(empty) >> 3) & index.Mask);

                step = step.WrappingAdd(Unsafe.SizeOf<nuint>());
                position = position.WrappingAdd(step) & index.Mask;
                laneMask = ~Usize.FromI32Unchecked(0);
            }
        }

        /// <summary>
        ///     Finds a free bucket for a key known to be absent.
        /// </summary>
        /// <param name="index">The allocated index.</param>
        /// <param name="hashCode">The hash code of the new key.</param>
        /// <returns>The vacant bucket.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int FindVacant(ref Index index, uint hashCode)
        {
            ref var controls = ref Unsafe.AsRef<byte>(index.Controls);
            var position = I32.FromU32Unchecked(hashCode & U32.FromI32Unchecked(index.Mask));
            var highBits = Usize.FromU64Unchecked(CONTROL_HIGH_BITS);
            var step = 0;
            while (true)
            {
                var group = BinaryPrimitivesHelpers.ReadUsizeLe(ref Unsafe.AddByteOffset(ref controls, Isize.FromI32Unchecked(position)));
                var empty = ~group & highBits;
                if (empty != Usize.FromI32Unchecked(0))
                    return position.WrappingAdd(BitOperationsHelpers.TrailingZeroCount(empty) >> 3) & index.Mask;

                step = step.WrappingAdd(Unsafe.SizeOf<nuint>());
                position = position.WrappingAdd(step) & index.Mask;
            }
        }

        /// <summary>
        ///     Sets a bucket's entry number and occupied control byte.
        /// </summary>
        /// <param name="index">The allocated index.</param>
        /// <param name="bucket">The vacant bucket.</param>
        /// <param name="hashCode">The text hash code.</param>
        /// <param name="id">The entry number.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void Publish(ref Index index, int bucket, uint hashCode, int id)
        {
            if (index.Capacity <= NARROW_LIMIT)
                Unsafe.Add(ref Unsafe.AsRef<ushort>(index.Ids), Isize.FromI32Unchecked(bucket)) = U16.FromI32Unchecked(id);
            else
                Unsafe.Add(ref Unsafe.AsRef<int>(index.Ids), Isize.FromI32Unchecked(bucket)) = id;

            ref var control = ref Unsafe.AsRef<byte>(index.Controls);
            var tag = Fingerprint(hashCode);
            Unsafe.AddByteOffset(ref control, Isize.FromI32Unchecked(bucket)) = tag;
            if (bucket < Unsafe.SizeOf<nuint>())
                Unsafe.AddByteOffset(ref control, Isize.FromI32Unchecked(index.Mask.WrappingAdd(1).WrappingAdd(bucket))) = tag;
        }

        /// <summary>
        ///     Compares a candidate's full hash and ordinal text.
        /// </summary>
        /// <param name="state">The table state.</param>
        /// <param name="id">The candidate id.</param>
        /// <param name="text">The query.</param>
        /// <param name="hashCode">The query hash code.</param>
        /// <returns><see langword="true" /> if the query matches the entry; otherwise, <see langword="false" />.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool Matches(State* state, int id, ReadOnlySpan<char> text, uint hashCode)
        {
            var page = FindPage(state, id.WrappingSub(1), out var offset);
            ref var entry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(page), Isize.FromI32Unchecked(offset));
            return entry.HashCode == hashCode && entry.Length == text.Length && text.SequenceEqual(GetText(ref entry));
        }

        /// <summary>
        ///     Exposes inline or block-backed text from a permanent entry page.
        /// </summary>
        /// <param name="entry">An entry in an allocated page.</param>
        /// <returns>The stored text.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ReadOnlySpan<char> GetText(ref Entry entry)
        {
            var length = entry.Length;
            ref var data = ref Unsafe.As<nuint, char>(ref entry.Data);
            if (U32.FromI32Unchecked(length.WrappingSub(1)) >= U32.FromI32Unchecked(Unsafe.SizeOf<nuint>() / Unsafe.SizeOf<char>()))
            {
                var address = (void*)entry.Data;
                data = ref Unsafe.AsRef<char>(address);
            }

            return MemoryMarshal.CreateReadOnlySpan(ref data, length);
        }

        /// <summary>
        ///     Encodes the occupied bit and seven hash bits in one control byte.
        /// </summary>
        /// <param name="hashCode">The full hash code.</param>
        /// <returns>The occupied control byte.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static byte Fingerprint(uint hashCode) => U8.FromU32Unchecked((hashCode >> 25) | 0x80U);

        /// <summary>
        ///     Contains the stable text address and the metadata for an interned value.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct Entry
        {
            /// <summary>
            ///     The inline UTF-16 code units or the address of the text block range.
            /// </summary>
            public nuint Data;

            /// <summary>
            ///     The text length in UTF-16 code units.
            /// </summary>
            public int Length;

            /// <summary>
            ///     The saved full hash code.
            /// </summary>
            public uint HashCode;
        }

        /// <summary>
        ///     Links a block to the previously allocated block. The UTF-16 payload follows the header.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct TextBlock
        {
            /// <summary>
            ///     The previous text block.
            /// </summary>
            public TextBlock* Next;
        }

        /// <summary>
        ///     Describes the bucket and control regions of an index allocation.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private readonly struct Index
        {
            /// <summary>
            ///     The bucket region that stores one-based entry numbers.
            /// </summary>
            public readonly byte* Ids;

            /// <summary>
            ///     The control-byte region that stores fingerprints.
            /// </summary>
            public readonly byte* Controls;

            /// <summary>
            ///     The number of buckets minus one.
            /// </summary>
            public readonly int Mask;

            /// <summary>
            ///     The maximum entry count before index growth.
            /// </summary>
            public readonly int Capacity;

            /// <summary>
            ///     Initializes the descriptor for an index allocation.
            /// </summary>
            /// <param name="ids">The entry-number region.</param>
            /// <param name="controls">The control-byte region.</param>
            /// <param name="mask">The bucket mask.</param>
            /// <param name="capacity">The entry limit.</param>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private Index(byte* ids, byte* controls, int mask, int capacity)
            {
                Ids = ids;
                Controls = controls;
                Mask = mask;
                Capacity = capacity;
            }

            /// <summary>
            ///     Creates an index descriptor for the specified allocation.
            /// </summary>
            /// <param name="ids">The entry-number region.</param>
            /// <param name="controls">The control-byte region.</param>
            /// <param name="mask">The bucket mask.</param>
            /// <param name="capacity">The entry limit.</param>
            /// <returns>The initialized index descriptor.</returns>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static Index Create(byte* ids, byte* controls, int mask, int capacity) => new(ids, controls, mask, capacity);
        }

        /// <summary>
        ///     Owns the index, entry pages, and text blocks.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct State : IDisposable
        {
            /// <summary>
            ///     The hash index.
            /// </summary>
            public Index Index;

            /// <summary>
            ///     The next unused entry in the current page.
            /// </summary>
            public Entry* NextEntry;

            /// <summary>
            ///     The addresses of the subsequent pages, in order of increasing page size.
            /// </summary>
            public nuint* Pages;

            /// <summary>
            ///     The allocated size of the first entry page.
            /// </summary>
            public int InitialCapacity;

            /// <summary>
            ///     The number of allocated subsequent entry pages.
            /// </summary>
            public int PageCount;

            /// <summary>
            ///     The total number of allocated entry slots.
            /// </summary>
            public int EntryCapacity;

            /// <summary>
            ///     The number of occupied entry slots.
            /// </summary>
            public int Count;

            /// <summary>
            ///     The head of the allocated text blocks.
            /// </summary>
            public TextBlock* Blocks;

            /// <summary>
            ///     The next free position in the shared text block.
            /// </summary>
            public char* Cursor;

            /// <summary>
            ///     The available length of the shared text block in code units.
            /// </summary>
            public int Remaining;

            /// <summary>
            ///     The total length of the current shared block in code units.
            /// </summary>
            public int BlockLength;

            /// <summary>
            ///     The address of the most recently copied or extended block-backed string.
            /// </summary>
            public char* RecentText;

            /// <summary>
            ///     The length of the most recently copied or extended block-backed string.
            /// </summary>
            public int RecentLength;

            /// <summary>
            ///     Performs application-defined tasks associated with
            ///     freeing, releasing, or resetting unmanaged resources.
            /// </summary>
            [MethodImpl(MethodImplOptions.NoInlining)]
            public readonly void Dispose()
            {
                NativeMemoryAllocator.AlignedFree(Index.Ids);

                if (PageCount != 0)
                {
                    ref var pages = ref Unsafe.AsRef<nuint>(Pages);
                    for (var i = 0; i < PageCount; i = i.WrappingAdd(1))
                        NativeMemoryAllocator.AlignedFree((void*)Unsafe.Add(ref pages, Isize.FromI32Unchecked(i)));

                    NativeMemoryAllocator.AlignedFree(Pages);
                }

                var block = Blocks;
                while (block != null)
                {
                    var next = block->Next;
                    NativeMemoryAllocator.AlignedFree(block);
                    block = next;
                }
            }
        }
    }
}