using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Represents a set of ordinal UTF-16 keys stored in a compressed radix tree.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    [NativeCollection(FromType.None)]
    [BindingType(typeof(UnsafeStringRadixHashSet))]
    public readonly unsafe struct NativeStringRadixHashSet : IIsCreated, IDisposable, IEquatable<NativeStringRadixHashSet>
    {
        /// <summary>
        ///     Gets the handle to the underlying object.
        /// </summary>
        private readonly UnsafeStringRadixHashSet* _handle;

        /// <summary>
        ///     Initializes a new instance of this class with the specified handle.
        /// </summary>
        /// <param name="handle">The handle to the underlying object.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private NativeStringRadixHashSet(UnsafeStringRadixHashSet* handle) => _handle = handle;

        /// <summary>
        ///     Creates a new instance of the class with the specified initial capacity.
        /// </summary>
        /// <param name="capacity">
        ///     The initial number of nodes that the instance can hold, including the root node. Must be non-negative.
        /// </param>
        /// <returns>A native string radix hash set with the specified initial capacity.</returns>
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
        public static NativeStringRadixHashSet Create(int capacity)
        {
            var value = UnsafeStringRadixHashSet.Create(capacity);
            return new NativeStringRadixHashSet(Box.New(ref value));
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
        ///     Adds the specified key to this set.
        /// </summary>
        /// <param name="key">The key to add.</param>
        /// <returns><see langword="true" /> if the key was added; otherwise, <see langword="false" />.</returns>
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
        public bool Add(ReadOnlySpan<char> key) => _handle->Add(key);

        /// <summary>
        ///     Determines whether this set contains the specified key.
        /// </summary>
        /// <param name="key">The key to locate.</param>
        /// <returns><see langword="true" /> if the set contains the key; otherwise, <see langword="false" />.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Contains(ReadOnlySpan<char> key) => _handle->Contains(key);

        /// <summary>
        ///     Removes the specified key from this set.
        /// </summary>
        /// <param name="key">The key to remove.</param>
        /// <returns><see langword="true" /> if the key was removed; otherwise, <see langword="false" />.</returns>
        /// <remarks>
        ///     The key path is retained until <see cref="Clear" /> or <see cref="TrimExcess" />.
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
        ///     node represents no key and has no other surviving children.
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
        public bool Equals(NativeStringRadixHashSet other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public override bool Equals(object? obj) => obj is NativeStringRadixHashSet other && other.Equals(this);

        /// <summary>
        ///     Returns the hash code for this instance.
        /// </summary>
        /// <returns>The hash code for this instance.</returns>
        public override int GetHashCode() => NativeHashCode.GetHashCode(this);

        /// <summary>
        ///     Returns the string representation of this instance.
        /// </summary>
        /// <returns>The string representation of this instance.</returns>
        public override string ToString() => "NativeStringRadixHashSet";

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(NativeStringRadixHashSet left, NativeStringRadixHashSet right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(NativeStringRadixHashSet left, NativeStringRadixHashSet right) => !left.Equals(right);

        /// <summary>
        ///     Performs application-defined tasks associated with
        ///     freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        public void Dispose() => Box.Drop(_handle);
    }
}