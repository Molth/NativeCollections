using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Represents a dictionary with ordinal UTF-16 keys stored in a compressed radix tree.
    /// </summary>
    /// <typeparam name="TValue">The unmanaged value type.</typeparam>
    [StructLayout(LayoutKind.Sequential)]
    [NativeCollection(FromType.None)]
    [BindingType(typeof(UnsafeStringRadixDictionary<>))]
    public readonly unsafe struct NativeStringRadixDictionary<TValue> : IIsCreated, IDisposable, IEquatable<NativeStringRadixDictionary<TValue>> where TValue : unmanaged
    {
        /// <summary>
        ///     Gets the handle to the underlying object.
        /// </summary>
        private readonly UnsafeStringRadixDictionary<TValue>* _handle;

        /// <summary>
        ///     Initializes a new instance of this class with the specified handle.
        /// </summary>
        /// <param name="handle">The handle to the underlying object.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private NativeStringRadixDictionary(UnsafeStringRadixDictionary<TValue>* handle) => _handle = handle;

        /// <summary>
        ///     Creates a new instance of the class with the specified initial capacity.
        /// </summary>
        /// <param name="capacity">
        ///     The initial number of nodes that the instance can hold, including the root node. Must be non-negative.
        /// </param>
        /// <returns>A native string radix dictionary with the specified initial capacity.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="capacity" /> is negative.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required node storage byte count exceeds the maximum native-sized unsigned integer on a
        ///     32-bit process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required node allocation size exceeds the maximum native-sized signed integer when using
        ///     the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <remarks>
        ///     The requested capacity is clamped to a minimum of 2 and includes the root node.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static NativeStringRadixDictionary<TValue> Create(int capacity)
        {
            var value = UnsafeStringRadixDictionary<TValue>.Create(capacity);
            return new NativeStringRadixDictionary<TValue>(Box.New(ref value));
        }

        /// <summary>
        ///     Gets a value that indicates whether this has been allocated or initialized.
        /// </summary>
        public bool IsCreated => _handle != null;

        /// <summary>
        ///     Gets the number of elements contained in this.
        /// </summary>
        public int Count => _handle->Count;

        /// <summary>
        ///     Gets a value that indicates whether this is empty.
        /// </summary>
        public bool IsEmpty => _handle->IsEmpty;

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
        ///     Thrown when inserting a new key requires a node count greater than <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a node storage byte count greater than the maximum native-sized
        ///     unsigned integer on a 32-bit process using either the .NET 6 or later built-in native allocator or a
        ///     custom native allocator.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a node allocation size greater than the maximum native-sized
        ///     signed integer when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a
        ///     32-bit process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a child-edge index storage size greater than the maximum native-sized
        ///     value.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a combined value and free-index storage size greater than the maximum
        ///     native-sized value.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a label allocation size greater than the maximum native-sized
        ///     signed integer when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a
        ///     32-bit process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires an encoded label size greater than <see cref="int.MaxValue" /> bytes.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a total label storage size greater than <see cref="int.MaxValue" /> bytes.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        public TValue this[ReadOnlySpan<char> key]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Unsafe.AsRef<UnsafeStringRadixDictionary<TValue>>(_handle)[key];
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => Unsafe.AsRef<UnsafeStringRadixDictionary<TValue>>(_handle)[key] = value;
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
        ///     Thrown when inserting a new key requires a node count greater than <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a node storage byte count greater than the maximum native-sized
        ///     unsigned integer on a 32-bit process using either the .NET 6 or later built-in native allocator or a
        ///     custom native allocator.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a node allocation size greater than the maximum native-sized
        ///     signed integer when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a
        ///     32-bit process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a child-edge index storage size greater than the maximum native-sized
        ///     value.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a combined value and free-index storage size greater than the maximum
        ///     native-sized value.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a label allocation size greater than the maximum native-sized
        ///     signed integer when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a
        ///     32-bit process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires an encoded label size greater than <see cref="int.MaxValue" /> bytes.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a total label storage size greater than <see cref="int.MaxValue" /> bytes.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Add(ReadOnlySpan<char> key, TValue value) => _handle->Add(key, value);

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
        ///     Thrown when inserting a new key requires a node count greater than <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a node storage byte count greater than the maximum native-sized
        ///     unsigned integer on a 32-bit process using either the .NET 6 or later built-in native allocator or a
        ///     custom native allocator.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a node allocation size greater than the maximum native-sized
        ///     signed integer when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a
        ///     32-bit process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a child-edge index storage size greater than the maximum native-sized
        ///     value.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a combined value and free-index storage size greater than the maximum
        ///     native-sized value.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a label allocation size greater than the maximum native-sized
        ///     signed integer when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a
        ///     32-bit process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires an encoded label size greater than <see cref="int.MaxValue" /> bytes.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a total label storage size greater than <see cref="int.MaxValue" /> bytes.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryAdd(ReadOnlySpan<char> key, TValue value) => _handle->TryAdd(key, value);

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
        public bool TryGetValue(ReadOnlySpan<char> key, out TValue value) => _handle->TryGetValue(key, out value);

        /// <summary>
        ///     Determines whether this contains the specified key.
        /// </summary>
        /// <param name="key">The key to locate in this.</param>
        /// <returns>
        ///     <see langword="true" /> if this contains an element with
        ///     the specified key; otherwise, <see langword="false" />.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool ContainsKey(ReadOnlySpan<char> key) => _handle->ContainsKey(key);

        /// <summary>
        ///     Removes the value with the specified key from this.
        /// </summary>
        /// <param name="key">The key of the element to remove.</param>
        /// <returns>
        ///     <see langword="true" /> if the element is successfully found and
        ///     removed; otherwise, <see langword="false" />. This method returns
        ///     <see langword="false" /> if <paramref name="key" /> is not found in this.
        /// </returns>
        /// <remarks>
        ///     The value slot is made available for reuse. The key path is retained until <see cref="Clear" />
        ///     or <see cref="TrimExcess" />.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Remove(ReadOnlySpan<char> key) => _handle->Remove(key);

        /// <summary>
        ///     Clears the contents of this.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Clear() => _handle->Clear();

        /// <summary>
        ///     Releases unused storage and discards paths that no longer lead to a live entry.
        /// </summary>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <remarks>
        ///     Adjacent labels along a path are merged when they use the same encoding and the intermediate
        ///     node has no value or other surviving children.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void TrimExcess() => _handle->TrimExcess();

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public bool Equals(NativeStringRadixDictionary<TValue> other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public override bool Equals(object? obj) => obj is NativeStringRadixDictionary<TValue> other && other.Equals(this);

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
        public override string ToString() => SR.Format("NativeStringRadixDictionary<{0}>", SR.GetTypeName(typeof(TValue)));

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(NativeStringRadixDictionary<TValue> left, NativeStringRadixDictionary<TValue> right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(NativeStringRadixDictionary<TValue> left, NativeStringRadixDictionary<TValue> right) => !left.Equals(right);

        /// <summary>
        ///     Performs application-defined tasks associated with
        ///     freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        public void Dispose() => Box.Drop(_handle);
    }
}