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
    [NativeCollection(FromType.Standard)]
    [BindingType(typeof(UnsafeOrderedDictionary<,>))]
    public readonly unsafe struct NativeOrderedDictionary<TKey, TValue> : IIsCreated, IDisposable, IEquatable<NativeOrderedDictionary<TKey, TValue>>, ICountableIterable<KeyValuePair<TKey, TValue>> where TKey : unmanaged, IEquatable<TKey> where TValue : unmanaged
    {
        /// <summary>
        ///     Gets a collection containing the keys in the dictionary.
        /// </summary>
        public UnsafeOrderedDictionary<TKey, TValue>.KeyCollection Keys => _handle->Keys;

        /// <summary>
        ///     Gets a collection containing the values in the dictionary.
        /// </summary>
        public UnsafeOrderedDictionary<TKey, TValue>.ValueCollection Values => _handle->Values;

        /// <summary>
        ///     Gets the handle to the underlying object.
        /// </summary>
        private readonly UnsafeOrderedDictionary<TKey, TValue>* _handle;

        /// <summary>
        ///     Initializes a new instance of this class with the specified handle.
        /// </summary>
        /// <param name="handle">The handle to the underlying object.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private NativeOrderedDictionary(UnsafeOrderedDictionary<TKey, TValue>* handle) => _handle = handle;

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
        public static NativeOrderedDictionary<TKey, TValue> Create(int capacity)
        {
            var value = UnsafeOrderedDictionary<TKey, TValue>.Create(capacity);
            return new NativeOrderedDictionary<TKey, TValue>(Box.New(ref value));
        }

        /// <summary>
        ///     Gets a value that indicates whether this has been allocated or initialized.
        /// </summary>
        public bool IsCreated => _handle != null;

        /// <summary>
        ///     Gets a value that indicates whether this is empty.
        /// </summary>
        public bool IsEmpty => _handle->IsEmpty;

        /// <summary>
        ///     Gets the number of elements contained in this.
        /// </summary>
        public int Count => _handle->Count;

        /// <summary>
        ///     Gets the total number of elements the internal data structure can hold.
        /// </summary>
        public int Capacity => _handle->Capacity;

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
            get => Unsafe.AsRef<UnsafeOrderedDictionary<TKey, TValue>>(_handle)[key];
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => Unsafe.AsRef<UnsafeOrderedDictionary<TKey, TValue>>(_handle)[key] = value;
        }

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public bool Equals(NativeOrderedDictionary<TKey, TValue> other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public override bool Equals(object? obj) => obj is NativeOrderedDictionary<TKey, TValue> other && other.Equals(this);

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
        public override string ToString() => SR.Format("NativeOrderedDictionary<{0}, {1}>", SR.GetTypeName(typeof(TKey)), SR.GetTypeName(typeof(TValue)));

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(NativeOrderedDictionary<TKey, TValue> left, NativeOrderedDictionary<TKey, TValue> right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(NativeOrderedDictionary<TKey, TValue> left, NativeOrderedDictionary<TKey, TValue> right) => !left.Equals(right);

        /// <summary>
        ///     Performs application-defined tasks associated with
        ///     freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        public void Dispose() => Box.Drop(_handle);

        /// <summary>
        ///     Clears the contents of this.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Clear() => _handle->Clear();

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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Add(TKey key, TValue value) => _handle->Add(key, value);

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
        public bool TryAdd(TKey key, TValue value) => _handle->TryAdd(key, value);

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
        public bool Remove(TKey key) => _handle->Remove(key);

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
        public bool Remove(TKey key, out TValue value) => _handle->Remove(key, out value);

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
        public void RemoveAt(int index) => _handle->RemoveAt(index);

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
        public void RemoveAt(int index, out KeyValuePair<TKey, TValue> keyValuePair) => _handle->RemoveAt(index, out keyValuePair);

        /// <summary>
        ///     Removes the item at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index of the item to remove.</param>
        /// <returns>
        ///     <see langword="true" /> if the item is successfully removed; otherwise, <see langword="false" />.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryRemoveAt(int index) => _handle->TryRemoveAt(index);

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
        public bool TryRemoveAt(int index, out KeyValuePair<TKey, TValue> keyValuePair) => _handle->TryRemoveAt(index, out keyValuePair);

        /// <summary>
        ///     Determines whether this contains the specified key.
        /// </summary>
        /// <param name="key">The key to locate in this.</param>
        /// <returns>
        ///     <see langword="true" /> if this contains an element with
        ///     the specified key; otherwise, <see langword="false" />.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool ContainsKey(TKey key) => _handle->ContainsKey(key);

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
        public bool TryGetValue(TKey key, out TValue value) => _handle->TryGetValue(key, out value);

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
        public bool TryGetValueReference(TKey key, out NativePtr<TValue> value) => _handle->TryGetValueReference(key, out value);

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
        public ref TValue GetValueRefOrNullRef(TKey key) => ref _handle->GetValueRefOrNullRef(key);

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
        public ref TValue GetValueRefOrNullRef(TKey key, out bool exists) => ref _handle->GetValueRefOrNullRef(key, out exists);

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
        public ref TValue GetValueRefOrAddDefault(TKey key) => ref _handle->GetValueRefOrAddDefault(key);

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
        public ref TValue GetValueRefOrAddDefault(TKey key, out bool exists) => ref _handle->GetValueRefOrAddDefault(key, out exists);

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
        public TKey GetKeyAt(int index) => _handle->GetKeyAt(index);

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
        public ref TValue GetValueAt(int index) => ref _handle->GetValueAt(index);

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
        public bool TryGetKeyAt(int index, out TKey key) => _handle->TryGetKeyAt(index, out key);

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
        public bool TryGetValueAt(int index, out TValue value) => _handle->TryGetValueAt(index, out value);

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
        public bool TryGetValueReferenceAt(int index, out NativePtr<TValue> value) => _handle->TryGetValueReferenceAt(index, out value);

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
        public KeyValuePair<TKey, TValue> GetAt(int index) => _handle->GetAt(index);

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
        public KeyValuePair<TKey, NativePtr<TValue>> GetReferenceAt(int index) => _handle->GetReferenceAt(index);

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
        public bool TryGetAt(int index, out KeyValuePair<TKey, TValue> keyValuePair) => _handle->TryGetAt(index, out keyValuePair);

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
        public bool TryGetReferenceAt(int index, out KeyValuePair<TKey, NativePtr<TValue>> keyValuePair) => _handle->TryGetReferenceAt(index, out keyValuePair);

        /// <summary>
        ///     Determines the index of a specific key in this.
        /// </summary>
        /// <param name="key">The key to locate in this.</param>
        /// <returns>The index of <paramref name="key" /> if found; otherwise, -1.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int IndexOf(TKey key) => _handle->IndexOf(key);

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
        public void Insert(int index, TKey key, TValue value) => _handle->Insert(index, key, value);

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
        public void SetAt(int index, TValue value) => _handle->SetAt(index, value);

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
        public void SetAt(int index, TKey key, TValue value) => _handle->SetAt(index, key, value);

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
        public int EnsureCapacity(int capacity) => _handle->EnsureCapacity(capacity);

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
        public int TrimExcess() => _handle->TrimExcess();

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
        public int TrimExcess(int capacity) => _handle->TrimExcess(capacity);

        /// <summary>
        ///     Copies up to the specified number of elements from this. The actual number of copied elements is
        ///     limited by the span's length, the specified count, and the current number of elements in this.
        /// </summary>
        /// <param name="buffer">The destination span to which elements are copied.</param>
        /// <param name="count">The maximum number of elements to copy. Must be non-negative.</param>
        /// <returns>The actual number of elements copied from this.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="count" /> is negative.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int CopyTo([MustNotSelfAlias] Span<KeyValuePair<TKey, TValue>> buffer, int count) => _handle->CopyTo(buffer, count);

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
        public int CopyTo([MustNotSelfAlias] Span<byte> buffer, int count) => CopyTo(MemoryMarshal.Cast<byte, KeyValuePair<TKey, TValue>>(buffer), count);

        /// <summary>
        ///     Copies all elements from this into a destination span. The span must
        ///     have a length at least equal to the current number of elements in this.
        /// </summary>
        /// <param name="buffer">The destination span to which all elements are copied.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="buffer" /> has insufficient length to hold all the elements of this.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void CopyTo([MustNotSelfAlias] Span<KeyValuePair<TKey, TValue>> buffer) => _handle->CopyTo(buffer);

        /// <summary>
        ///     Copies all elements from this into a destination span. The byte span must
        ///     have enough space for all elements in their entirety.
        /// </summary>
        /// <param name="buffer">The destination span to which all elements are copied.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="buffer" /> has insufficient length to hold all the elements of this.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void CopyTo([MustNotSelfAlias] Span<byte> buffer) => _handle->CopyTo(buffer);

        /// <summary>
        ///     Returns an enumerator that iterates through the collection.
        /// </summary>
        /// <returns>An enumerator that iterates through the collection.</returns>
        public UnsafeOrderedDictionary<TKey, TValue>.Enumerator GetEnumerator() => _handle->GetEnumerator();
    }
}