using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Represents a collection of key/value pairs that are accessible by the key or index.
    /// </summary>
    /// <typeparam name="TKey">The type of the keys in the dictionary.</typeparam>
    /// <typeparam name="TValue">The type of the values in the dictionary.</typeparam>
    [StructLayout(LayoutKind.Sequential)]
    [UnsafeCollection(FromType.Standard)]
    public unsafe struct UnsafeOrderedDictionary<TKey, TValue> : IIsCreated, IDisposable, IEquatable<UnsafeOrderedDictionary<TKey, TValue>>, ICountableIterable<KeyValuePair<TKey, TValue>> where TKey : unmanaged, IEquatable<TKey> where TValue : unmanaged
    {
        /// <summary>
        ///     Array of buckets.
        /// </summary>
        private int* _buckets;

        /// <summary>
        ///     Array of entries.
        /// </summary>
        private Entry* _entries;

        /// <summary>
        ///     Length of the bucket array.
        /// </summary>
        private int _bucketsLength;

        /// <summary>
        ///     Length of the entry array.
        /// </summary>
        private int _entriesLength;

        /// <summary>
        ///     Gets the number of elements.
        /// </summary>
        private int _count;

        /// <summary>
        ///     Used to keep the enumerator synchronized with the collection.
        /// </summary>
        private int _version;

        /// <summary>
        ///     Pre-computed multiplier for use on 64-bit performing faster modulo operations.
        /// </summary>
        private HashHelpers.FastModImpl _fastModImpl;

        /// <summary>
        ///     Gets or sets the value associated with the specified key.
        /// </summary>
        /// <param name="key">The key of the value to get or set.</param>
        /// <value>
        ///     The value associated with the specified key. If the specified key is not found, a get operation throws
        ///     a <see cref="KeyNotFoundException" />, and a set operation creates a new element with the specified key.
        /// </value>
        /// <exception cref="KeyNotFoundException">
        ///     Thrown when the property is retrieved and <paramref name="key" /> does not exist in the collection.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when setting a missing key requires growth and the byte count of the bucket
        ///     and entry arrays including any alignment padding exceeds the range of a native unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes in the .NET Standard 2.1 or .NET 5 builds when setting a missing key requires
        ///     growth and the built-in allocator's required byte count including alignment padding and allocation
        ///     metadata exceeds the maximum native-sized unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes in the .NET Standard 2.1 or .NET 5 builds when setting a missing key requires
        ///     growth and the built-in allocator's required allocation size is representable as a native-sized unsigned
        ///     integer but exceeds the maximum native-sized signed integer.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     Thrown on 64-bit processes when setting a missing key requires growth at a capacity of 2,147,483,587 or greater.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when the property is retrieved and memory allocation fails while formatting a missing key.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when setting a missing key requires growth and native memory allocation fails and the configured abort
        ///     callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when setting a missing key requires growth, <see cref="Capacity" /> is at most 3,599,684, and
        ///     memory allocation fails in the .NET Standard 2.1, .NET 5, or .NET 6 builds.
        /// </exception>
        public TValue this[TKey key]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            readonly get
            {
                if (!TryGetValue(key, out var obj))
                    ThrowHelpers.ThrowKeyNotFoundException(key);

                return obj;
            }
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => TryInsertOverwriteExisting(-1, key, value);
        }

        /// <summary>
        ///     Gets a value that indicates whether this has been allocated or initialized.
        /// </summary>
        public readonly bool IsCreated => _buckets != null;

        /// <summary>
        ///     Gets a value that indicates whether this is empty.
        /// </summary>
        public readonly bool IsEmpty => _count == 0;

        /// <summary>
        ///     Gets the number of elements contained in this.
        /// </summary>
        public readonly int Count => _count;

        /// <summary>
        ///     Gets the total number of elements the internal data structure can hold.
        /// </summary>
        public readonly int Capacity => _entriesLength;

        /// <summary>
        ///     Gets a collection containing the keys in the dictionary.
        /// </summary>
        [MustBePinned(SR.parameter_this)]
        public KeyCollection Keys => KeyCollection.From(UnsafeHelpers.AsPointer(ref this));

        /// <summary>
        ///     Gets a collection containing the values in the dictionary.
        /// </summary>
        [MustBePinned(SR.parameter_this)]
        public ValueCollection Values => ValueCollection.From(UnsafeHelpers.AsPointer(ref this));

        /// <summary>
        ///     Creates an ordered dictionary with the specified initial capacity.
        /// </summary>
        /// <param name="capacity">
        ///     The initial number of elements that the instance can hold. Must be non-negative.
        /// </param>
        /// <returns>A newly allocated ordered dictionary.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="capacity" /> is negative.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when the byte count of the bucket and entry arrays including any alignment
        ///     padding exceeds the range of a native unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes in the .NET Standard 2.1 or .NET 5 builds when the built-in allocator's
        ///     required byte count including alignment padding and allocation metadata exceeds the maximum native-sized
        ///     unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes in the .NET Standard 2.1 or .NET 5 builds when the built-in allocator's
        ///     required allocation size is representable as a native-sized unsigned integer but exceeds the maximum
        ///     native-sized signed integer.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when <paramref name="capacity" /> is between zero and 7,199,369, inclusive, and memory allocation
        ///     fails in the .NET Standard 2.1, .NET 5, or .NET 6 builds.
        /// </exception>
        /// <remarks>
        ///     The requested capacity is clamped to a minimum of 2; read <see cref="Capacity" /> for the effective value.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UnsafeOrderedDictionary<TKey, TValue> Create(int capacity)
        {
            ThrowHelpers.ThrowIfNegative(capacity, ExceptionArgument.capacity);
            capacity = Math.Max(capacity, 2);
            UnsafeOrderedDictionary<TKey, TValue> value = default;
            value.Initialize(capacity);
            return value;
        }

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public readonly bool Equals(UnsafeOrderedDictionary<TKey, TValue> other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public readonly override bool Equals(object? obj) => obj is UnsafeOrderedDictionary<TKey, TValue> other && other.Equals(this);

        /// <summary>
        ///     Returns the hash code for this instance.
        /// </summary>
        /// <returns>The hash code for this instance.</returns>
        public readonly override int GetHashCode() => NativeHashCode.GetHashCode(this);

        /// <summary>
        ///     Returns the string representation of this instance.
        /// </summary>
        /// <returns>The string representation of this instance.</returns>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        public readonly override string ToString() => SR.Format("UnsafeOrderedDictionary<{0}, {1}>", SR.GetTypeName(typeof(TKey)), SR.GetTypeName(typeof(TValue)));

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(UnsafeOrderedDictionary<TKey, TValue> left, UnsafeOrderedDictionary<TKey, TValue> right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(UnsafeOrderedDictionary<TKey, TValue> left, UnsafeOrderedDictionary<TKey, TValue> right) => !left.Equals(right);

        /// <summary>
        ///     Performs application-defined tasks associated with
        ///     freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        public readonly void Dispose() => NativeMemoryAllocator.AlignedFree(_buckets);

        /// <summary>
        ///     Clears the contents of this.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Clear()
        {
            var count = _count;
            if (count > 0)
            {
                UnsafeUtilities.Set(ref Unsafe.AsRef<byte>(_buckets), U8.FromI32Unchecked(0), Usize.FromI32Unchecked(_bucketsLength).WrappingMul(Usize.FromI32Unchecked(Unsafe.SizeOf<int>())));
                UnsafeUtilities.Set(ref Unsafe.AsRef<byte>(_entries), U8.FromI32Unchecked(0), Usize.FromI32Unchecked(count).WrappingMul(Usize.FromI32Unchecked(Unsafe.SizeOf<Entry>())));
                _count = 0;
                _version = _version.WrappingAdd(1);
            }
        }

        /// <summary>
        ///     Adds the specified key and value to this.
        /// </summary>
        /// <param name="key">The key of the element to add.</param>
        /// <param name="value">The value of the element to add.</param>
        /// <exception cref="ArgumentException">
        ///     Thrown when an element with the same key already exists in this.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when inserting a new element requires growth and the byte count of the bucket
        ///     and entry arrays including any alignment padding exceeds the range of a native unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes in the .NET Standard 2.1 or .NET 5 builds when inserting a new element
        ///     requires growth and the built-in allocator's required byte count including alignment padding
        ///     and allocation metadata exceeds the maximum native-sized unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes in the .NET Standard 2.1 or .NET 5 builds when inserting a new element
        ///     requires growth and the built-in allocator's required allocation size is representable as a native-sized
        ///     unsigned integer but exceeds the maximum native-sized signed integer.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     Thrown on 64-bit processes when inserting a new element requires growth at a capacity of 2,147,483,587 or greater.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when inserting a new element requires growth and native memory allocation fails and the configured abort
        ///     callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when inserting a new element requires growth, <see cref="Capacity" /> is at most 3,599,684, and
        ///     memory allocation fails in the .NET Standard 2.1, .NET 5, or .NET 6 builds.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails while formatting the duplicate key.</exception>
        public void Add(TKey key, TValue value) => TryInsertThrowOnExisting(-1, key, value);

        /// <summary>
        ///     Attempts to add the specified key and value to this.
        /// </summary>
        /// <param name="key">The key of the element to add.</param>
        /// <param name="value">The value of the element to add.</param>
        /// <returns>
        ///     <see langword="true" /> if the key/value pair was successfully
        ///     added to this; otherwise, <see langword="false" />.
        /// </returns>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when inserting a new element requires growth and the byte count of the bucket
        ///     and entry arrays including any alignment padding exceeds the range of a native unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes in the .NET Standard 2.1 or .NET 5 builds when inserting a new element
        ///     requires growth and the built-in allocator's required byte count including alignment padding
        ///     and allocation metadata exceeds the maximum native-sized unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes in the .NET Standard 2.1 or .NET 5 builds when inserting a new element
        ///     requires growth and the built-in allocator's required allocation size is representable as a native-sized
        ///     unsigned integer but exceeds the maximum native-sized signed integer.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     Thrown on 64-bit processes when inserting a new element requires growth at a capacity of 2,147,483,587 or greater.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when inserting a new element requires growth and native memory allocation fails and the configured abort
        ///     callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when inserting a new element requires growth, <see cref="Capacity" /> is at most 3,599,684, and
        ///     memory allocation fails in the .NET Standard 2.1, .NET 5, or .NET 6 builds.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryAdd(TKey key, TValue value) => TryInsertIgnoreInsertion(key, value);

        /// <summary>
        ///     Removes the value with the specified key from this.
        /// </summary>
        /// <param name="key">The key of the element to remove.</param>
        /// <returns>
        ///     <see langword="true" /> if the element is successfully found and
        ///     removed; otherwise, <see langword="false" />. This method returns
        ///     <see langword="false" /> if <paramref name="key" /> is not found in this.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Remove(TKey key)
        {
            var index = IndexOf(key);
            if (index >= 0)
            {
                var count = _count;
                RemoveEntryFromBucket(index);
                var entries = _entries;
                for (var entryIndex = index.WrappingAdd(1); entryIndex < count; entryIndex = entryIndex.WrappingAdd(1))
                {
                    Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(entryIndex.WrappingSub(1))) = Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(entryIndex));
                    UpdateBucketIndex(entryIndex, -1);
                }

                Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(_count = _count.WrappingSub(1))) = default;
                _version = _version.WrappingAdd(1);
                return true;
            }

            return false;
        }

        /// <summary>
        ///     Removes the value with the specified key from this, and
        ///     copies the element to the <paramref name="value" /> parameter.
        /// </summary>
        /// <param name="key">The key of the element to remove.</param>
        /// <param name="value">The removed element.</param>
        /// <returns>
        ///     <see langword="true" /> if the element is successfully
        ///     found and removed; otherwise, <see langword="false" />.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Remove(TKey key, out TValue value)
        {
            var index = IndexOf(key);
            if (index >= 0)
            {
                value = Unsafe.Add(ref Unsafe.AsRef<Entry>(_entries), Isize.FromI32Unchecked(index)).Value;
                var count = _count;
                RemoveEntryFromBucket(index);
                var entries = _entries;
                for (var entryIndex = index.WrappingAdd(1); entryIndex < count; entryIndex = entryIndex.WrappingAdd(1))
                {
                    Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(entryIndex.WrappingSub(1))) = Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(entryIndex));
                    UpdateBucketIndex(entryIndex, -1);
                }

                Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(_count = _count.WrappingSub(1))) = default;
                _version = _version.WrappingAdd(1);
                return true;
            }

            value = default;
            return false;
        }

        /// <summary>
        ///     Removes the item at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index of the item to remove.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is greater than or equal to <see cref="Count" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void RemoveAt(int index)
        {
            var count = _count;
            ThrowHelpers.ThrowIfGreaterThanOrEqual(U32.FromI32Unchecked(index), U32.FromI32Unchecked(count), ExceptionArgument.index);
            RemoveEntryFromBucket(index);
            var entries = _entries;
            for (var entryIndex = index.WrappingAdd(1); entryIndex < count; entryIndex = entryIndex.WrappingAdd(1))
            {
                Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(entryIndex.WrappingSub(1))) = Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(entryIndex));
                UpdateBucketIndex(entryIndex, -1);
            }

            Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(_count = _count.WrappingSub(1))) = default;
            _version = _version.WrappingAdd(1);
        }

        /// <summary>
        ///     Removes the item at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index of the item to remove.</param>
        /// <param name="keyValuePair">The removed key/value pair at the specified index.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is greater than or equal to <see cref="Count" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void RemoveAt(int index, out KeyValuePair<TKey, TValue> keyValuePair)
        {
            var count = _count;
            ThrowHelpers.ThrowIfGreaterThanOrEqual(U32.FromI32Unchecked(index), U32.FromI32Unchecked(count), ExceptionArgument.index);
            ref var local = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_entries), Isize.FromI32Unchecked(index));
            keyValuePair = new KeyValuePair<TKey, TValue>(local.Key, local.Value);
            RemoveEntryFromBucket(index);
            var entries = _entries;
            for (var entryIndex = index.WrappingAdd(1); entryIndex < count; entryIndex = entryIndex.WrappingAdd(1))
            {
                Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(entryIndex.WrappingSub(1))) = Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(entryIndex));
                UpdateBucketIndex(entryIndex, -1);
            }

            Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(_count = _count.WrappingSub(1))) = default;
            _version = _version.WrappingAdd(1);
        }

        /// <summary>
        ///     Removes the item at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index of the item to remove.</param>
        /// <returns>
        ///     <see langword="true" /> if the item is successfully removed; otherwise, <see langword="false" />.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryRemoveAt(int index)
        {
            var count = _count;
            if (U32.FromI32Unchecked(index) >= U32.FromI32Unchecked(count))
                return false;

            RemoveEntryFromBucket(index);
            var entries = _entries;
            for (var entryIndex = index.WrappingAdd(1); entryIndex < count; entryIndex = entryIndex.WrappingAdd(1))
            {
                Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(entryIndex.WrappingSub(1))) = Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(entryIndex));
                UpdateBucketIndex(entryIndex, -1);
            }

            Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(_count = _count.WrappingSub(1))) = default;
            _version = _version.WrappingAdd(1);
            return true;
        }

        /// <summary>
        ///     Removes the item at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index of the item to remove.</param>
        /// <param name="keyValuePair">
        ///     When this method returns, contains the removed key/value pair at the specified index
        ///     if the index is valid; otherwise, the default value for the type of the
        ///     <paramref name="keyValuePair" /> parameter. This parameter is passed uninitialized.
        /// </param>
        /// <returns>
        ///     <see langword="true" /> if the item is successfully removed; otherwise, <see langword="false" />.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryRemoveAt(int index, out KeyValuePair<TKey, TValue> keyValuePair)
        {
            var count = _count;
            if (U32.FromI32Unchecked(index) >= U32.FromI32Unchecked(count))
            {
                keyValuePair = default;
                return false;
            }

            ref var local = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_entries), Isize.FromI32Unchecked(index));
            keyValuePair = new KeyValuePair<TKey, TValue>(local.Key, local.Value);
            RemoveEntryFromBucket(index);
            var entries = _entries;
            for (var entryIndex = index.WrappingAdd(1); entryIndex < count; entryIndex = entryIndex.WrappingAdd(1))
            {
                Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(entryIndex.WrappingSub(1))) = Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(entryIndex));
                UpdateBucketIndex(entryIndex, -1);
            }

            Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(_count = _count.WrappingSub(1))) = default;
            _version = _version.WrappingAdd(1);
            return true;
        }

        /// <summary>
        ///     Determines whether this contains the specified key.
        /// </summary>
        /// <param name="key">The key to locate in this.</param>
        /// <returns>
        ///     <see langword="true" /> if this contains an element with
        ///     the specified key; otherwise, <see langword="false" />.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly bool ContainsKey(TKey key) => IndexOf(key) >= 0;

        /// <summary>
        ///     Gets the value associated with the specified key.
        /// </summary>
        /// <param name="key">The key of the value to get.</param>
        /// <param name="value">
        ///     When this method returns, contains the value associated with the specified
        ///     key, if the key is found; otherwise, the default value for the type of the
        ///     <paramref name="value" /> parameter. This parameter is passed uninitialized.
        /// </param>
        /// <returns>
        ///     <see langword="true" /> if this contains an element with
        ///     the specified key; otherwise, <see langword="false" />.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly bool TryGetValue(TKey key, out TValue value)
        {
            var index = IndexOf(key);
            if (index >= 0)
            {
                value = Unsafe.Add(ref Unsafe.AsRef<Entry>(_entries), Isize.FromI32Unchecked(index)).Value;
                return true;
            }

            value = default;
            return false;
        }

        /// <summary>
        ///     Gets a reference to the value associated with the specified key.
        /// </summary>
        /// <param name="key">The key of the value to get.</param>
        /// <param name="value">
        ///     When this method returns, contains a reference to the value associated with the specified
        ///     key, if the key is found; otherwise, the default value for the type of the
        ///     <paramref name="value" /> parameter. This parameter is passed uninitialized.
        /// </param>
        /// <returns>
        ///     <see langword="true" /> if this contains an element with
        ///     the specified key; otherwise, <see langword="false" />.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly bool TryGetValueReference(TKey key, out NativePtr<TValue> value)
        {
            var index = IndexOf(key);
            if (index >= 0)
            {
                value = NativePtr<TValue>.From(UnsafeHelpers.AsPointer(ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_entries), Isize.FromI32Unchecked(index)).Value));
                return true;
            }

            value = default;
            return false;
        }

        /// <summary>
        ///     Gets either a ref to a <typeparamref name="TValue" />
        ///     in this or a ref null if it does not exist in this.
        /// </summary>
        /// <param name="key">The key used for lookup.</param>
        /// <returns>A reference to the value if the key is found; otherwise, a null reference.</returns>
        /// <remarks>
        ///     Items should not be added or removed from this while the ref <typeparamref name="TValue" />
        ///     is in use. The ref null can be detected using <see cref="Unsafe.IsNullRef" />.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly ref TValue GetValueRefOrNullRef(TKey key)
        {
            var index = IndexOf(key);
            return ref index >= 0 ? ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_entries), Isize.FromI32Unchecked(index)).Value : ref Unsafe.NullRef<TValue>();
        }

        /// <summary>
        ///     Gets either a ref to a <typeparamref name="TValue" />
        ///     in this or a ref null if it does not exist in this.
        /// </summary>
        /// <param name="key">The key used for lookup.</param>
        /// <param name="exists">Whether or not the given key already existed in this.</param>
        /// <returns>A reference to the value if the key is found; otherwise, a null reference.</returns>
        /// <remarks>
        ///     Items should not be added or removed from this while the ref <typeparamref name="TValue" />
        ///     is in use. The ref null can be detected using <see cref="Unsafe.IsNullRef" />.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly ref TValue GetValueRefOrNullRef(TKey key, out bool exists)
        {
            var index = IndexOf(key);
            if (index >= 0)
            {
                exists = true;
                return ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_entries), Isize.FromI32Unchecked(index)).Value;
            }

            exists = false;
            return ref Unsafe.NullRef<TValue>();
        }

        /// <summary>
        ///     Gets a ref to a <typeparamref name="TValue" /> in this, adding
        ///     a new entry with a default value if it does not exist in this.
        /// </summary>
        /// <param name="key">The key used for lookup.</param>
        /// <returns>A reference to the value associated with the specified key.</returns>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when inserting a new element requires growth and the byte count of the bucket
        ///     and entry arrays including any alignment padding exceeds the range of a native unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes in the .NET Standard 2.1 or .NET 5 builds when inserting a new element
        ///     requires growth and the built-in allocator's required byte count including alignment padding
        ///     and allocation metadata exceeds the maximum native-sized unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes in the .NET Standard 2.1 or .NET 5 builds when inserting a new element
        ///     requires growth and the built-in allocator's required allocation size is representable as a native-sized
        ///     unsigned integer but exceeds the maximum native-sized signed integer.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     Thrown on 64-bit processes when inserting a new element requires growth at a capacity of 2,147,483,587 or greater.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when inserting a new element requires growth and native memory allocation fails and the configured abort
        ///     callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when inserting a new element requires growth, <see cref="Capacity" /> is at most 3,599,684, and
        ///     memory allocation fails in the .NET Standard 2.1, .NET 5, or .NET 6 builds.
        /// </exception>
        /// <remarks>
        ///     Items should not be added to or removed from this
        ///     while the ref <typeparamref name="TValue" /> is in use.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref TValue GetValueRefOrAddDefault(TKey key)
        {
            var outHashCode = 0U;
            var outCollisionCount = 0U;
            var index1 = IndexOf(key, ref outHashCode, ref outCollisionCount);
            if (index1 >= 0)
                return ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_entries), Isize.FromI32Unchecked(index1)).Value;

            var index = _count;
            var entries = _entries;
            if (_entriesLength == _count)
            {
                Resize(HashHelpers.ExpandPrime(_entriesLength));
                entries = _entries;
            }

            for (var entryIndex = _count.WrappingSub(1); entryIndex >= index; entryIndex = entryIndex.WrappingSub(1))
            {
                Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(entryIndex.WrappingAdd(1))) = Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(entryIndex));
                UpdateBucketIndex(entryIndex, 1);
            }

            ref var local = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(index));
            local.HashCode = outHashCode;
            local.Key = key;
            local.Value = default;
            PushEntryIntoBucket(ref local, index);
            _count = _count.WrappingAdd(1);
            _version = _version.WrappingAdd(1);
            return ref local.Value;
        }

        /// <summary>
        ///     Gets a ref to a <typeparamref name="TValue" /> in this, adding
        ///     a new entry with a default value if it does not exist in this.
        /// </summary>
        /// <param name="key">The key used for lookup.</param>
        /// <param name="exists">Whether or not the given key already existed in this.</param>
        /// <returns>A reference to the value associated with the specified key.</returns>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when inserting a new element requires growth and the byte count of the bucket
        ///     and entry arrays including any alignment padding exceeds the range of a native unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes in the .NET Standard 2.1 or .NET 5 builds when inserting a new element
        ///     requires growth and the built-in allocator's required byte count including alignment padding
        ///     and allocation metadata exceeds the maximum native-sized unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes in the .NET Standard 2.1 or .NET 5 builds when inserting a new element
        ///     requires growth and the built-in allocator's required allocation size is representable as a native-sized
        ///     unsigned integer but exceeds the maximum native-sized signed integer.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     Thrown on 64-bit processes when inserting a new element requires growth at a capacity of 2,147,483,587 or greater.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when inserting a new element requires growth and native memory allocation fails and the configured abort
        ///     callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when inserting a new element requires growth, <see cref="Capacity" /> is at most 3,599,684, and
        ///     memory allocation fails in the .NET Standard 2.1, .NET 5, or .NET 6 builds.
        /// </exception>
        /// <remarks>
        ///     Items should not be added to or removed from this
        ///     while the ref <typeparamref name="TValue" /> is in use.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref TValue GetValueRefOrAddDefault(TKey key, out bool exists)
        {
            var outHashCode = 0U;
            var outCollisionCount = 0U;
            var index1 = IndexOf(key, ref outHashCode, ref outCollisionCount);
            if (index1 >= 0)
            {
                exists = true;
                return ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_entries), Isize.FromI32Unchecked(index1)).Value;
            }

            var index = _count;
            var entries = _entries;
            if (_entriesLength == _count)
            {
                Resize(HashHelpers.ExpandPrime(_entriesLength));
                entries = _entries;
            }

            for (var entryIndex = _count.WrappingSub(1); entryIndex >= index; entryIndex = entryIndex.WrappingSub(1))
            {
                Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(entryIndex.WrappingAdd(1))) = Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(entryIndex));
                UpdateBucketIndex(entryIndex, 1);
            }

            ref var local = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(index));
            local.HashCode = outHashCode;
            local.Key = key;
            local.Value = default;
            PushEntryIntoBucket(ref local, index);
            _count = _count.WrappingAdd(1);
            _version = _version.WrappingAdd(1);
            exists = false;
            return ref local.Value;
        }

        /// <summary>
        ///     Gets the key at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index of the pair to get.</param>
        /// <returns>The key at the specified index.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is greater than or equal to <see cref="Count" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly TKey GetKeyAt(int index)
        {
            ThrowHelpers.ThrowIfGreaterThanOrEqual(U32.FromI32Unchecked(index), U32.FromI32Unchecked(_count), ExceptionArgument.index);
            ref var local = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_entries), Isize.FromI32Unchecked(index));
            return local.Key;
        }

        /// <summary>
        ///     Gets the value at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index of the pair to get.</param>
        /// <returns>A reference to the value at the specified index.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is greater than or equal to <see cref="Count" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly ref TValue GetValueAt(int index)
        {
            ThrowHelpers.ThrowIfGreaterThanOrEqual(U32.FromI32Unchecked(index), U32.FromI32Unchecked(_count), ExceptionArgument.index);
            ref var local = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_entries), Isize.FromI32Unchecked(index));
            return ref local.Value;
        }

        /// <summary>
        ///     Gets the key at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index of the element to get.</param>
        /// <param name="key">
        ///     When this method returns, contains the key at the specified index if
        ///     the index is valid; otherwise, the default value for the type of the
        ///     <paramref name="key" /> parameter. This parameter is passed uninitialized.
        /// </param>
        /// <returns>
        ///     <see langword="true" /> if the specified index is valid and
        ///     the key was retrieved; otherwise, <see langword="false" />.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly bool TryGetKeyAt(int index, out TKey key)
        {
            if (U32.FromI32Unchecked(index) >= U32.FromI32Unchecked(_count))
            {
                key = default;
                return false;
            }

            ref var local = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_entries), Isize.FromI32Unchecked(index));
            key = local.Key;
            return true;
        }

        /// <summary>
        ///     Gets the value at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index of the element to get.</param>
        /// <param name="value">
        ///     When this method returns, contains the value at the specified index if
        ///     the index is valid; otherwise, the default value for the type of the
        ///     <paramref name="value" /> parameter. This parameter is passed uninitialized.
        /// </param>
        /// <returns>
        ///     <see langword="true" /> if the specified index is valid and
        ///     the value was retrieved; otherwise, <see langword="false" />.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly bool TryGetValueAt(int index, out TValue value)
        {
            if (U32.FromI32Unchecked(index) >= U32.FromI32Unchecked(_count))
            {
                value = default;
                return false;
            }

            ref var local = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_entries), Isize.FromI32Unchecked(index));
            value = local.Value;
            return true;
        }

        /// <summary>
        ///     Gets a reference to the value at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index of the element to get.</param>
        /// <param name="value">
        ///     When this method returns, contains a reference to the value at the specified
        ///     index if the index is valid; otherwise, the default value for the type of the
        ///     <paramref name="value" /> parameter. This parameter is passed uninitialized.
        /// </param>
        /// <returns>
        ///     <see langword="true" /> if the specified index is valid and
        ///     the value was retrieved; otherwise, <see langword="false" />.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly bool TryGetValueReferenceAt(int index, out NativePtr<TValue> value)
        {
            if (U32.FromI32Unchecked(index) >= U32.FromI32Unchecked(_count))
            {
                value = default;
                return false;
            }

            ref var local = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_entries), Isize.FromI32Unchecked(index));
            value = NativePtr<TValue>.From(UnsafeHelpers.AsPointer(ref local.Value));
            return true;
        }

        /// <summary>
        ///     Gets the key/value pair at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index of the pair to get.</param>
        /// <returns>The element at the specified index.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is greater than or equal to <see cref="Count" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly KeyValuePair<TKey, TValue> GetAt(int index)
        {
            ThrowHelpers.ThrowIfGreaterThanOrEqual(U32.FromI32Unchecked(index), U32.FromI32Unchecked(_count), ExceptionArgument.index);
            ref var local = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_entries), Isize.FromI32Unchecked(index));
            return new KeyValuePair<TKey, TValue>(local.Key, local.Value);
        }

        /// <summary>
        ///     Gets the key/value pair and a reference to its value at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index of the pair to get.</param>
        /// <returns>A pair containing the key and a pointer to the value at the specified index.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is greater than or equal to <see cref="Count" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly KeyValuePair<TKey, NativePtr<TValue>> GetReferenceAt(int index)
        {
            ThrowHelpers.ThrowIfGreaterThanOrEqual(U32.FromI32Unchecked(index), U32.FromI32Unchecked(_count), ExceptionArgument.index);
            ref var local = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_entries), Isize.FromI32Unchecked(index));
            return new KeyValuePair<TKey, NativePtr<TValue>>(local.Key, NativePtr<TValue>.From(UnsafeHelpers.AsPointer(ref local.Value)));
        }

        /// <summary>
        ///     Gets the key/value pair at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index of the element to get.</param>
        /// <param name="keyValuePair">
        ///     When this method returns, contains the key/value pair at the specified index
        ///     if the index is valid; otherwise, the default value for the type of the
        ///     <paramref name="keyValuePair" /> parameter. This parameter is passed uninitialized.
        /// </param>
        /// <returns>
        ///     <see langword="true" /> if the specified index is valid and
        ///     the key/value pair was retrieved; otherwise, <see langword="false" />.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly bool TryGetAt(int index, out KeyValuePair<TKey, TValue> keyValuePair)
        {
            if (U32.FromI32Unchecked(index) >= U32.FromI32Unchecked(_count))
            {
                keyValuePair = default;
                return false;
            }

            ref var local = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_entries), Isize.FromI32Unchecked(index));
            keyValuePair = new KeyValuePair<TKey, TValue>(local.Key, local.Value);
            return true;
        }

        /// <summary>
        ///     Gets the key/value pair and a reference to its value at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index of the element to get.</param>
        /// <param name="keyValuePair">
        ///     When this method returns, contains the key/value pair and a reference to its value at
        ///     the specified index if the index is valid; otherwise, the default value for the type of
        ///     the <paramref name="keyValuePair" /> parameter. This parameter is passed uninitialized.
        /// </param>
        /// <returns>
        ///     <see langword="true" /> if the specified index is valid and
        ///     the key/value pair was retrieved; otherwise, <see langword="false" />.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly bool TryGetReferenceAt(int index, out KeyValuePair<TKey, NativePtr<TValue>> keyValuePair)
        {
            if (U32.FromI32Unchecked(index) >= U32.FromI32Unchecked(_count))
            {
                keyValuePair = default;
                return false;
            }

            ref var local = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_entries), Isize.FromI32Unchecked(index));
            keyValuePair = new KeyValuePair<TKey, NativePtr<TValue>>(local.Key, NativePtr<TValue>.From(UnsafeHelpers.AsPointer(ref local.Value)));
            return true;
        }

        /// <summary>
        ///     Determines the index of a specific key in this.
        /// </summary>
        /// <param name="key">The key to locate in this.</param>
        /// <returns>The index of <paramref name="key" /> if found; otherwise, -1.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly int IndexOf(TKey key)
        {
            var num = 0U;
            return IndexOf(key, ref num, ref num);
        }

        /// <summary>
        ///     Determines the index of a specific key in this.
        /// </summary>
        /// <param name="key">The key to locate in this.</param>
        /// <param name="outHashCode">Receives the hash code of <paramref name="key" />.</param>
        /// <param name="outCollisionCount">Receives the number of entries probed if the key was not found.</param>
        /// <returns>The zero-based index of <paramref name="key" /> if found; otherwise, -1.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private readonly int IndexOf(TKey key, ref uint outHashCode, ref uint outCollisionCount)
        {
            var num = 0U;
            var entries = _entries;
            var hashCode = U32.FromI32Unchecked(key.GetHashCode());
            var index = GetBucket(hashCode).WrappingSub(1);
            while (U32.FromI32Unchecked(index) < U32.FromI32Unchecked(_entriesLength))
            {
                ref var local = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(index));
                if (local.HashCode != hashCode || !local.Key.Equals(key))
                {
                    index = local.Next;
                    num = num.WrappingAdd(1U);
                    if (num > U32.FromI32Unchecked(_entriesLength))
                        ThrowHelpers.ThrowConcurrentOperationsNotSupportedException();
                }
                else
                {
                    outHashCode = hashCode;
                    return index;
                }
            }

            outCollisionCount = num;
            outHashCode = hashCode;
            return -1;
        }

        /// <summary>
        ///     Inserts a key/value pair into the collection at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index at which the key/value pair should be inserted.</param>
        /// <param name="key">The key to insert.</param>
        /// <param name="value">The value to insert.</param>
        /// <exception cref="ArgumentException">
        ///     Thrown when an element with the same key already exists in this.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is greater than <see cref="Count" />.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when inserting a new element requires growth and the byte count of the bucket
        ///     and entry arrays including any alignment padding exceeds the range of a native unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes in the .NET Standard 2.1 or .NET 5 builds when inserting a new element
        ///     requires growth and the built-in allocator's required byte count including alignment padding
        ///     and allocation metadata exceeds the maximum native-sized unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes in the .NET Standard 2.1 or .NET 5 builds when inserting a new element
        ///     requires growth and the built-in allocator's required allocation size is representable as a native-sized
        ///     unsigned integer but exceeds the maximum native-sized signed integer.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     Thrown on 64-bit processes when inserting a new element requires growth at a capacity of 2,147,483,587 or greater.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when inserting a new element requires growth and native memory allocation fails and the configured abort
        ///     callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when inserting a new element requires growth, <see cref="Capacity" /> is at most 3,599,684, and
        ///     memory allocation fails in the .NET Standard 2.1, .NET 5, or .NET 6 builds.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails while formatting the duplicate key.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Insert(int index, TKey key, TValue value)
        {
            ThrowHelpers.ThrowIfGreaterThan(U32.FromI32Unchecked(index), U32.FromI32Unchecked(_count), ExceptionArgument.index);
            TryInsertThrowOnExisting(index, key, value);
        }

        /// <summary>
        ///     Sets the value at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index of the element to get or set.</param>
        /// <param name="value">The value to store at the specified index.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is greater than or equal to <see cref="Count" />.
        /// </exception>
        /// <remarks>
        ///     Replacing the value at an existing index does not change the order of the
        ///     collection and does not invalidate enumerators; the version counter is not
        ///     incremented, matching <c>OrderedDictionary&lt;TKey, TValue&gt;</c>.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly void SetAt(int index, TValue value)
        {
            ThrowHelpers.ThrowIfGreaterThanOrEqual(U32.FromI32Unchecked(index), U32.FromI32Unchecked(_count), ExceptionArgument.index);
            Unsafe.Add(ref Unsafe.AsRef<Entry>(_entries), Isize.FromI32Unchecked(index)).Value = value;
        }

        /// <summary>
        ///     Sets the key/value pair at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index of the element to get or set.</param>
        /// <param name="key">The key to store at the specified index.</param>
        /// <param name="value">The value to store at the specified index.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is greater than or equal to <see cref="Count" />.
        /// </exception>
        /// <exception cref="ArgumentException">Thrown when <paramref name="key" /> already exists at a different index.</exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails while formatting the duplicate key or item.</exception>
        /// <remarks>
        ///     When <paramref name="key" /> equals the existing key, only the value is replaced;
        ///     the order is preserved, enumerators are not invalidated, and the version counter
        ///     is not incremented, matching <c>OrderedDictionary&lt;TKey, TValue&gt;</c>.
        ///     Replacing the key updates the bucket chain and increments the version counter.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetAt(int index, TKey key, TValue value)
        {
            ThrowHelpers.ThrowIfGreaterThanOrEqual(U32.FromI32Unchecked(index), U32.FromI32Unchecked(_count), ExceptionArgument.index);
            ref var local = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_entries), Isize.FromI32Unchecked(index));
            if (key.Equals(local.Key))
            {
                local.Value = value;
                return;
            }

            var outHashCode = 0U;
            var outCollisionCount = 0U;
            if (IndexOf(key, ref outHashCode, ref outCollisionCount) >= 0)
                ThrowHelpers.ThrowAddingDuplicateWithKeyException(key);

            RemoveEntryFromBucket(index);
            local.HashCode = outHashCode;
            local.Key = key;
            local.Value = value;
            PushEntryIntoBucket(ref local, index);
            _version = _version.WrappingAdd(1);
        }

        /// <summary>
        ///     Ensures that the capacity of this is at least the specified <paramref name="capacity" />.
        ///     If the current capacity of this is less than specified <paramref name="capacity" />,
        ///     the capacity is increased to at least <paramref name="capacity" />.
        /// </summary>
        /// <param name="capacity">The minimum capacity to ensure.</param>
        /// <returns>The new capacity of this.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="capacity" /> is negative.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when increasing the capacity is required and the byte count of the bucket and
        ///     entry arrays including any alignment padding exceeds the range of a native unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes in the .NET Standard 2.1 or .NET 5 builds when increasing the capacity is
        ///     required and the built-in allocator's required byte count including alignment padding and allocation
        ///     metadata exceeds the maximum native-sized unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes in the .NET Standard 2.1 or .NET 5 builds when increasing the capacity is
        ///     required and the built-in allocator's required allocation size is representable as a native-sized
        ///     unsigned integer but exceeds the maximum native-sized signed integer.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when <paramref name="capacity" /> exceeds <see cref="Capacity" /> and native memory allocation
        ///     fails and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when <paramref name="capacity" /> exceeds <see cref="Capacity" />, is at most 7,199,369, and
        ///     memory allocation fails in the .NET Standard 2.1, .NET 5, or .NET 6 builds.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int EnsureCapacity(int capacity)
        {
            if (U32.FromI32Unchecked(capacity) > U32.FromI32Unchecked(_entriesLength))
            {
                ThrowHelpers.ThrowIfNegative(capacity, ExceptionArgument.capacity);
                Resize(HashHelpers.GetPrime(capacity));
                _version = _version.WrappingAdd(1);
            }

            return _entriesLength;
        }

        /// <summary>
        ///     Trims the excess capacity of this based on the current count.
        /// </summary>
        /// <returns>The new capacity of this.</returns>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when <see cref="Count" /> is less than <see cref="Capacity" />, the capacity selected for
        ///     <see cref="Count" /> is less than <see cref="Capacity" />, and native memory allocation fails
        ///     and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when <see cref="Count" /> is less than <see cref="Capacity" />, is at most 7,199,369, and memory
        ///     allocation fails in the .NET Standard 2.1, .NET 5, or .NET 6 builds.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int TrimExcess() => TrimExcess(_count);

        /// <summary>
        ///     Trims the excess capacity of this to the specified number of entries.
        /// </summary>
        /// <param name="capacity">The new capacity.</param>
        /// <returns>
        ///     The new capacity of this. If <paramref name="capacity" /> is less
        ///     than <see cref="Count" />, the current capacity is returned unchanged.
        /// </returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="capacity" /> is negative.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when <paramref name="capacity" /> is at least <see cref="Count" />, less than
        ///     <see cref="Capacity" />, the capacity selected for it is less than <see cref="Capacity" />, and native
        ///     memory allocation fails and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when <paramref name="capacity" /> is at least <see cref="Count" />, less than
        ///     <see cref="Capacity" />, at most 7,199,369, and memory allocation fails in the .NET Standard 2.1, .NET
        ///     5, or .NET 6 builds.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int TrimExcess(int capacity)
        {
            var length = _entriesLength;
            if (U32.FromI32Unchecked(capacity.WrappingSub(_count)) >= U32.FromI32Unchecked(length.WrappingSub(_count)))
            {
                ThrowHelpers.ThrowIfNegative(capacity, ExceptionArgument.capacity);
                return length;
            }

            capacity = HashHelpers.GetPrime(capacity);
            if (capacity >= length)
                return length;

            Resize(capacity);
            return capacity;
        }

        /// <summary>
        ///     Inserts an entry into the hash bucket chain at the head position.
        /// </summary>
        /// <param name="entry">A reference to the entry to insert into its hash bucket chain.</param>
        /// <param name="entryIndex">The zero-based index of the entry in the entries array.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private readonly void PushEntryIntoBucket(ref Entry entry, int entryIndex)
        {
            ref var local = ref GetBucket(entry.HashCode);
            entry.Next = local.WrappingSub(1);
            local = entryIndex.WrappingAdd(1);
        }

        /// <summary>
        ///     Removes an entry from its hash bucket chain.
        /// </summary>
        /// <param name="entryIndex">The zero-based index of the entry to remove from its hash bucket chain.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private readonly void RemoveEntryFromBucket(int entryIndex)
        {
            var entries = _entries;
            var entry = Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(entryIndex));
            ref var local1 = ref GetBucket(entry.HashCode);
            if (local1 == entryIndex.WrappingAdd(1))
            {
                local1 = entry.Next.WrappingAdd(1);
            }
            else
            {
                var index = local1.WrappingSub(1);
                var num = 0;
                while (true)
                {
                    while (true)
                    {
                        ref var local2 = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(index));
                        if (local2.Next == entryIndex)
                        {
                            local2.Next = entry.Next;
                            return;
                        }

                        index = local2.Next;

                        if ((num = num.WrappingAdd(1)) > _entriesLength)
                            break;
                    }

                    ThrowHelpers.ThrowConcurrentOperationsNotSupportedException();
                }
            }
        }

        /// <summary>
        ///     Updates the bucket chain pointers when an entry's index shifts by a specified amount.
        /// </summary>
        /// <param name="entryIndex">The zero-based index of the entry whose bucket chain pointers are updated.</param>
        /// <param name="shiftAmount">
        ///     The number of positions by which the entry index shifts,
        ///     which is added to the bucket value that points at the entry.
        /// </param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private readonly void UpdateBucketIndex(int entryIndex, int shiftAmount)
        {
            var entries = _entries;
            ref var local1 = ref GetBucket(Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(entryIndex)).HashCode);
            if (local1 == entryIndex.WrappingAdd(1))
            {
                local1 = local1.WrappingAdd(shiftAmount);
            }
            else
            {
                var index = local1.WrappingSub(1);
                var num = 0;
                while (true)
                {
                    while (true)
                    {
                        ref var local2 = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(index));
                        if (local2.Next == entryIndex)
                        {
                            local2.Next = local2.Next.WrappingAdd(shiftAmount);
                            return;
                        }

                        index = local2.Next;

                        if ((num = num.WrappingAdd(1)) > _entriesLength)
                            break;
                    }

                    ThrowHelpers.ThrowConcurrentOperationsNotSupportedException();
                }
            }
        }

        /// <summary>
        ///     Performs initialization of the object.
        /// </summary>
        /// <param name="capacity">The minimum capacity to ensure.</param>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when the byte count of the bucket and entry arrays including any alignment
        ///     padding exceeds the range of a native unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes in the .NET Standard 2.1 or .NET 5 builds when the built-in allocator's
        ///     required byte count including alignment padding and allocation metadata exceeds the maximum native-sized
        ///     unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes in the .NET Standard 2.1 or .NET 5 builds when the built-in allocator's
        ///     required allocation size is representable as a native-sized unsigned integer but exceeds the maximum
        ///     native-sized signed integer.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when <paramref name="capacity" /> is between zero and 7,199,369, inclusive, and memory allocation
        ///     fails in the .NET Standard 2.1, .NET 5, or .NET 6 builds.
        /// </exception>
        private void Initialize(int capacity)
        {
            var size = HashHelpers.GetPrime(capacity);
            var alignment = MathHelpers.Max(UnsafeUtilities.AlignOf<int>(), UnsafeUtilities.AlignOf<Entry>());
            var bucketsByteCount = UnsafeUtilities.AlignUp(Usize.FromI32Unchecked(size) * Usize.FromI32Unchecked(Unsafe.SizeOf<int>()), alignment);
            _buckets = (int*)NativeMemoryAllocator.AlignedAllocZeroed(bucketsByteCount + Usize.FromI32Unchecked(size) * Usize.FromI32Unchecked(Unsafe.SizeOf<Entry>()), alignment);
            _entries = UnsafeHelpers.AddByteOffset<Entry>(_buckets, Isize.FromUsizeUnchecked(bucketsByteCount));
            _bucketsLength = size;
            _entriesLength = size;
            _fastModImpl = HashHelpers.FastModImpl.Create(U32.FromI32Unchecked(size));
        }

        /// <summary>
        ///     Resizes this to the specified new capacity.
        /// </summary>
        /// <param name="newSize">The new size of the buckets and entries arrays.</param>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when the byte count of the bucket and entry arrays including any alignment
        ///     padding exceeds the range of a native unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes in the .NET Standard 2.1 or .NET 5 builds when the built-in allocator's
        ///     required byte count including alignment padding and allocation metadata exceeds the maximum native-sized
        ///     unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes in the .NET Standard 2.1 or .NET 5 builds when the built-in allocator's
        ///     required allocation size is representable as a native-sized unsigned integer but exceeds the maximum
        ///     native-sized signed integer.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        private void Resize(int newSize)
        {
            var oldBuckets = _buckets;
            var alignment = MathHelpers.Max(UnsafeUtilities.AlignOf<int>(), UnsafeUtilities.AlignOf<Entry>());
            var bucketsByteCount = UnsafeUtilities.AlignUp(Usize.FromI32Unchecked(newSize) * Usize.FromI32Unchecked(Unsafe.SizeOf<int>()), alignment);
            var buckets = (int*)NativeMemoryAllocator.AlignedAllocZeroed(bucketsByteCount + Usize.FromI32Unchecked(newSize) * Usize.FromI32Unchecked(Unsafe.SizeOf<Entry>()), alignment);
            var entries = UnsafeHelpers.AddByteOffset<Entry>(buckets, Isize.FromUsizeUnchecked(bucketsByteCount));
            var count = _count;
            UnsafeUtilities.Copy(ref Unsafe.AsRef<byte>(entries), ref Unsafe.AsRef<byte>(_entries), Usize.FromI32Unchecked(count).WrappingMul(Usize.FromI32Unchecked(Unsafe.SizeOf<Entry>())));
            _buckets = buckets;
            _bucketsLength = newSize;
            _fastModImpl = HashHelpers.FastModImpl.Create(U32.FromI32Unchecked(newSize));
            for (var entryIndex = 0; entryIndex < count; entryIndex = entryIndex.WrappingAdd(1))
                PushEntryIntoBucket(ref Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(entryIndex)), entryIndex);

            NativeMemoryAllocator.AlignedFree(oldBuckets);
            _entries = entries;
            _entriesLength = newSize;
        }

        /// <summary>
        ///     Attempts to insert the specified key/value pair without overwriting an existing entry.
        /// </summary>
        /// <param name="key">The key to insert.</param>
        /// <param name="value">The value to insert.</param>
        /// <returns>
        ///     <see langword="true" /> if the key/value pair was inserted at the
        ///     end; otherwise, <see langword="false" /> if the key already exists.
        /// </returns>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when inserting a new element requires growth and the byte count of the bucket
        ///     and entry arrays including any alignment padding exceeds the range of a native unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes in the .NET Standard 2.1 or .NET 5 builds when inserting a new element
        ///     requires growth and the built-in allocator's required byte count including alignment padding
        ///     and allocation metadata exceeds the maximum native-sized unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes in the .NET Standard 2.1 or .NET 5 builds when inserting a new element
        ///     requires growth and the built-in allocator's required allocation size is representable as a native-sized
        ///     unsigned integer but exceeds the maximum native-sized signed integer.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     Thrown on 64-bit processes when inserting a new element requires growth at a capacity of 2,147,483,587 or greater.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when inserting a new element requires growth and native memory allocation fails and the configured abort
        ///     callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when inserting a new element requires growth, <see cref="Capacity" /> is at most 3,599,684, and
        ///     memory allocation fails in the .NET Standard 2.1, .NET 5, or .NET 6 builds.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool TryInsertIgnoreInsertion(TKey key, TValue value)
        {
            var outHashCode = 0U;
            var outCollisionCount = 0U;
            var index1 = IndexOf(key, ref outHashCode, ref outCollisionCount);
            if (index1 >= 0)
                return false;

            var index = _count;
            var entries = _entries;
            if (_entriesLength == _count)
            {
                Resize(HashHelpers.ExpandPrime(_entriesLength));
                entries = _entries;
            }

            for (var entryIndex = _count.WrappingSub(1); entryIndex >= index; entryIndex = entryIndex.WrappingSub(1))
            {
                Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(entryIndex.WrappingAdd(1))) = Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(entryIndex));
                UpdateBucketIndex(entryIndex, 1);
            }

            ref var local = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(index));
            local.HashCode = outHashCode;
            local.Key = key;
            local.Value = value;
            PushEntryIntoBucket(ref local, index);
            _count = _count.WrappingAdd(1);
            _version = _version.WrappingAdd(1);
            return true;
        }

        /// <summary>
        ///     Inserts the specified key/value pair at the specified index or overwrites the existing entry.
        /// </summary>
        /// <param name="index">
        ///     The zero-based index at which to insert a new entry, or a negative value to append it to the end.
        /// </param>
        /// <param name="key">The key to insert.</param>
        /// <param name="value">The value to insert.</param>
        /// <returns>
        ///     Always <see langword="true" />, after either overwriting the existing entry or inserting a new entry.
        /// </returns>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when inserting a new element requires growth and the byte count of the bucket
        ///     and entry arrays including any alignment padding exceeds the range of a native unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes in the .NET Standard 2.1 or .NET 5 builds when inserting a new element
        ///     requires growth and the built-in allocator's required byte count including alignment padding
        ///     and allocation metadata exceeds the maximum native-sized unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes in the .NET Standard 2.1 or .NET 5 builds when inserting a new element
        ///     requires growth and the built-in allocator's required allocation size is representable as a native-sized
        ///     unsigned integer but exceeds the maximum native-sized signed integer.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     Thrown on 64-bit processes when inserting a new element requires growth at a capacity of 2,147,483,587 or greater.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when inserting a new element requires growth and native memory allocation fails and the configured abort
        ///     callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when inserting a new element requires growth, <see cref="Capacity" /> is at most 3,599,684, and
        ///     memory allocation fails in the .NET Standard 2.1, .NET 5, or .NET 6 builds.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool TryInsertOverwriteExisting(int index, TKey key, TValue value)
        {
            var outHashCode = 0U;
            var outCollisionCount = 0U;
            var index1 = IndexOf(key, ref outHashCode, ref outCollisionCount);
            if (index1 >= 0)
            {
                Unsafe.Add(ref Unsafe.AsRef<Entry>(_entries), Isize.FromI32Unchecked(index1)).Value = value;
                return true;
            }

            if (index < 0)
                index = _count;

            var entries = _entries;
            if (_entriesLength == _count)
            {
                Resize(HashHelpers.ExpandPrime(_entriesLength));
                entries = _entries;
            }

            for (var entryIndex = _count.WrappingSub(1); entryIndex >= index; entryIndex = entryIndex.WrappingSub(1))
            {
                Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(entryIndex.WrappingAdd(1))) = Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(entryIndex));
                UpdateBucketIndex(entryIndex, 1);
            }

            ref var local = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(index));
            local.HashCode = outHashCode;
            local.Key = key;
            local.Value = value;
            PushEntryIntoBucket(ref local, index);
            _count = _count.WrappingAdd(1);
            _version = _version.WrappingAdd(1);
            return true;
        }

        /// <summary>
        ///     Inserts an item into the collection at the specified index.
        /// </summary>
        /// <param name="index">
        ///     The zero-based index at which to insert a new entry, or a negative value to append it to the end.
        /// </param>
        /// <param name="key">The key to insert.</param>
        /// <param name="value">The value to insert.</param>
        /// <exception cref="ArgumentException">
        ///     Thrown when an element with the same key already exists in this.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when inserting a new element requires growth and the byte count of the bucket
        ///     and entry arrays including any alignment padding exceeds the range of a native unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes in the .NET Standard 2.1 or .NET 5 builds when inserting a new element
        ///     requires growth and the built-in allocator's required byte count including alignment padding
        ///     and allocation metadata exceeds the maximum native-sized unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes in the .NET Standard 2.1 or .NET 5 builds when inserting a new element
        ///     requires growth and the built-in allocator's required allocation size is representable as a native-sized
        ///     unsigned integer but exceeds the maximum native-sized signed integer.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     Thrown on 64-bit processes when inserting a new element requires growth at a capacity of 2,147,483,587 or greater.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when inserting a new element requires growth and native memory allocation fails and the configured abort
        ///     callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when inserting a new element requires growth, <see cref="Capacity" /> is at most 3,599,684, and
        ///     memory allocation fails in the .NET Standard 2.1, .NET 5, or .NET 6 builds.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails while formatting the duplicate key.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void TryInsertThrowOnExisting(int index, TKey key, TValue value)
        {
            var outHashCode = 0U;
            var outCollisionCount = 0U;
            var index1 = IndexOf(key, ref outHashCode, ref outCollisionCount);
            if (index1 >= 0)
                ThrowHelpers.ThrowAddingDuplicateWithKeyException(key);

            if (index < 0)
                index = _count;

            var entries = _entries;
            if (_entriesLength == _count)
            {
                Resize(HashHelpers.ExpandPrime(_entriesLength));
                entries = _entries;
            }

            for (var entryIndex = _count.WrappingSub(1); entryIndex >= index; entryIndex = entryIndex.WrappingSub(1))
            {
                Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(entryIndex.WrappingAdd(1))) = Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(entryIndex));
                UpdateBucketIndex(entryIndex, 1);
            }

            ref var local = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(index));
            local.HashCode = outHashCode;
            local.Key = key;
            local.Value = value;
            PushEntryIntoBucket(ref local, index);
            _count = _count.WrappingAdd(1);
            _version = _version.WrappingAdd(1);
        }

        /// <summary>
        ///     Returns a reference to the bucket corresponding to the specified hash code.
        /// </summary>
        /// <param name="hashCode">The hash code of the key.</param>
        /// <returns>A reference to the bucket for the given hash code.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private readonly ref int GetBucket(uint hashCode) => ref Unsafe.Add(ref Unsafe.AsRef<int>(_buckets), Isize.FromU32Unchecked(_fastModImpl.GetRemainder(hashCode, U32.FromI32Unchecked(_bucketsLength))));

        /// <summary>
        ///     Represents an entry.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct Entry
        {
            /// <summary>
            ///     The index of the next entry.
            /// </summary>
            public int Next;

            /// <summary>
            ///     The hash code of the key.
            /// </summary>
            public uint HashCode;

            /// <summary>
            ///     Gets the key of the entry.
            /// </summary>
            public TKey Key;

            /// <summary>
            ///     Gets the value of the entry.
            /// </summary>
            public TValue Value;
        }

        /// <summary>
        ///     Copies up to the specified number of elements from this. The actual number of copied elements is
        ///     limited by the span's length, the specified count, and the current number of elements in this.
        /// </summary>
        /// <param name="buffer">The destination span to which elements are copied.</param>
        /// <param name="count">The maximum number of elements to copy. Must be non-negative.</param>
        /// <returns>The actual number of elements copied from this.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="count" /> is negative.</exception>
        public readonly int CopyTo([MustNotSelfAlias] Span<KeyValuePair<TKey, TValue>> buffer, int count)
        {
            ThrowHelpers.ThrowIfNegative(count, ExceptionArgument.count);
            ref var reference = ref MemoryMarshal.GetReference(buffer);
            count = Math.Min(buffer.Length, Math.Min(count, _count));
            var entries = _entries;
            for (var index = 0; index < count; index = index.WrappingAdd(1))
                UnsafeHelpers.WriteUnaligned(ref Unsafe.Add(ref reference, Isize.FromI32Unchecked(index)), new KeyValuePair<TKey, TValue>(Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(index)).Key, Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(index)).Value));

            return count;
        }

        /// <summary>
        ///     Copies up to the specified number of elements from this. The actual number of copied elements is
        ///     limited by the number of whole elements that fit in the byte span, the specified count, and the number of available
        ///     elements.
        /// </summary>
        /// <param name="buffer">The destination span to which elements are copied.</param>
        /// <param name="count">The maximum number of elements to copy. Must be non-negative.</param>
        /// <returns>The actual number of elements copied from this.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="count" /> is negative.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly int CopyTo([MustNotSelfAlias] Span<byte> buffer, int count) => CopyTo(MemoryMarshal.Cast<byte, KeyValuePair<TKey, TValue>>(buffer), count);

        /// <summary>
        ///     Copies all elements from this into a destination span. The span must
        ///     have a length at least equal to the current number of elements in this.
        /// </summary>
        /// <param name="buffer">The destination span to which all elements are copied.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="buffer" /> has insufficient length to hold all the elements of this.
        /// </exception>
        public readonly void CopyTo([MustNotSelfAlias] Span<KeyValuePair<TKey, TValue>> buffer)
        {
            ThrowHelpers.ThrowIfLessThan(buffer.Length, Count, ExceptionArgument.buffer);
            ref var reference = ref MemoryMarshal.GetReference(buffer);
            var entries = _entries;
            for (var index = 0; index < _count; index = index.WrappingAdd(1))
                UnsafeHelpers.WriteUnaligned(ref Unsafe.Add(ref reference, Isize.FromI32Unchecked(index)), new KeyValuePair<TKey, TValue>(Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(index)).Key, Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(index)).Value));
        }

        /// <summary>
        ///     Copies all elements from this into a destination span. The byte span must
        ///     have enough space for all elements in their entirety.
        /// </summary>
        /// <param name="buffer">The destination span to which all elements are copied.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="buffer" /> has insufficient length to hold all the elements of this.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly void CopyTo([MustNotSelfAlias] Span<byte> buffer) => CopyTo(MemoryMarshal.Cast<byte, KeyValuePair<TKey, TValue>>(buffer));

        /// <summary>
        ///     Returns an enumerator that iterates through the collection.
        /// </summary>
        /// <returns>An enumerator that iterates through the collection.</returns>
        [MustBePinned(SR.parameter_this)]
        public Enumerator GetEnumerator() => Enumerator.From(UnsafeHelpers.AsPointer(ref this));

        /// <summary>
        ///     Supports a simple iteration over a generic collection.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct Enumerator : IIterator<KeyValuePair<TKey, TValue>>
        {
            /// <summary>
            ///     Gets the handle to the underlying object.
            /// </summary>
            private readonly UnsafeOrderedDictionary<TKey, TValue>* _handle;

            /// <summary>
            ///     Used to keep the enumerator synchronized with the collection.
            /// </summary>
            private readonly int _version;

            /// <summary>
            ///     The current index.
            /// </summary>
            private int _index;

            /// <summary>
            ///     The element in the collection at the current position of the enumerator.
            /// </summary>
            private KeyValuePair<TKey, TValue> _current;

            /// <summary>
            ///     Initializes a new instance of this class.
            /// </summary>
            /// <param name="handle">The handle to the underlying object.</param>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private Enumerator(UnsafeOrderedDictionary<TKey, TValue>* handle)
            {
                _handle = handle;
                _version = handle->_version;
                _index = 0;
                _current = default;
            }

            /// <summary>
            ///     Creates a new instance of this class.
            /// </summary>
            /// <param name="handle">The handle to the underlying object.</param>
            /// <returns>A new instance of this class.</returns>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal static Enumerator From(UnsafeOrderedDictionary<TKey, TValue>* handle) => new(handle);

            /// <summary>
            ///     Advances the enumerator to the next element of the collection.
            /// </summary>
            /// <returns>
            ///     <see langword="true" /> if the enumerator was successfully advanced to the next element;
            ///     <see langword="false" /> if the enumerator has passed the end of the collection.
            /// </returns>
            /// <exception cref="InvalidOperationException">
            ///     Thrown when the collection version has changed. Replacing only a value does not change the version.
            /// </exception>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool MoveNext()
            {
                var handle = _handle;
                ThrowHelpers.ThrowIfEnumFailedVersion(_version, handle->_version);
                if (_index < handle->_count)
                {
                    ref var local = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(handle->_entries), Isize.FromI32Unchecked(_index));
                    _current = new KeyValuePair<TKey, TValue>(local.Key, local.Value);
                    _index = _index.WrappingAdd(1);
                    return true;
                }

                _current = default;
                return false;
            }

            /// <summary>
            ///     Sets the enumerator to its initial position, which is before the first element in the collection.
            /// </summary>
            public void Reset()
            {
                _index = 0;
                _current = default;
            }

            /// <summary>
            ///     Gets the element in the collection at the current position of the enumerator.
            /// </summary>
            /// <value>The element in the collection at the current position of the enumerator.</value>
            public readonly KeyValuePair<TKey, TValue> Current
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                get => _current;
            }
        }

        /// <summary>
        ///     Represents the collection of keys.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public readonly struct KeyCollection : IIsCreated, ICountableIterable<TKey>
        {
            /// <summary>
            ///     Gets the handle to the underlying object.
            /// </summary>
            private readonly UnsafeOrderedDictionary<TKey, TValue>* _handle;

            /// <summary>
            ///     Gets a value that indicates whether this has been allocated or initialized.
            /// </summary>
            public bool IsCreated => _handle != null;

            /// <summary>
            ///     Gets the number of elements contained in this.
            /// </summary>
            public int Count => _handle->Count;

            /// <summary>
            ///     Initializes a new instance of this class.
            /// </summary>
            /// <param name="handle">The handle to the underlying object.</param>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private KeyCollection(UnsafeOrderedDictionary<TKey, TValue>* handle) => _handle = handle;

            /// <summary>
            ///     Creates a new instance of this class.
            /// </summary>
            /// <param name="handle">The handle to the underlying object.</param>
            /// <returns>A new instance of this class.</returns>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal static KeyCollection From(UnsafeOrderedDictionary<TKey, TValue>* handle) => new(handle);

            /// <summary>
            ///     Copies up to the specified number of elements from this. The actual number of copied elements is
            ///     limited by the span's length, the specified count, and the current number of elements in this.
            /// </summary>
            /// <param name="buffer">The destination span to which elements are copied.</param>
            /// <param name="count">The maximum number of elements to copy. Must be non-negative.</param>
            /// <returns>The actual number of elements copied from this.</returns>
            /// <exception cref="ArgumentOutOfRangeException">
            ///     Thrown when <paramref name="count" /> is negative.
            /// </exception>
            public int CopyTo([MustNotSelfAlias] Span<TKey> buffer, int count)
            {
                ThrowHelpers.ThrowIfNegative(count, ExceptionArgument.count);
                ref var reference = ref MemoryMarshal.GetReference(buffer);
                count = Math.Min(buffer.Length, Math.Min(count, _handle->_count));
                var entries = _handle->_entries;
                for (var index = 0; index < count; index = index.WrappingAdd(1))
                    UnsafeHelpers.WriteUnaligned(ref Unsafe.Add(ref reference, Isize.FromI32Unchecked(index)), Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(index)).Key);

                return count;
            }

            /// <summary>
            ///     Copies up to the specified number of elements from this. The actual number of copied elements is
            ///     limited by the number of whole elements that fit in the byte span, the specified count, and the number of available
            ///     elements.
            /// </summary>
            /// <param name="buffer">The destination span to which elements are copied.</param>
            /// <param name="count">The maximum number of elements to copy. Must be non-negative.</param>
            /// <returns>The actual number of elements copied from this.</returns>
            /// <exception cref="ArgumentOutOfRangeException">
            ///     Thrown when <paramref name="count" /> is negative.
            /// </exception>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public int CopyTo([MustNotSelfAlias] Span<byte> buffer, int count) => CopyTo(MemoryMarshal.Cast<byte, TKey>(buffer), count);

            /// <summary>
            ///     Copies all elements from this into a destination span. The span must
            ///     have a length at least equal to the current number of elements in this.
            /// </summary>
            /// <param name="buffer">The destination span to which all elements are copied.</param>
            /// <exception cref="ArgumentOutOfRangeException">
            ///     Thrown when <paramref name="buffer" /> has insufficient length to hold all the elements of this.
            /// </exception>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void CopyTo([MustNotSelfAlias] Span<TKey> buffer)
            {
                ThrowHelpers.ThrowIfLessThan(buffer.Length, Count, ExceptionArgument.buffer);
                ref var reference = ref MemoryMarshal.GetReference(buffer);
                var entries = _handle->_entries;
                for (var index = 0; index < _handle->_count; index = index.WrappingAdd(1))
                    UnsafeHelpers.WriteUnaligned(ref Unsafe.Add(ref reference, Isize.FromI32Unchecked(index)), Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(index)).Key);
            }

            /// <summary>
            ///     Copies all elements from this into a destination span. The byte span must
            ///     have enough space for all elements in their entirety.
            /// </summary>
            /// <param name="buffer">The destination span to which all elements are copied.</param>
            /// <exception cref="ArgumentOutOfRangeException">
            ///     Thrown when <paramref name="buffer" /> has insufficient length to hold all the elements of this.
            /// </exception>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void CopyTo([MustNotSelfAlias] Span<byte> buffer) => CopyTo(MemoryMarshal.Cast<byte, TKey>(buffer));

            /// <summary>
            ///     Returns an enumerator that iterates through the collection.
            /// </summary>
            /// <returns>An enumerator that iterates through the collection.</returns>
            public Enumerator GetEnumerator() => Enumerator.From(_handle);

            /// <summary>
            ///     Supports a simple iteration over a generic collection.
            /// </summary>
            [StructLayout(LayoutKind.Sequential)]
            public struct Enumerator : IIterator<TKey>
            {
                /// <summary>
                ///     Gets the handle to the underlying object.
                /// </summary>
                private readonly UnsafeOrderedDictionary<TKey, TValue>* _handle;

                /// <summary>
                ///     The current index.
                /// </summary>
                private int _index;

                /// <summary>
                ///     Used to keep the enumerator synchronized with the collection.
                /// </summary>
                private readonly int _version;

                /// <summary>
                ///     The element in the collection at the current position of the enumerator.
                /// </summary>
                private TKey _currentKey;

                /// <summary>
                ///     Initializes a new instance of this class.
                /// </summary>
                /// <param name="handle">The handle to the underlying object.</param>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private Enumerator(UnsafeOrderedDictionary<TKey, TValue>* handle)
                {
                    _handle = handle;
                    _version = handle->_version;
                    _index = 0;
                    _currentKey = default;
                }

                /// <summary>
                ///     Creates a new instance of this class.
                /// </summary>
                /// <param name="handle">The handle to the underlying object.</param>
                /// <returns>A new instance of this class.</returns>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                internal static Enumerator From(UnsafeOrderedDictionary<TKey, TValue>* handle) => new(handle);

                /// <summary>
                ///     Advances the enumerator to the next element of the collection.
                /// </summary>
                /// <returns>
                ///     <see langword="true" /> if the enumerator was successfully advanced to the next element;
                ///     <see langword="false" /> if the enumerator has passed the end of the collection.
                /// </returns>
                /// <exception cref="InvalidOperationException">
                ///     Thrown when the collection version has changed. Replacing only a value does not change the version.
                /// </exception>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                public bool MoveNext()
                {
                    var handle = _handle;
                    ThrowHelpers.ThrowIfEnumFailedVersion(_version, handle->_version);
                    if (_index < handle->_count)
                    {
                        ref var local = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(handle->_entries), Isize.FromI32Unchecked(_index));
                        _currentKey = local.Key;
                        _index = _index.WrappingAdd(1);
                        return true;
                    }

                    _currentKey = default;
                    return false;
                }

                /// <summary>
                ///     Sets the enumerator to its initial position, which
                ///     is before the first element in the collection.
                /// </summary>
                public void Reset()
                {
                    _index = 0;
                    _currentKey = default;
                }

                /// <summary>
                ///     Gets the element in the collection at the current position of the enumerator.
                /// </summary>
                /// <value>The element in the collection at the current position of the enumerator.</value>
                public readonly TKey Current
                {
                    [MethodImpl(MethodImplOptions.AggressiveInlining)]
                    get => _currentKey;
                }
            }
        }

        /// <summary>
        ///     Represents the collection of values.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public readonly struct ValueCollection : IIsCreated, ICountableIterable<TValue>
        {
            /// <summary>
            ///     Gets the handle to the underlying object.
            /// </summary>
            private readonly UnsafeOrderedDictionary<TKey, TValue>* _handle;

            /// <summary>
            ///     Gets a value that indicates whether this has been allocated or initialized.
            /// </summary>
            public bool IsCreated => _handle != null;

            /// <summary>
            ///     Gets the number of elements contained in this.
            /// </summary>
            public int Count => _handle->Count;

            /// <summary>
            ///     Initializes a new instance of this class.
            /// </summary>
            /// <param name="handle">The handle to the underlying object.</param>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private ValueCollection(UnsafeOrderedDictionary<TKey, TValue>* handle) => _handle = handle;

            /// <summary>
            ///     Creates a new instance of this class.
            /// </summary>
            /// <param name="handle">The handle to the underlying object.</param>
            /// <returns>A new instance of this class.</returns>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal static ValueCollection From(UnsafeOrderedDictionary<TKey, TValue>* handle) => new(handle);

            /// <summary>
            ///     Copies up to the specified number of elements from this. The actual number of copied elements is
            ///     limited by the span's length, the specified count, and the current number of elements in this.
            /// </summary>
            /// <param name="buffer">The destination span to which elements are copied.</param>
            /// <param name="count">The maximum number of elements to copy. Must be non-negative.</param>
            /// <returns>The actual number of elements copied from this.</returns>
            /// <exception cref="ArgumentOutOfRangeException">
            ///     Thrown when <paramref name="count" /> is negative.
            /// </exception>
            public int CopyTo([MustNotSelfAlias] Span<TValue> buffer, int count)
            {
                ThrowHelpers.ThrowIfNegative(count, ExceptionArgument.count);
                ref var reference = ref MemoryMarshal.GetReference(buffer);
                count = Math.Min(buffer.Length, Math.Min(count, _handle->_count));
                var entries = _handle->_entries;
                for (var index = 0; index < count; index = index.WrappingAdd(1))
                    UnsafeHelpers.WriteUnaligned(ref Unsafe.Add(ref reference, Isize.FromI32Unchecked(index)), Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(index)).Value);

                return count;
            }

            /// <summary>
            ///     Copies up to the specified number of elements from this. The actual number of copied elements is
            ///     limited by the number of whole elements that fit in the byte span, the specified count, and the number of available
            ///     elements.
            /// </summary>
            /// <param name="buffer">The destination span to which elements are copied.</param>
            /// <param name="count">The maximum number of elements to copy. Must be non-negative.</param>
            /// <returns>The actual number of elements copied from this.</returns>
            /// <exception cref="ArgumentOutOfRangeException">
            ///     Thrown when <paramref name="count" /> is negative.
            /// </exception>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public int CopyTo([MustNotSelfAlias] Span<byte> buffer, int count) => CopyTo(MemoryMarshal.Cast<byte, TValue>(buffer), count);

            /// <summary>
            ///     Copies all elements from this into a destination span. The span must
            ///     have a length at least equal to the current number of elements in this.
            /// </summary>
            /// <param name="buffer">The destination span to which all elements are copied.</param>
            /// <exception cref="ArgumentOutOfRangeException">
            ///     Thrown when <paramref name="buffer" /> has insufficient length to hold all the elements of this.
            /// </exception>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void CopyTo([MustNotSelfAlias] Span<TValue> buffer)
            {
                ThrowHelpers.ThrowIfLessThan(buffer.Length, Count, ExceptionArgument.buffer);
                ref var reference = ref MemoryMarshal.GetReference(buffer);
                var entries = _handle->_entries;
                for (var index = 0; index < _handle->_count; index = index.WrappingAdd(1))
                    UnsafeHelpers.WriteUnaligned(ref Unsafe.Add(ref reference, Isize.FromI32Unchecked(index)), Unsafe.Add(ref Unsafe.AsRef<Entry>(entries), Isize.FromI32Unchecked(index)).Value);
            }

            /// <summary>
            ///     Copies all elements from this into a destination span. The byte span must
            ///     have enough space for all elements in their entirety.
            /// </summary>
            /// <param name="buffer">The destination span to which all elements are copied.</param>
            /// <exception cref="ArgumentOutOfRangeException">
            ///     Thrown when <paramref name="buffer" /> has insufficient length to hold all the elements of this.
            /// </exception>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void CopyTo([MustNotSelfAlias] Span<byte> buffer) => CopyTo(MemoryMarshal.Cast<byte, TValue>(buffer));

            /// <summary>
            ///     Returns an enumerator that iterates through the collection.
            /// </summary>
            /// <returns>An enumerator that iterates through the collection.</returns>
            public Enumerator GetEnumerator() => Enumerator.From(_handle);

            /// <summary>
            ///     Supports a simple iteration over a generic collection.
            /// </summary>
            [StructLayout(LayoutKind.Sequential)]
            public struct Enumerator : IIterator<TValue>
            {
                /// <summary>
                ///     Gets the handle to the underlying object.
                /// </summary>
                private readonly UnsafeOrderedDictionary<TKey, TValue>* _handle;

                /// <summary>
                ///     The current index.
                /// </summary>
                private int _index;

                /// <summary>
                ///     Used to keep the enumerator synchronized with the collection.
                /// </summary>
                private readonly int _version;

                /// <summary>
                ///     The element in the collection at the current position of the enumerator.
                /// </summary>
                private TValue _currentValue;

                /// <summary>
                ///     Initializes a new instance of this class.
                /// </summary>
                /// <param name="handle">The handle to the underlying object.</param>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private Enumerator(UnsafeOrderedDictionary<TKey, TValue>* handle)
                {
                    _handle = handle;
                    _version = handle->_version;
                    _index = 0;
                    _currentValue = default;
                }

                /// <summary>
                ///     Creates a new instance of this class.
                /// </summary>
                /// <param name="handle">The handle to the underlying object.</param>
                /// <returns>A new instance of this class.</returns>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                internal static Enumerator From(UnsafeOrderedDictionary<TKey, TValue>* handle) => new(handle);

                /// <summary>
                ///     Advances the enumerator to the next element of the collection.
                /// </summary>
                /// <returns>
                ///     <see langword="true" /> if the enumerator was successfully advanced to the next element;
                ///     <see langword="false" /> if the enumerator has passed the end of the collection.
                /// </returns>
                /// <exception cref="InvalidOperationException">
                ///     Thrown when the collection version has changed. Replacing only a value does not change the version.
                /// </exception>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                public bool MoveNext()
                {
                    var handle = _handle;
                    ThrowHelpers.ThrowIfEnumFailedVersion(_version, handle->_version);
                    if (_index < handle->_count)
                    {
                        ref var local = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(handle->_entries), Isize.FromI32Unchecked(_index));
                        _currentValue = local.Value;
                        _index = _index.WrappingAdd(1);
                        return true;
                    }

                    _currentValue = default;
                    return false;
                }

                /// <summary>
                ///     Sets the enumerator to its initial position, which
                ///     is before the first element in the collection.
                /// </summary>
                public void Reset()
                {
                    _index = 0;
                    _currentValue = default;
                }

                /// <summary>
                ///     Gets the element in the collection at the current position of the enumerator.
                /// </summary>
                /// <value>The element in the collection at the current position of the enumerator.</value>
                public readonly TValue Current
                {
                    [MethodImpl(MethodImplOptions.AggressiveInlining)]
                    get => _currentValue;
                }
            }
        }
    }
}