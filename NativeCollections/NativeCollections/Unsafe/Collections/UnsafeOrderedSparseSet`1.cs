using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Represents a sparse set mapping integer keys to values that are
    ///     accessible by the key, with O(1) insertion, removal, and lookup.
    ///     The <see cref="OrderedKeys" />, <see cref="OrderedValues" /> and
    ///     <see cref="OrderedKeyValuePairs" /> collections enumerate elements in insertion order,
    ///     whereas <see cref="Keys" /> and <see cref="Values" /> follow the internal dense array order.
    /// </summary>
    /// <typeparam name="TValue">The type of values stored in the set.</typeparam>
    [StructLayout(LayoutKind.Sequential)]
    [UnsafeCollection(FromType.None)]
    public unsafe struct UnsafeOrderedSparseSet<TValue> : IIsCreated, IDisposable, IEquatable<UnsafeOrderedSparseSet<TValue>>, ICountableIterable<KeyValuePair<int, TValue>> where TValue : unmanaged
    {
        /// <summary>
        ///     The dense array of entries (key-value pairs).
        /// </summary>
        private Entry* _dense;

        /// <summary>
        ///     The sparse array mapping keys to candidate dense indices.
        /// </summary>
        private int* _sparse;

        /// <summary>
        ///     Gets the total number of elements the internal data structure can hold.
        /// </summary>
        private int _capacity;

        /// <summary>
        ///     The index of the head.
        /// </summary>
        private int _head;

        /// <summary>
        ///     The index of the tail.
        /// </summary>
        private int _tail;

        /// <summary>
        ///     Gets the number of elements.
        /// </summary>
        private int _count;

        /// <summary>
        ///     Used to keep the enumerator synchronized with the collection.
        /// </summary>
        private int _version;

        /// <summary>
        ///     Gets a collection containing the keys in the sparse set.
        /// </summary>
        [MustBePinned(SR.parameter_this)]
        public KeyCollection Keys => KeyCollection.From(UnsafeHelpers.AsPointer(ref this));

        /// <summary>
        ///     Gets a collection containing the values in the sparse set.
        /// </summary>
        [MustBePinned(SR.parameter_this)]
        public ValueCollection Values => ValueCollection.From(UnsafeHelpers.AsPointer(ref this));

        /// <summary>
        ///     Gets a collection containing the key/value pairs in the sparse set, in insertion order.
        /// </summary>
        [MustBePinned(SR.parameter_this)]
        public OrderedKeyValuePairCollection OrderedKeyValuePairs => OrderedKeyValuePairCollection.From(UnsafeHelpers.AsPointer(ref this));

        /// <summary>
        ///     Gets a collection containing the keys in the sparse set, in insertion order.
        /// </summary>
        [MustBePinned(SR.parameter_this)]
        public OrderedKeyCollection OrderedKeys => OrderedKeyCollection.From(UnsafeHelpers.AsPointer(ref this));

        /// <summary>
        ///     Gets a collection containing the values in the sparse set, in insertion order.
        /// </summary>
        [MustBePinned(SR.parameter_this)]
        public OrderedValueCollection OrderedValues => OrderedValueCollection.From(UnsafeHelpers.AsPointer(ref this));

        /// <summary>
        ///     Gets or sets the value associated with the specified key.
        /// </summary>
        /// <param name="key">The key of the value to get or set.</param>
        /// <value>
        ///     The value associated with the specified key. If the specified key is not found, a get operation throws
        ///     a <see cref="KeyNotFoundException" />, and a set operation creates a new element with the specified key.
        ///     If the key is found, a set operation overwrites the value of the existing element.
        /// </value>
        /// <exception cref="KeyNotFoundException">
        ///     Thrown when the property is retrieved and <paramref name="key" /> does not exist in the collection.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when the property is retrieved and memory allocation fails while formatting a missing key.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when setting a value if <paramref name="key" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when setting a value if <paramref name="key" /> is greater than or equal to <see cref="Capacity" />.
        /// </exception>
        public TValue this[int key]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            readonly get
            {
                if (TryGetValue(key, out var obj))
                    return obj;

                ThrowHelpers.ThrowKeyNotFoundException(key);
                return default;
            }
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => Insert(key, value);
        }

        /// <summary>
        ///     Gets a value that indicates whether this has been allocated or initialized.
        /// </summary>
        public readonly bool IsCreated => _dense != null;

        /// <summary>
        ///     Gets a value that indicates whether this is empty.
        /// </summary>
        public readonly bool IsEmpty => _count == 0;

        /// <summary>
        ///     Gets the total number of elements the internal data structure can hold.
        /// </summary>
        public readonly int Capacity => _capacity;

        /// <summary>
        ///     Gets the number of elements contained in this.
        /// </summary>
        public readonly int Count => _count;

        /// <summary>
        ///     Gets the entry with the smallest key in this.
        /// </summary>
        /// <value>The entry with the smallest key in this, or <see langword="null" /> if this is empty.</value>
        public readonly KeyValuePair<int, TValue>? Min
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                if (_count > 0)
                {
                    var index = 0;
                    var min = Unsafe.AsRef<Entry>(_dense).Key;
                    for (var i = 1; i < _count; i = i.WrappingAdd(1))
                    {
                        var key = Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(i)).Key;
                        if (key < min)
                        {
                            min = key;
                            index = i;
                        }
                    }

                    ref var entry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(index));
                    return Unsafe.As<Entry, KeyValuePair<int, TValue>>(ref entry);
                }

                return null;
            }
        }

        /// <summary>
        ///     Gets the entry with the largest key in this.
        /// </summary>
        /// <value>The entry with the largest key in this, or <see langword="null" /> if this is empty.</value>
        public readonly KeyValuePair<int, TValue>? Max
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                if (_count > 0)
                {
                    var index = 0;
                    var max = Unsafe.AsRef<Entry>(_dense).Key;
                    for (var i = 1; i < _count; i = i.WrappingAdd(1))
                    {
                        var key = Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(i)).Key;
                        if (key > max)
                        {
                            max = key;
                            index = i;
                        }
                    }

                    ref var entry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(index));
                    return Unsafe.As<Entry, KeyValuePair<int, TValue>>(ref entry);
                }

                return null;
            }
        }

        /// <summary>
        ///     Initializes a new instance of this class with the specified state.
        /// </summary>
        /// <param name="dense">The dense array of entries.</param>
        /// <param name="sparse">The sparse array mapping keys to candidate dense indices.</param>
        /// <param name="capacity">The total number of elements the internal data structure can hold.</param>
        private UnsafeOrderedSparseSet(Entry* dense, int* sparse, int capacity)
        {
            _dense = dense;
            _sparse = sparse;
            _capacity = capacity;
            _head = -1;
            _tail = -1;
            _count = 0;
            _version = 0;
        }

        /// <summary>
        ///     Creates an ordered sparse set with the specified initial capacity.
        /// </summary>
        /// <param name="capacity">
        ///     The initial number of elements that the instance can hold. Must be non-negative.
        /// </param>
        /// <returns>A newly allocated ordered sparse set.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="capacity" /> is negative.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when the byte count of the dense and sparse arrays including any alignment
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
        /// <remarks>
        ///     The requested capacity is clamped to a minimum of 2; read <see cref="Capacity" /> for the effective value.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UnsafeOrderedSparseSet<TValue> Create(int capacity)
        {
            ThrowHelpers.ThrowIfNegative(capacity, ExceptionArgument.capacity);
            capacity = Math.Max(capacity, 2);
            var alignment = MathHelpers.Max(UnsafeUtilities.AlignOf<Entry>(), UnsafeUtilities.AlignOf<int>());
            var denseByteCount = UnsafeUtilities.AlignUp(Usize.FromI32Unchecked(capacity) * Usize.FromI32Unchecked(Unsafe.SizeOf<Entry>()), alignment);
            var dense = (Entry*)NativeMemoryAllocator.AlignedAlloc(denseByteCount + Usize.FromI32Unchecked(capacity) * Usize.FromI32Unchecked(Unsafe.SizeOf<int>()), alignment);
            var sparse = UnsafeHelpers.AddByteOffset<int>(dense, Isize.FromUsizeUnchecked(denseByteCount));
            UnsafeUtilities.Fill(ref Unsafe.AsRef<byte>(sparse), -1, Usize.FromI32Unchecked(capacity));
            return new UnsafeOrderedSparseSet<TValue>(dense, sparse, capacity);
        }

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public readonly bool Equals(UnsafeOrderedSparseSet<TValue> other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public readonly override bool Equals(object? obj) => obj is UnsafeOrderedSparseSet<TValue> other && other.Equals(this);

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
        public readonly override string ToString() => SR.Format("UnsafeOrderedSparseSet<{0}>", SR.GetTypeName(typeof(TValue)));

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(UnsafeOrderedSparseSet<TValue> left, UnsafeOrderedSparseSet<TValue> right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(UnsafeOrderedSparseSet<TValue> left, UnsafeOrderedSparseSet<TValue> right) => !left.Equals(right);

        /// <summary>
        ///     Performs application-defined tasks associated with
        ///     freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        public readonly void Dispose() => NativeMemoryAllocator.AlignedFree(_dense);

        /// <summary>
        ///     Clears the contents of this.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Clear()
        {
            _head = -1;
            _tail = -1;
            _count = 0;
            _version = _version.WrappingAdd(1);
        }

        /// <summary>
        ///     Sets the capacity. Valid keys range from zero to one less than <paramref name="capacity" />.
        /// </summary>
        /// <param name="capacity">
        ///     The new capacity. It must be at least the current largest key plus one, or at least zero if this
        ///     is empty.
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="capacity" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="capacity" /> is non-negative and is less than the current largest key plus one.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when the byte count of the dense and sparse arrays including any alignment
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
        public void SetCapacity(int capacity)
        {
            var max = Max;
            var maxKey = max.HasValue ? max.GetValueOrDefault().Key : 0;
            var sparseLength = !max.HasValue ? 0 : maxKey.WrappingAdd(1);
            ThrowHelpers.ThrowIfLessThan(capacity, sparseLength, ExceptionArgument.capacity);
            if (capacity != _capacity)
            {
                var alignment = MathHelpers.Max(UnsafeUtilities.AlignOf<Entry>(), UnsafeUtilities.AlignOf<int>());
                var denseByteCount = UnsafeUtilities.AlignUp(Usize.FromI32Unchecked(capacity) * Usize.FromI32Unchecked(Unsafe.SizeOf<Entry>()), alignment);
                var dense = (Entry*)NativeMemoryAllocator.AlignedAlloc(denseByteCount + Usize.FromI32Unchecked(capacity) * Usize.FromI32Unchecked(Unsafe.SizeOf<int>()), alignment);
                var sparse = UnsafeHelpers.AddByteOffset<int>(dense, Isize.FromUsizeUnchecked(denseByteCount));
                UnsafeUtilities.Copy(ref Unsafe.AsRef<byte>(dense), ref Unsafe.AsRef<byte>(_dense), Usize.FromI32Unchecked(_count).WrappingMul(Usize.FromI32Unchecked(Unsafe.SizeOf<Entry>())));
                UnsafeUtilities.Copy(ref Unsafe.AsRef<byte>(sparse), ref Unsafe.AsRef<byte>(_sparse), Usize.FromI32Unchecked(sparseLength).WrappingMul(Usize.FromI32Unchecked(Unsafe.SizeOf<int>())));
                if (capacity > sparseLength)
                    UnsafeUtilities.Fill(ref Unsafe.As<int, byte>(ref Unsafe.Add(ref Unsafe.AsRef<int>(sparse), Isize.FromI32Unchecked(sparseLength))), -1, Usize.FromI32Unchecked(capacity.WrappingSub(sparseLength)));

                NativeMemoryAllocator.AlignedFree(_dense);
                _dense = dense;
                _sparse = sparse;
                _capacity = capacity;
                _version = _version.WrappingAdd(1);
            }
        }

        /// <summary>
        ///     Attempts to add the specified key and value to this.
        /// </summary>
        /// <param name="key">The key of the element to add.</param>
        /// <param name="value">The value of the element to add.</param>
        /// <returns>
        ///     <see langword="true" /> if the key/value pair was successfully
        ///     added to this; otherwise, <see langword="false" />.
        /// </returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="key" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="key" /> is greater than or equal to <see cref="Capacity" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Add(int key, TValue value)
        {
            ThrowHelpers.ThrowIfGreaterThanOrEqual(U32.FromI32Unchecked(key), U32.FromI32Unchecked(_capacity), ExceptionArgument.key);
            if (IndexOfUnchecked(key) != -1)
                return false;

            ref var count = ref _count;
            ref var entry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(count));
            entry.Key = key;
            entry.Value = value;
            entry.Next = -1;
            Unsafe.Add(ref Unsafe.AsRef<int>(_sparse), Isize.FromI32Unchecked(key)) = count;
            ref var tail = ref _tail;
            if (tail != -1)
            {
                Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(tail)).Next = count;
                entry.Previous = tail;
            }
            else
            {
                _head = count;
                entry.Previous = -1;
            }

            tail = count;
            count = count.WrappingAdd(1);
            _version = _version.WrappingAdd(1);
            return true;
        }

        /// <summary>
        ///     Adds a key/value pair to this if the key does not already exist,
        ///     or updates a key/value pair in this if the key already exists.
        /// </summary>
        /// <param name="key">The key of the element to add or update.</param>
        /// <param name="value">The value of the element to add or update.</param>
        /// <returns>
        ///     <see cref="InsertResult.Success" /> if the key/value pair was added to this;
        ///     <see cref="InsertResult.Overwritten" /> if an existing value was replaced.
        /// </returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="key" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="key" /> is greater than or equal to <see cref="Capacity" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public InsertResult Insert(int key, TValue value)
        {
            ThrowHelpers.ThrowIfGreaterThanOrEqual(U32.FromI32Unchecked(key), U32.FromI32Unchecked(_capacity), ExceptionArgument.key);
            var index = IndexOfUnchecked(key);
            if (index != -1)
            {
                Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(index)).Value = value;
                _version = _version.WrappingAdd(1);
                return InsertResult.Overwritten;
            }

            ref var count = ref _count;
            ref var entry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(count));
            entry.Key = key;
            entry.Value = value;
            entry.Next = -1;
            Unsafe.Add(ref Unsafe.AsRef<int>(_sparse), Isize.FromI32Unchecked(key)) = count;
            ref var tail = ref _tail;
            if (tail != -1)
            {
                Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(tail)).Next = count;
                entry.Previous = tail;
            }
            else
            {
                _head = count;
                entry.Previous = -1;
            }

            tail = count;
            count = count.WrappingAdd(1);
            _version = _version.WrappingAdd(1);
            return InsertResult.Success;
        }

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
        public bool Remove(int key)
        {
            var index = IndexOf(key);
            if (index == -1)
                return false;

            ref var entry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(index));
            if (entry.Next != -1)
                Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(entry.Next)).Previous = entry.Previous;
            else
                _tail = entry.Previous;

            if (entry.Previous != -1)
                Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(entry.Previous)).Next = entry.Next;
            else
                _head = entry.Next;

            _count = _count.WrappingSub(1);
            if (index != _count)
            {
                ref var lastEntry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(_count));
                entry = lastEntry;
                if (entry.Next != -1)
                    Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(entry.Next)).Previous = index;
                else
                    _tail = index;

                if (entry.Previous != -1)
                    Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(entry.Previous)).Next = index;
                else
                    _head = index;

                Unsafe.Add(ref Unsafe.AsRef<int>(_sparse), Isize.FromI32Unchecked(lastEntry.Key)) = index;
            }

            Unsafe.Add(ref Unsafe.AsRef<int>(_sparse), Isize.FromI32Unchecked(key)) = -1;
            _version = _version.WrappingAdd(1);
            return true;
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
        public bool Remove(int key, out TValue value)
        {
            var index = IndexOf(key);
            if (index == -1)
            {
                value = default;
                return false;
            }

            ref var entry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(index));
            value = entry.Value;
            if (entry.Next != -1)
                Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(entry.Next)).Previous = entry.Previous;
            else
                _tail = entry.Previous;

            if (entry.Previous != -1)
                Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(entry.Previous)).Next = entry.Next;
            else
                _head = entry.Next;

            _count = _count.WrappingSub(1);
            if (index != _count)
            {
                ref var lastEntry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(_count));
                entry = lastEntry;
                if (entry.Next != -1)
                    Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(entry.Next)).Previous = index;
                else
                    _tail = index;

                if (entry.Previous != -1)
                    Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(entry.Previous)).Next = index;
                else
                    _head = index;

                Unsafe.Add(ref Unsafe.AsRef<int>(_sparse), Isize.FromI32Unchecked(lastEntry.Key)) = index;
            }

            Unsafe.Add(ref Unsafe.AsRef<int>(_sparse), Isize.FromI32Unchecked(key)) = -1;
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
        public readonly bool ContainsKey(int key) => IndexOf(key) != -1;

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
        public readonly bool TryGetValue(int key, out TValue value)
        {
            var index = IndexOf(key);
            if (index != -1)
            {
                value = Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(index)).Value;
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
        public readonly bool TryGetValueReference(int key, out NativePtr<TValue> value)
        {
            var index = IndexOf(key);
            if (index != -1)
            {
                ref var entry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(index));
                value = NativePtr<TValue>.From(UnsafeHelpers.AsPointer(ref entry.Value));
                return true;
            }

            value = default;
            return false;
        }

        /// <summary>
        ///     Determines the index of a specific key in this.
        /// </summary>
        /// <param name="key">The key to locate in this.</param>
        /// <returns>The index of <paramref name="key" /> if found; otherwise, -1.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly int IndexOf(int key) => U32.FromI32Unchecked(key) >= U32.FromI32Unchecked(_capacity) ? -1 : IndexOfUnchecked(key);

        /// <summary>
        ///     Determines the index of a specific key in this.
        /// </summary>
        /// <param name="key">The key to locate. Must be non-negative and less than <see cref="Capacity" />.</param>
        /// <returns>The index of <paramref name="key" /> if found; otherwise, -1.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private readonly int IndexOfUnchecked(int key)
        {
            var index = Unsafe.Add(ref Unsafe.AsRef<int>(_sparse), Isize.FromI32Unchecked(key));
            return U32.FromI32Unchecked(index) < U32.FromI32Unchecked(_count) && Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(index)).Key == key ? index : -1;
        }

        /// <summary>
        ///     Gets the key at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index in the dense array.</param>
        /// <returns>The key at the specified index.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is greater than or equal to <see cref="Count" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly int GetKeyAt(int index)
        {
            ThrowHelpers.ThrowIfGreaterThanOrEqual(U32.FromI32Unchecked(index), U32.FromI32Unchecked(_count), ExceptionArgument.index);
            return Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(index)).Key;
        }

        /// <summary>
        ///     Gets the value at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index in the dense array.</param>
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
            return ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(index)).Value;
        }

        /// <summary>
        ///     Gets the key at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index in the dense array.</param>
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
        public readonly bool TryGetKeyAt(int index, out int key)
        {
            if (U32.FromI32Unchecked(index) >= U32.FromI32Unchecked(_count))
            {
                key = default;
                return false;
            }

            key = Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(index)).Key;
            return true;
        }

        /// <summary>
        ///     Gets the value at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index in the dense array.</param>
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

            value = Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(index)).Value;
            return true;
        }

        /// <summary>
        ///     Gets a reference to the value at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index in the dense array.</param>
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

            value = NativePtr<TValue>.From(UnsafeHelpers.AsPointer(ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(index)).Value));
            return true;
        }

        /// <summary>
        ///     Gets the key/value pair at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index in the dense array.</param>
        /// <returns>The element at the specified index.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is greater than or equal to <see cref="Count" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly KeyValuePair<int, TValue> GetAt(int index)
        {
            ThrowHelpers.ThrowIfGreaterThanOrEqual(U32.FromI32Unchecked(index), U32.FromI32Unchecked(_count), ExceptionArgument.index);
            return Unsafe.As<Entry, KeyValuePair<int, TValue>>(ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(index)));
        }

        /// <summary>
        ///     Gets the key/value pair and a reference to its value at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index in the dense array.</param>
        /// <returns>A pair containing the key and a pointer to the value at the specified index.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is greater than or equal to <see cref="Count" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly KeyValuePair<int, NativePtr<TValue>> GetReferenceAt(int index)
        {
            ThrowHelpers.ThrowIfGreaterThanOrEqual(U32.FromI32Unchecked(index), U32.FromI32Unchecked(_count), ExceptionArgument.index);
            ref var entry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(index));
            return new KeyValuePair<int, NativePtr<TValue>>(entry.Key, NativePtr<TValue>.From(UnsafeHelpers.AsPointer(ref entry.Value)));
        }

        /// <summary>
        ///     Gets the key/value pair at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index in the dense array.</param>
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
        public readonly bool TryGetAt(int index, out KeyValuePair<int, TValue> keyValuePair)
        {
            if (U32.FromI32Unchecked(index) >= U32.FromI32Unchecked(_count))
            {
                keyValuePair = default;
                return false;
            }

            keyValuePair = Unsafe.As<Entry, KeyValuePair<int, TValue>>(ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(index)));
            return true;
        }

        /// <summary>
        ///     Gets the key/value pair and a reference to its value at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index in the dense array.</param>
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
        public readonly bool TryGetReferenceAt(int index, out KeyValuePair<int, NativePtr<TValue>> keyValuePair)
        {
            if (U32.FromI32Unchecked(index) >= U32.FromI32Unchecked(_count))
            {
                keyValuePair = default;
                return false;
            }

            ref var entry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(index));
            keyValuePair = new KeyValuePair<int, NativePtr<TValue>>(entry.Key, NativePtr<TValue>.From(UnsafeHelpers.AsPointer(ref entry.Value)));
            return true;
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetAt(int index, TValue value)
        {
            ThrowHelpers.ThrowIfGreaterThanOrEqual(U32.FromI32Unchecked(index), U32.FromI32Unchecked(_count), ExceptionArgument.index);
            Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(index)).Value = value;
            _version = _version.WrappingAdd(1);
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
            ThrowHelpers.ThrowIfGreaterThanOrEqual(U32.FromI32Unchecked(index), U32.FromI32Unchecked(_count), ExceptionArgument.index);
            ref var entry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(index));
            var key = entry.Key;
            if (entry.Next != -1)
                Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(entry.Next)).Previous = entry.Previous;
            else
                _tail = entry.Previous;

            if (entry.Previous != -1)
                Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(entry.Previous)).Next = entry.Next;
            else
                _head = entry.Next;

            _count = _count.WrappingSub(1);
            if (index != _count)
            {
                ref var lastEntry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(_count));
                entry = lastEntry;
                if (entry.Next != -1)
                    Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(entry.Next)).Previous = index;
                else
                    _tail = index;

                if (entry.Previous != -1)
                    Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(entry.Previous)).Next = index;
                else
                    _head = index;

                Unsafe.Add(ref Unsafe.AsRef<int>(_sparse), Isize.FromI32Unchecked(lastEntry.Key)) = index;
            }

            Unsafe.Add(ref Unsafe.AsRef<int>(_sparse), Isize.FromI32Unchecked(key)) = -1;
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
        public void RemoveAt(int index, out KeyValuePair<int, TValue> keyValuePair)
        {
            ThrowHelpers.ThrowIfGreaterThanOrEqual(U32.FromI32Unchecked(index), U32.FromI32Unchecked(_count), ExceptionArgument.index);
            ref var entry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(index));
            var key = entry.Key;
            keyValuePair = Unsafe.As<Entry, KeyValuePair<int, TValue>>(ref entry);
            if (entry.Next != -1)
                Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(entry.Next)).Previous = entry.Previous;
            else
                _tail = entry.Previous;

            if (entry.Previous != -1)
                Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(entry.Previous)).Next = entry.Next;
            else
                _head = entry.Next;

            _count = _count.WrappingSub(1);
            if (index != _count)
            {
                ref var lastEntry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(_count));
                entry = lastEntry;
                if (entry.Next != -1)
                    Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(entry.Next)).Previous = index;
                else
                    _tail = index;

                if (entry.Previous != -1)
                    Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(entry.Previous)).Next = index;
                else
                    _head = index;

                Unsafe.Add(ref Unsafe.AsRef<int>(_sparse), Isize.FromI32Unchecked(lastEntry.Key)) = index;
            }

            Unsafe.Add(ref Unsafe.AsRef<int>(_sparse), Isize.FromI32Unchecked(key)) = -1;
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
            if (U32.FromI32Unchecked(index) >= U32.FromI32Unchecked(_count))
                return false;

            ref var entry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(index));
            var key = entry.Key;
            if (entry.Next != -1)
                Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(entry.Next)).Previous = entry.Previous;
            else
                _tail = entry.Previous;

            if (entry.Previous != -1)
                Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(entry.Previous)).Next = entry.Next;
            else
                _head = entry.Next;

            _count = _count.WrappingSub(1);
            if (index != _count)
            {
                ref var lastEntry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(_count));
                entry = lastEntry;
                if (entry.Next != -1)
                    Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(entry.Next)).Previous = index;
                else
                    _tail = index;

                if (entry.Previous != -1)
                    Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(entry.Previous)).Next = index;
                else
                    _head = index;

                Unsafe.Add(ref Unsafe.AsRef<int>(_sparse), Isize.FromI32Unchecked(lastEntry.Key)) = index;
            }

            Unsafe.Add(ref Unsafe.AsRef<int>(_sparse), Isize.FromI32Unchecked(key)) = -1;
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
        public bool TryRemoveAt(int index, out KeyValuePair<int, TValue> keyValuePair)
        {
            if (U32.FromI32Unchecked(index) >= U32.FromI32Unchecked(_count))
            {
                keyValuePair = default;
                return false;
            }

            ref var entry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(index));
            var key = entry.Key;
            keyValuePair = Unsafe.As<Entry, KeyValuePair<int, TValue>>(ref entry);
            if (entry.Next != -1)
                Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(entry.Next)).Previous = entry.Previous;
            else
                _tail = entry.Previous;

            if (entry.Previous != -1)
                Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(entry.Previous)).Next = entry.Next;
            else
                _head = entry.Next;

            _count = _count.WrappingSub(1);
            if (index != _count)
            {
                ref var lastEntry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(_count));
                entry = lastEntry;
                if (entry.Next != -1)
                    Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(entry.Next)).Previous = index;
                else
                    _tail = index;

                if (entry.Previous != -1)
                    Unsafe.Add(ref Unsafe.AsRef<Entry>(_dense), Isize.FromI32Unchecked(entry.Previous)).Next = index;
                else
                    _head = index;

                Unsafe.Add(ref Unsafe.AsRef<int>(_sparse), Isize.FromI32Unchecked(lastEntry.Key)) = index;
            }

            Unsafe.Add(ref Unsafe.AsRef<int>(_sparse), Isize.FromI32Unchecked(key)) = -1;
            _version = _version.WrappingAdd(1);
            return true;
        }

        /// <summary>
        ///     Represents an entry.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct Entry
        {
            /// <summary>
            ///     Gets the key of the entry.
            /// </summary>
            public int Key;

            /// <summary>
            ///     Gets the value of the entry.
            /// </summary>
            public TValue Value;

            /// <summary>
            ///     The index of the next entry.
            /// </summary>
            public int Next;

            /// <summary>
            ///     The index of the previous entry.
            /// </summary>
            public int Previous;
        }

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
        public struct Enumerator : IIterator<KeyValuePair<int, TValue>>
        {
            /// <summary>
            ///     Gets the handle to the underlying object.
            /// </summary>
            private readonly UnsafeOrderedSparseSet<TValue>* _handle;

            /// <summary>
            ///     Used to keep the enumerator synchronized with the collection.
            /// </summary>
            private readonly int _version;

            /// <summary>
            ///     The current index.
            /// </summary>
            private int _index;

            /// <summary>
            ///     Initializes a new instance of this class.
            /// </summary>
            /// <param name="handle">The handle to the underlying object.</param>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private Enumerator(UnsafeOrderedSparseSet<TValue>* handle)
            {
                _handle = handle;
                _version = handle->_version;
                _index = -1;
            }

            /// <summary>
            ///     Creates a new instance of this class.
            /// </summary>
            /// <param name="handle">The handle to the underlying object.</param>
            /// <returns>A new instance of this class.</returns>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal static Enumerator From(UnsafeOrderedSparseSet<TValue>* handle) => new(handle);

            /// <summary>
            ///     Advances the enumerator to the next element of the collection.
            /// </summary>
            /// <returns>
            ///     <see langword="true" /> if the enumerator was successfully advanced to the next element;
            ///     <see langword="false" /> if the enumerator has passed the end of the collection.
            /// </returns>
            /// <exception cref="InvalidOperationException">
            ///     Thrown when the collection version has changed after the enumerator was created.
            /// </exception>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool MoveNext()
            {
                var handle = _handle;
                ThrowHelpers.ThrowIfEnumFailedVersion(_version, handle->_version);
                var num = _index.WrappingAdd(1);
                if (num >= handle->_count)
                    return false;

                _index = num;
                return true;
            }

            /// <summary>
            ///     Sets the enumerator to its initial position, which is before the first element in the collection.
            /// </summary>
            public void Reset() => _index = -1;

            /// <summary>
            ///     Gets the element in the collection at the current position of the enumerator.
            /// </summary>
            /// <value>The element in the collection at the current position of the enumerator.</value>
            public readonly KeyValuePair<int, TValue> Current
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                get => Unsafe.As<Entry, KeyValuePair<int, TValue>>(ref Unsafe.Add(ref Unsafe.AsRef<Entry>(_handle->_dense), Isize.FromI32Unchecked(_index)));
            }
        }

        /// <summary>
        ///     Represents the collection of keys.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public readonly struct KeyCollection : IIsCreated, ICountableIterable<int>
        {
            /// <summary>
            ///     Gets the handle to the underlying object.
            /// </summary>
            private readonly UnsafeOrderedSparseSet<TValue>* _handle;

            /// <summary>
            ///     Initializes a new instance of this class.
            /// </summary>
            /// <param name="handle">The handle to the underlying object.</param>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private KeyCollection(UnsafeOrderedSparseSet<TValue>* handle) => _handle = handle;

            /// <summary>
            ///     Creates a new instance of this class.
            /// </summary>
            /// <param name="handle">The handle to the underlying object.</param>
            /// <returns>A new instance of this class.</returns>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal static KeyCollection From(UnsafeOrderedSparseSet<TValue>* handle) => new(handle);

            /// <summary>
            ///     Gets a value that indicates whether this has been allocated or initialized.
            /// </summary>
            public bool IsCreated => _handle != null;

            /// <summary>
            ///     Gets the number of elements contained in this.
            /// </summary>
            public int Count => _handle->_count;

            /// <summary>
            ///     Gets the key at the specified index.
            /// </summary>
            /// <param name="index">The zero-based index of the key to get.</param>
            /// <exception cref="ArgumentOutOfRangeException">
            ///     Thrown when <paramref name="index" /> is negative.
            /// </exception>
            /// <exception cref="ArgumentOutOfRangeException">
            ///     Thrown when <paramref name="index" /> is greater than or equal to <see cref="Count" />.
            /// </exception>
            public int this[int index]
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                get
                {
                    var handle = _handle;
                    ThrowHelpers.ThrowIfGreaterThanOrEqual(U32.FromI32Unchecked(index), U32.FromI32Unchecked(handle->_count), ExceptionArgument.index);
                    return Unsafe.Add(ref Unsafe.AsRef<Entry>(handle->_dense), Isize.FromI32Unchecked(index)).Key;
                }
            }

            /// <summary>
            ///     Returns an enumerator that iterates through the collection.
            /// </summary>
            /// <returns>An enumerator that iterates through the collection.</returns>
            public Enumerator GetEnumerator() => Enumerator.From(_handle);

            /// <summary>
            ///     Supports a simple iteration over a generic collection.
            /// </summary>
            [StructLayout(LayoutKind.Sequential)]
            public struct Enumerator : IIterator<int>
            {
                /// <summary>
                ///     Gets the handle to the underlying object.
                /// </summary>
                private readonly UnsafeOrderedSparseSet<TValue>* _handle;

                /// <summary>
                ///     Used to keep the enumerator synchronized with the collection.
                /// </summary>
                private readonly int _version;

                /// <summary>
                ///     The current index.
                /// </summary>
                private int _index;

                /// <summary>
                ///     Initializes a new instance of this class.
                /// </summary>
                /// <param name="handle">The handle to the underlying object.</param>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private Enumerator(UnsafeOrderedSparseSet<TValue>* handle)
                {
                    _handle = handle;
                    _version = handle->_version;
                    _index = -1;
                }

                /// <summary>
                ///     Creates a new instance of this class.
                /// </summary>
                /// <param name="handle">The handle to the underlying object.</param>
                /// <returns>A new instance of this class.</returns>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                internal static Enumerator From(UnsafeOrderedSparseSet<TValue>* handle) => new(handle);

                /// <summary>
                ///     Advances the enumerator to the next element of the collection.
                /// </summary>
                /// <returns>
                ///     <see langword="true" /> if the enumerator was successfully advanced to the next element;
                ///     <see langword="false" /> if the enumerator has passed the end of the collection.
                /// </returns>
                /// <exception cref="InvalidOperationException">
                ///     Thrown when the collection version has changed after the enumerator was created.
                /// </exception>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                public bool MoveNext()
                {
                    var handle = _handle;
                    ThrowHelpers.ThrowIfEnumFailedVersion(_version, handle->_version);
                    var num = _index.WrappingAdd(1);
                    if (num >= handle->_count)
                        return false;

                    _index = num;
                    return true;
                }

                /// <summary>
                ///     Sets the enumerator to its initial position, which
                ///     is before the first element in the collection.
                /// </summary>
                public void Reset() => _index = -1;

                /// <summary>
                ///     Gets the element in the collection at the current position of the enumerator.
                /// </summary>
                /// <value>The element in the collection at the current position of the enumerator.</value>
                public readonly int Current
                {
                    [MethodImpl(MethodImplOptions.AggressiveInlining)]
                    get => Unsafe.Add(ref Unsafe.AsRef<Entry>(_handle->_dense), Isize.FromI32Unchecked(_index)).Key;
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
            private readonly UnsafeOrderedSparseSet<TValue>* _handle;

            /// <summary>
            ///     Initializes a new instance of this class.
            /// </summary>
            /// <param name="handle">The handle to the underlying object.</param>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private ValueCollection(UnsafeOrderedSparseSet<TValue>* handle) => _handle = handle;

            /// <summary>
            ///     Creates a new instance of this class.
            /// </summary>
            /// <param name="handle">The handle to the underlying object.</param>
            /// <returns>A new instance of this class.</returns>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal static ValueCollection From(UnsafeOrderedSparseSet<TValue>* handle) => new(handle);

            /// <summary>
            ///     Gets a value that indicates whether this has been allocated or initialized.
            /// </summary>
            public bool IsCreated => _handle != null;

            /// <summary>
            ///     Gets the number of elements contained in this.
            /// </summary>
            public int Count => _handle->_count;

            /// <summary>
            ///     Gets a reference to the value at the specified index.
            /// </summary>
            /// <param name="index">The zero-based index of the value in the collection.</param>
            /// <exception cref="ArgumentOutOfRangeException">
            ///     Thrown when <paramref name="index" /> is negative.
            /// </exception>
            /// <exception cref="ArgumentOutOfRangeException">
            ///     Thrown when <paramref name="index" /> is greater than or equal to <see cref="Count" />.
            /// </exception>
            public ref TValue this[int index]
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                get
                {
                    var handle = _handle;
                    ThrowHelpers.ThrowIfGreaterThanOrEqual(U32.FromI32Unchecked(index), U32.FromI32Unchecked(handle->_count), ExceptionArgument.index);
                    return ref Unsafe.Add(ref Unsafe.AsRef<Entry>(handle->_dense), Isize.FromI32Unchecked(index)).Value;
                }
            }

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
                private readonly UnsafeOrderedSparseSet<TValue>* _handle;

                /// <summary>
                ///     Used to keep the enumerator synchronized with the collection.
                /// </summary>
                private readonly int _version;

                /// <summary>
                ///     The current index.
                /// </summary>
                private int _index;

                /// <summary>
                ///     Initializes a new instance of this class.
                /// </summary>
                /// <param name="handle">The handle to the underlying object.</param>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private Enumerator(UnsafeOrderedSparseSet<TValue>* handle)
                {
                    _handle = handle;
                    _version = handle->_version;
                    _index = -1;
                }

                /// <summary>
                ///     Creates a new instance of this class.
                /// </summary>
                /// <param name="handle">The handle to the underlying object.</param>
                /// <returns>A new instance of this class.</returns>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                internal static Enumerator From(UnsafeOrderedSparseSet<TValue>* handle) => new(handle);

                /// <summary>
                ///     Advances the enumerator to the next element of the collection.
                /// </summary>
                /// <returns>
                ///     <see langword="true" /> if the enumerator was successfully advanced to the next element;
                ///     <see langword="false" /> if the enumerator has passed the end of the collection.
                /// </returns>
                /// <exception cref="InvalidOperationException">
                ///     Thrown when the collection version has changed after the enumerator was created.
                /// </exception>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                public bool MoveNext()
                {
                    var handle = _handle;
                    ThrowHelpers.ThrowIfEnumFailedVersion(_version, handle->_version);
                    var num = _index.WrappingAdd(1);
                    if (num >= handle->_count)
                        return false;

                    _index = num;
                    return true;
                }

                /// <summary>
                ///     Sets the enumerator to its initial position, which
                ///     is before the first element in the collection.
                /// </summary>
                public void Reset() => _index = -1;

                /// <summary>
                ///     Gets the element in the collection at the current position of the enumerator.
                /// </summary>
                /// <value>The element in the collection at the current position of the enumerator.</value>
                public readonly TValue Current
                {
                    [MethodImpl(MethodImplOptions.AggressiveInlining)]
                    get => Unsafe.Add(ref Unsafe.AsRef<Entry>(_handle->_dense), Isize.FromI32Unchecked(_index)).Value;
                }
            }
        }

        /// <summary>
        ///     Represents the collection of key/value pairs.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public readonly struct OrderedKeyValuePairCollection : IIsCreated, ICountableIterable<KeyValuePair<int, TValue>>
        {
            /// <summary>
            ///     Gets the handle to the underlying object.
            /// </summary>
            private readonly UnsafeOrderedSparseSet<TValue>* _handle;

            /// <summary>
            ///     Initializes a new instance of this class.
            /// </summary>
            /// <param name="handle">The handle to the underlying object.</param>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private OrderedKeyValuePairCollection(UnsafeOrderedSparseSet<TValue>* handle) => _handle = handle;

            /// <summary>
            ///     Creates a new instance of this class.
            /// </summary>
            /// <param name="handle">The handle to the underlying object.</param>
            /// <returns>A new instance of this class.</returns>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal static OrderedKeyValuePairCollection From(UnsafeOrderedSparseSet<TValue>* handle) => new(handle);

            /// <summary>
            ///     Gets a value that indicates whether this has been allocated or initialized.
            /// </summary>
            public bool IsCreated => _handle != null;

            /// <summary>
            ///     Gets the number of elements contained in this.
            /// </summary>
            public int Count => _handle->_count;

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
            public int CopyTo([MustNotSelfAlias] Span<KeyValuePair<int, TValue>> buffer, int count)
            {
                ThrowHelpers.ThrowIfNegative(count, ExceptionArgument.count);
                ref var reference = ref MemoryMarshal.GetReference(buffer);
                count = Math.Min(buffer.Length, Math.Min(count, _handle->_count));
                var dense = _handle->_dense;
                var current = _handle->_head;
                for (var index = 0; index < count; index = index.WrappingAdd(1))
                {
                    ref var entry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(dense), Isize.FromI32Unchecked(current));
                    UnsafeHelpers.WriteUnaligned(ref Unsafe.Add(ref reference, Isize.FromI32Unchecked(index)), new KeyValuePair<int, TValue>(entry.Key, entry.Value));
                    current = entry.Next;
                }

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
            public int CopyTo([MustNotSelfAlias] Span<byte> buffer, int count) => CopyTo(MemoryMarshal.Cast<byte, KeyValuePair<int, TValue>>(buffer), count);

            /// <summary>
            ///     Copies all elements from this into a destination span. The span must
            ///     have a length at least equal to the current number of elements in this.
            /// </summary>
            /// <param name="buffer">The destination span to which all elements are copied.</param>
            /// <exception cref="ArgumentOutOfRangeException">
            ///     Thrown when <paramref name="buffer" /> has insufficient length to hold all the elements of this.
            /// </exception>
            public void CopyTo([MustNotSelfAlias] Span<KeyValuePair<int, TValue>> buffer)
            {
                ThrowHelpers.ThrowIfLessThan(buffer.Length, Count, ExceptionArgument.buffer);
                ref var reference = ref MemoryMarshal.GetReference(buffer);
                var dense = _handle->_dense;
                var current = _handle->_head;
                for (var index = 0; index < _handle->_count; index = index.WrappingAdd(1))
                {
                    ref var entry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(dense), Isize.FromI32Unchecked(current));
                    UnsafeHelpers.WriteUnaligned(ref Unsafe.Add(ref reference, Isize.FromI32Unchecked(index)), new KeyValuePair<int, TValue>(entry.Key, entry.Value));
                    current = entry.Next;
                }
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
            public void CopyTo([MustNotSelfAlias] Span<byte> buffer) => CopyTo(MemoryMarshal.Cast<byte, KeyValuePair<int, TValue>>(buffer));

            /// <summary>
            ///     Returns an enumerator that iterates through the collection.
            /// </summary>
            /// <returns>An enumerator that iterates through the collection.</returns>
            public Enumerator GetEnumerator() => Enumerator.From(_handle);

            /// <summary>
            ///     Supports a simple iteration over a generic collection.
            /// </summary>
            [StructLayout(LayoutKind.Sequential)]
            public struct Enumerator : IIterator<KeyValuePair<int, TValue>>
            {
                /// <summary>
                ///     Gets the handle to the underlying object.
                /// </summary>
                private readonly UnsafeOrderedSparseSet<TValue>* _handle;

                /// <summary>
                ///     Used to keep the enumerator synchronized with the collection.
                /// </summary>
                private readonly int _version;

                /// <summary>
                ///     The current index.
                /// </summary>
                private int _index;

                /// <summary>
                ///     The entry at the current position of the enumerator.
                /// </summary>
                private Entry* _current;

                /// <summary>
                ///     Initializes a new instance of this class.
                /// </summary>
                /// <param name="handle">The handle to the underlying object.</param>
                /// <param name="current">The first entry in insertion order, or null if the set is empty.</param>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private Enumerator(UnsafeOrderedSparseSet<TValue>* handle, Entry* current)
                {
                    _handle = handle;
                    _version = handle->_version;
                    _index = -1;
                    _current = current;
                }

                /// <summary>
                ///     Creates a new instance of this class.
                /// </summary>
                /// <param name="handle">The handle to the underlying object.</param>
                /// <returns>A new instance of this class.</returns>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                internal static Enumerator From(UnsafeOrderedSparseSet<TValue>* handle)
                {
                    var current = handle->_head != -1 ? UnsafeHelpers.Add<Entry>(handle->_dense, Isize.FromI32Unchecked(handle->_head)) : null;
                    return new Enumerator(handle, current);
                }

                /// <summary>
                ///     Advances the enumerator to the next element of the collection.
                /// </summary>
                /// <returns>
                ///     <see langword="true" /> if the enumerator was successfully advanced to the next element;
                ///     <see langword="false" /> if the enumerator has passed the end of the collection.
                /// </returns>
                /// <exception cref="InvalidOperationException">
                ///     Thrown when the collection version has changed after the enumerator was created.
                /// </exception>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                public bool MoveNext()
                {
                    var handle = _handle;
                    ThrowHelpers.ThrowIfEnumFailedVersion(_version, handle->_version);
                    var num = _index.WrappingAdd(1);
                    if (num >= handle->_count)
                        return false;

                    _index = num;
                    if (num != 0)
                        _current = UnsafeHelpers.Add<Entry>(handle->_dense, Isize.FromI32Unchecked(_current->Next));

                    return true;
                }

                /// <summary>
                ///     Sets the enumerator to its initial position, which
                ///     is before the first element in the collection.
                /// </summary>
                public void Reset()
                {
                    var handle = _handle;
                    _index = -1;
                    _current = handle->_head != -1 ? UnsafeHelpers.Add<Entry>(handle->_dense, Isize.FromI32Unchecked(handle->_head)) : null;
                }

                /// <summary>
                ///     Gets the element in the collection at the current position of the enumerator.
                /// </summary>
                /// <value>The element in the collection at the current position of the enumerator.</value>
                public readonly KeyValuePair<int, TValue> Current
                {
                    [MethodImpl(MethodImplOptions.AggressiveInlining)]
                    get => Unsafe.AsRef<KeyValuePair<int, TValue>>(_current);
                }
            }
        }

        /// <summary>
        ///     Represents the collection of keys.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public readonly struct OrderedKeyCollection : IIsCreated, ICountableIterable<int>
        {
            /// <summary>
            ///     Gets the handle to the underlying object.
            /// </summary>
            private readonly UnsafeOrderedSparseSet<TValue>* _handle;

            /// <summary>
            ///     Initializes a new instance of this class.
            /// </summary>
            /// <param name="handle">The handle to the underlying object.</param>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private OrderedKeyCollection(UnsafeOrderedSparseSet<TValue>* handle) => _handle = handle;

            /// <summary>
            ///     Creates a new instance of this class.
            /// </summary>
            /// <param name="handle">The handle to the underlying object.</param>
            /// <returns>A new instance of this class.</returns>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal static OrderedKeyCollection From(UnsafeOrderedSparseSet<TValue>* handle) => new(handle);

            /// <summary>
            ///     Gets a value that indicates whether this has been allocated or initialized.
            /// </summary>
            public bool IsCreated => _handle != null;

            /// <summary>
            ///     Gets the number of elements contained in this.
            /// </summary>
            public int Count => _handle->_count;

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
            public int CopyTo([MustNotSelfAlias] Span<int> buffer, int count)
            {
                ThrowHelpers.ThrowIfNegative(count, ExceptionArgument.count);
                ref var reference = ref MemoryMarshal.GetReference(buffer);
                count = Math.Min(buffer.Length, Math.Min(count, _handle->_count));
                var dense = _handle->_dense;
                var current = _handle->_head;
                for (var index = 0; index < count; index = index.WrappingAdd(1))
                {
                    ref var entry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(dense), Isize.FromI32Unchecked(current));
                    UnsafeHelpers.WriteUnaligned(ref Unsafe.Add(ref reference, Isize.FromI32Unchecked(index)), entry.Key);
                    current = entry.Next;
                }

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
            public int CopyTo([MustNotSelfAlias] Span<byte> buffer, int count) => CopyTo(MemoryMarshal.Cast<byte, int>(buffer), count);

            /// <summary>
            ///     Copies all elements from this into a destination span. The span must
            ///     have a length at least equal to the current number of elements in this.
            /// </summary>
            /// <param name="buffer">The destination span to which all elements are copied.</param>
            /// <exception cref="ArgumentOutOfRangeException">
            ///     Thrown when <paramref name="buffer" /> has insufficient length to hold all the elements of this.
            /// </exception>
            public void CopyTo([MustNotSelfAlias] Span<int> buffer)
            {
                ThrowHelpers.ThrowIfLessThan(buffer.Length, Count, ExceptionArgument.buffer);
                ref var reference = ref MemoryMarshal.GetReference(buffer);
                var dense = _handle->_dense;
                var current = _handle->_head;
                for (var index = 0; index < _handle->_count; index = index.WrappingAdd(1))
                {
                    ref var entry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(dense), Isize.FromI32Unchecked(current));
                    UnsafeHelpers.WriteUnaligned(ref Unsafe.Add(ref reference, Isize.FromI32Unchecked(index)), entry.Key);
                    current = entry.Next;
                }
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
            public void CopyTo([MustNotSelfAlias] Span<byte> buffer) => CopyTo(MemoryMarshal.Cast<byte, int>(buffer));

            /// <summary>
            ///     Returns an enumerator that iterates through the collection.
            /// </summary>
            /// <returns>An enumerator that iterates through the collection.</returns>
            public Enumerator GetEnumerator() => Enumerator.From(_handle);

            /// <summary>
            ///     Supports a simple iteration over a generic collection.
            /// </summary>
            [StructLayout(LayoutKind.Sequential)]
            public struct Enumerator : IIterator<int>
            {
                /// <summary>
                ///     Gets the handle to the underlying object.
                /// </summary>
                private readonly UnsafeOrderedSparseSet<TValue>* _handle;

                /// <summary>
                ///     Used to keep the enumerator synchronized with the collection.
                /// </summary>
                private readonly int _version;

                /// <summary>
                ///     The current index.
                /// </summary>
                private int _index;

                /// <summary>
                ///     The entry at the current position of the enumerator.
                /// </summary>
                private Entry* _current;

                /// <summary>
                ///     Initializes a new instance of this class.
                /// </summary>
                /// <param name="handle">The handle to the underlying object.</param>
                /// <param name="current">The first entry in insertion order, or null if the set is empty.</param>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private Enumerator(UnsafeOrderedSparseSet<TValue>* handle, Entry* current)
                {
                    _handle = handle;
                    _version = handle->_version;
                    _index = -1;
                    _current = current;
                }

                /// <summary>
                ///     Creates a new instance of this class.
                /// </summary>
                /// <param name="handle">The handle to the underlying object.</param>
                /// <returns>A new instance of this class.</returns>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                internal static Enumerator From(UnsafeOrderedSparseSet<TValue>* handle)
                {
                    var current = handle->_head != -1 ? UnsafeHelpers.Add<Entry>(handle->_dense, Isize.FromI32Unchecked(handle->_head)) : null;
                    return new Enumerator(handle, current);
                }

                /// <summary>
                ///     Advances the enumerator to the next element of the collection.
                /// </summary>
                /// <returns>
                ///     <see langword="true" /> if the enumerator was successfully advanced to the next element;
                ///     <see langword="false" /> if the enumerator has passed the end of the collection.
                /// </returns>
                /// <exception cref="InvalidOperationException">
                ///     Thrown when the collection version has changed after the enumerator was created.
                /// </exception>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                public bool MoveNext()
                {
                    var handle = _handle;
                    ThrowHelpers.ThrowIfEnumFailedVersion(_version, handle->_version);
                    var num = _index.WrappingAdd(1);
                    if (num >= handle->_count)
                        return false;

                    _index = num;
                    if (num != 0)
                        _current = UnsafeHelpers.Add<Entry>(handle->_dense, Isize.FromI32Unchecked(_current->Next));

                    return true;
                }

                /// <summary>
                ///     Sets the enumerator to its initial position, which
                ///     is before the first element in the collection.
                /// </summary>
                public void Reset()
                {
                    var handle = _handle;
                    _index = -1;
                    _current = handle->_head != -1 ? UnsafeHelpers.Add<Entry>(handle->_dense, Isize.FromI32Unchecked(handle->_head)) : null;
                }

                /// <summary>
                ///     Gets the element in the collection at the current position of the enumerator.
                /// </summary>
                /// <value>The element in the collection at the current position of the enumerator.</value>
                public int Current
                {
                    [MethodImpl(MethodImplOptions.AggressiveInlining)]
                    get => _current->Key;
                }
            }
        }

        /// <summary>
        ///     Represents the collection of values.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public readonly struct OrderedValueCollection : IIsCreated, ICountableIterable<TValue>
        {
            /// <summary>
            ///     Gets the handle to the underlying object.
            /// </summary>
            private readonly UnsafeOrderedSparseSet<TValue>* _handle;

            /// <summary>
            ///     Initializes a new instance of this class.
            /// </summary>
            /// <param name="handle">The handle to the underlying object.</param>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private OrderedValueCollection(UnsafeOrderedSparseSet<TValue>* handle) => _handle = handle;

            /// <summary>
            ///     Creates a new instance of this class.
            /// </summary>
            /// <param name="handle">The handle to the underlying object.</param>
            /// <returns>A new instance of this class.</returns>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal static OrderedValueCollection From(UnsafeOrderedSparseSet<TValue>* handle) => new(handle);

            /// <summary>
            ///     Gets a value that indicates whether this has been allocated or initialized.
            /// </summary>
            public bool IsCreated => _handle != null;

            /// <summary>
            ///     Gets the number of elements contained in this.
            /// </summary>
            public int Count => _handle->_count;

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
                var dense = _handle->_dense;
                var current = _handle->_head;
                for (var index = 0; index < count; index = index.WrappingAdd(1))
                {
                    ref var entry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(dense), Isize.FromI32Unchecked(current));
                    UnsafeHelpers.WriteUnaligned(ref Unsafe.Add(ref reference, Isize.FromI32Unchecked(index)), entry.Value);
                    current = entry.Next;
                }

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
            public void CopyTo([MustNotSelfAlias] Span<TValue> buffer)
            {
                ThrowHelpers.ThrowIfLessThan(buffer.Length, Count, ExceptionArgument.buffer);
                ref var reference = ref MemoryMarshal.GetReference(buffer);
                var dense = _handle->_dense;
                var current = _handle->_head;
                for (var index = 0; index < _handle->_count; index = index.WrappingAdd(1))
                {
                    ref var entry = ref Unsafe.Add(ref Unsafe.AsRef<Entry>(dense), Isize.FromI32Unchecked(current));
                    UnsafeHelpers.WriteUnaligned(ref Unsafe.Add(ref reference, Isize.FromI32Unchecked(index)), entry.Value);
                    current = entry.Next;
                }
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
                private readonly UnsafeOrderedSparseSet<TValue>* _handle;

                /// <summary>
                ///     Used to keep the enumerator synchronized with the collection.
                /// </summary>
                private readonly int _version;

                /// <summary>
                ///     The current index.
                /// </summary>
                private int _index;

                /// <summary>
                ///     The entry at the current position of the enumerator.
                /// </summary>
                private Entry* _current;

                /// <summary>
                ///     Initializes a new instance of this class.
                /// </summary>
                /// <param name="handle">The handle to the underlying object.</param>
                /// <param name="current">The first entry in insertion order, or null if the set is empty.</param>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private Enumerator(UnsafeOrderedSparseSet<TValue>* handle, Entry* current)
                {
                    _handle = handle;
                    _version = handle->_version;
                    _index = -1;
                    _current = current;
                }

                /// <summary>
                ///     Creates a new instance of this class.
                /// </summary>
                /// <param name="handle">The handle to the underlying object.</param>
                /// <returns>A new instance of this class.</returns>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                internal static Enumerator From(UnsafeOrderedSparseSet<TValue>* handle)
                {
                    var current = handle->_head != -1 ? UnsafeHelpers.Add<Entry>(handle->_dense, Isize.FromI32Unchecked(handle->_head)) : null;
                    return new Enumerator(handle, current);
                }

                /// <summary>
                ///     Advances the enumerator to the next element of the collection.
                /// </summary>
                /// <returns>
                ///     <see langword="true" /> if the enumerator was successfully advanced to the next element;
                ///     <see langword="false" /> if the enumerator has passed the end of the collection.
                /// </returns>
                /// <exception cref="InvalidOperationException">
                ///     Thrown when the collection version has changed after the enumerator was created.
                /// </exception>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                public bool MoveNext()
                {
                    var handle = _handle;
                    ThrowHelpers.ThrowIfEnumFailedVersion(_version, handle->_version);
                    var num = _index.WrappingAdd(1);
                    if (num >= handle->_count)
                        return false;

                    _index = num;
                    if (num != 0)
                        _current = UnsafeHelpers.Add<Entry>(handle->_dense, Isize.FromI32Unchecked(_current->Next));

                    return true;
                }

                /// <summary>
                ///     Sets the enumerator to its initial position, which
                ///     is before the first element in the collection.
                /// </summary>
                public void Reset()
                {
                    var handle = _handle;
                    _index = -1;
                    _current = handle->_head != -1 ? UnsafeHelpers.Add<Entry>(handle->_dense, Isize.FromI32Unchecked(handle->_head)) : null;
                }

                /// <summary>
                ///     Gets the element in the collection at the current position of the enumerator.
                /// </summary>
                /// <value>The element in the collection at the current position of the enumerator.</value>
                public TValue Current
                {
                    [MethodImpl(MethodImplOptions.AggressiveInlining)]
                    get => _current->Value;
                }
            }
        }
    }
}