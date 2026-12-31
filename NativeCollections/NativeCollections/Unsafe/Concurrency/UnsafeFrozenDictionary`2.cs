using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using static NativeCollections.FrozenDictionaryHelpers;

#pragma warning disable CS9082 // Local is returned by reference but was initialized to a value that cannot be returned by reference.
#pragma warning disable CS9083 // A member is returned by reference but was initialized to a value that cannot be returned by reference.

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Provides an immutable, read-only dictionary optimized for fast lookup and enumeration.
    /// </summary>
    /// <typeparam name="TKey">The type of the keys in the dictionary.</typeparam>
    /// <typeparam name="TValue">The type of the values in the dictionary.</typeparam>
    [StructLayout(LayoutKind.Sequential)]
    [UnsafeCollection(FromType.Standard)]
    public readonly unsafe struct UnsafeFrozenDictionary<TKey, TValue> : IIsCreated, IDisposable, IEquatable<UnsafeFrozenDictionary<TKey, TValue>>, ICountableIterable<KeyValuePair<TKey, TValue>> where TKey : unmanaged, IEquatable<TKey> where TValue : unmanaged
    {
        /// <summary>
        ///     Gets the handle to the underlying object.
        /// </summary>
        private readonly UnsafeFrozenDictionaryHandle<TKey, TValue> _handle;

        /// <summary>
        ///     Gets a read-only reference to the value associated with the specified key.
        /// </summary>
        /// <param name="key">The key of the value to get.</param>
        /// <value>
        ///     The value associated with the specified key. If the specified key is not found, the get operation throws
        ///     a <see cref="KeyNotFoundException" />.
        /// </value>
        /// <exception cref="KeyNotFoundException">
        ///     Thrown when the property is retrieved and <paramref name="key" /> does not exist in the collection.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when the property is retrieved and memory allocation fails while formatting a missing key.
        /// </exception>
        public ref readonly TValue this[TKey key]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                ref readonly var local = ref GetValueRefOrNullRef(key);
                if (!Unsafe.IsNullRef(ref Unsafe.AsRef(in local)))
                    return ref local;

                ThrowHelpers.ThrowKeyNotFoundException(key);
                return ref local;
            }
        }

        /// <summary>
        ///     Gets a value that indicates whether this has been allocated or initialized.
        /// </summary>
        public bool IsCreated => _handle.IsCreated;

        /// <summary>
        ///     Gets a value that indicates whether this is empty.
        /// </summary>
        public bool IsEmpty => Count == 0;

        /// <summary>
        ///     Gets a collection containing the keys in the dictionary.
        /// </summary>
        public ReadOnlySpan<TKey> Keys
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                ref var handle = ref Unsafe.AsRef(in _handle);
                return handle.Keys(ref handle.Value).AsReadOnlySpan();
            }
        }

        /// <summary>
        ///     Gets a collection containing the values in the dictionary.
        /// </summary>
        public ReadOnlySpan<TValue> Values
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                ref var handle = ref Unsafe.AsRef(in _handle);
                return handle.Values(ref handle.Value).AsReadOnlySpan();
            }
        }

        /// <summary>
        ///     Gets the number of elements contained in this.
        /// </summary>
        public int Count
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                ref var handle = ref Unsafe.AsRef(in _handle);
                return handle.Count(ref handle.Value);
            }
        }

        /// <summary>
        ///     Initializes a new instance of this class with the specified handle.
        /// </summary>
        /// <param name="handle">The handle to the underlying object.</param>
        private UnsafeFrozenDictionary(UnsafeFrozenDictionaryHandle<TKey, TValue> handle) => _handle = handle;

        /// <summary>
        ///     Creates a new instance.
        /// </summary>
        /// <param name="source">The dictionary from which to create this.</param>
        /// <returns>A new instance initialized from <paramref name="source" />.</returns>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when <paramref name="source" /> contains more than 10 elements
        ///     and calculating the combined size of the hash codes and buckets overflows a native unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when <paramref name="source" /> contains more than 10 elements,
        ///     <typeparamref name="TKey" /> is none of <see cref="byte" />, <see cref="sbyte" />, <see cref="short" />,
        ///     <see cref="ushort" />, <see cref="int" />, <see cref="uint" />, <see cref="nint" />,
        ///     <see cref="nuint" />, and calculating the size of the temporary distinct-hash-code index overflows a
        ///     native unsigned integer.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="NullReferenceException">Thrown if <paramref name="source" /> is null.</exception>
        /// <remarks>
        ///     The source comparer is not retained. Keys must remain distinct under
        ///     the equality rules of the frozen collection.
        /// </remarks>
        public static UnsafeFrozenDictionary<TKey, TValue> Create([MustBeDistinct] Dictionary<TKey, TValue> source)
        {
            using (var keyValuePairs = NativeArray<KeyValuePair<TKey, TValue>>.Create(source.Count))
            {
                var index = 0;
                foreach (var kvp in source)
                    keyValuePairs[(index = index.WrappingAdd(1)).WrappingSub(1)] = kvp;

                return Create(keyValuePairs.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Creates a new instance.
        /// </summary>
        /// <param name="source">The dictionary from which to create this.</param>
        /// <returns>A new instance initialized from <paramref name="source" />.</returns>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        public static UnsafeFrozenDictionary<TKey, TValue> Create(NativeDictionary<TKey, TValue> source)
        {
            using (var keyValuePairs = NativeArray<KeyValuePair<TKey, TValue>>.Create(source.Count))
            {
                source.CopyTo(keyValuePairs.AsSpan());
                return Create(keyValuePairs.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Creates a new instance.
        /// </summary>
        /// <param name="source">The dictionary from which to create this.</param>
        /// <returns>A new instance initialized from <paramref name="source" />.</returns>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        public static UnsafeFrozenDictionary<TKey, TValue> Create(UnsafeDictionary<TKey, TValue> source)
        {
            using (var keyValuePairs = NativeArray<KeyValuePair<TKey, TValue>>.Create(source.Count))
            {
                source.CopyTo(keyValuePairs.AsSpan());
                return Create(keyValuePairs.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Creates a new instance.
        /// </summary>
        /// <param name="source">The dictionary from which to create this.</param>
        /// <returns>A new instance initialized from <paramref name="source" />.</returns>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        public static UnsafeFrozenDictionary<TKey, TValue> Create(StackallocDictionary<TKey, TValue> source)
        {
            using (var keyValuePairs = NativeArray<KeyValuePair<TKey, TValue>>.Create(source.Count))
            {
                source.CopyTo(keyValuePairs.AsSpan());
                return Create(keyValuePairs.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Creates a new instance.
        /// </summary>
        /// <param name="source">The key-value pairs from which to create this.</param>
        /// <returns>A new instance initialized from <paramref name="source" />.</returns>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when <paramref name="source" /> contains more than 10 elements
        ///     and calculating the combined size of the hash codes and buckets overflows a native unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when <paramref name="source" /> contains more than 10 elements,
        ///     <typeparamref name="TKey" /> is none of <see cref="byte" />, <see cref="sbyte" />, <see cref="short" />,
        ///     <see cref="ushort" />, <see cref="int" />, <see cref="uint" />, <see cref="nint" />,
        ///     <see cref="nuint" />, and calculating the size of the temporary distinct-hash-code index overflows a
        ///     native unsigned integer.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UnsafeFrozenDictionary<TKey, TValue> Create([MustBeDistinct] ReadOnlySpan<KeyValuePair<TKey, TValue>> source) => new(Initialize(source));

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public bool Equals(UnsafeFrozenDictionary<TKey, TValue> other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public override bool Equals(object? obj) => obj is UnsafeFrozenDictionary<TKey, TValue> other && other.Equals(this);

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
        public override string ToString() => SR.Format("UnsafeFrozenDictionary<{0}, {1}>", SR.GetTypeName(typeof(TKey)), SR.GetTypeName(typeof(TValue)));

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(UnsafeFrozenDictionary<TKey, TValue> left, UnsafeFrozenDictionary<TKey, TValue> right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(UnsafeFrozenDictionary<TKey, TValue> left, UnsafeFrozenDictionary<TKey, TValue> right) => !left.Equals(right);

        /// <summary>
        ///     Initializes a new instance of this class.
        /// </summary>
        /// <param name="source">The span of key/value pairs to initialize from.</param>
        /// <returns>A handle to the frozen dictionary that represents <paramref name="source" />.</returns>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when <paramref name="source" /> contains more than 10 elements
        ///     and calculating the combined size of the hash codes and buckets overflows a native unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when <paramref name="source" /> contains more than 10 elements,
        ///     <typeparamref name="TKey" /> is none of <see cref="byte" />, <see cref="sbyte" />, <see cref="short" />,
        ///     <see cref="ushort" />, <see cref="int" />, <see cref="uint" />, <see cref="nint" />,
        ///     <see cref="nuint" />, and calculating the size of the temporary distinct-hash-code index overflows a
        ///     native unsigned integer.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static UnsafeFrozenDictionaryHandle<TKey, TValue> Initialize([MustBeDistinct] ReadOnlySpan<KeyValuePair<TKey, TValue>> source)
        {
            UnsafeFrozenDictionaryHandle<TKey, TValue> handle;
            if (source.IsEmpty)
            {
                handle = GetUnsafeHandle<EmptyFrozenDictionary<TKey, TValue>, TKey, TValue>();
                Unsafe.As<FrozenDictionaryValue, EmptyFrozenDictionary<TKey, TValue>>(ref handle.Value) = default;
                return handle;
            }

            if (source.Length <= 10)
            {
                if (FrozenHelpers.IsKnownComparable<TKey>())
                {
                    handle = GetUnsafeHandle<SmallComparableFrozenDictionary<TKey, TValue>, TKey, TValue>();
                    Unsafe.As<FrozenDictionaryValue, SmallComparableFrozenDictionary<TKey, TValue>>(ref handle.Value) = SmallComparableFrozenDictionary<TKey, TValue>.Create(source);
                    return handle;
                }

                handle = GetUnsafeHandle<SmallFrozenDictionary<TKey, TValue>, TKey, TValue>();
                Unsafe.As<FrozenDictionaryValue, SmallFrozenDictionary<TKey, TValue>>(ref handle.Value) = SmallFrozenDictionary<TKey, TValue>.Create(source);
                return handle;
            }

            if (typeof(TKey) == typeof(int))
            {
                var int32Handle = GetUnsafeHandle<Int32FrozenDictionary<TValue>, int, TValue>();
                handle = Unsafe.As<UnsafeFrozenDictionaryHandle<int, TValue>, UnsafeFrozenDictionaryHandle<TKey, TValue>>(ref int32Handle);
                Unsafe.As<FrozenDictionaryValue, Int32FrozenDictionary<TValue>>(ref handle.Value) = Int32FrozenDictionary<TValue>.Create(MemoryMarshal.Cast<KeyValuePair<TKey, TValue>, KeyValuePair<int, TValue>>(source));
                return handle;
            }

            handle = GetUnsafeHandle<DefaultFrozenDictionary<TKey, TValue>, TKey, TValue>();
            Unsafe.As<FrozenDictionaryValue, DefaultFrozenDictionary<TKey, TValue>>(ref handle.Value) = DefaultFrozenDictionary<TKey, TValue>.Create(source);
            return handle;
        }

        /// <summary>
        ///     Performs application-defined tasks associated with
        ///     freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        public void Dispose()
        {
            ref var handle = ref Unsafe.AsRef(in _handle);
            handle.Dispose(ref handle.Value);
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
        public bool ContainsKey(TKey key) => !Unsafe.IsNullRef(ref Unsafe.AsRef(in GetValueRefOrNullRef(key)));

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
        public bool TryGetValue(TKey key, out TValue value)
        {
            ref var handle = ref Unsafe.AsRef(in _handle);
            ref readonly var reference = ref handle.GetValueRefOrNullRef(ref handle.Value, key);
            if (!Unsafe.IsNullRef(ref Unsafe.AsRef(in reference)))
            {
                value = reference;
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
        ///     The ref null can be detected using <see cref="Unsafe.IsNullRef" />.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref readonly TValue GetValueRefOrNullRef(TKey key)
        {
            ref var handle = ref Unsafe.AsRef(in _handle);
            return ref handle.GetValueRefOrNullRef(ref handle.Value, key);
        }

        /// <summary>
        ///     Gets either a ref to a <typeparamref name="TValue" />
        ///     in this or a ref null if it does not exist in this.
        /// </summary>
        /// <param name="key">The key used for lookup.</param>
        /// <param name="exists">Whether or not the given key already existed in this.</param>
        /// <returns>A reference to the value if the key is found; otherwise, a null reference.</returns>
        /// <remarks>
        ///     The ref null can be detected using <see cref="Unsafe.IsNullRef" />.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref readonly TValue GetValueRefOrNullRef(TKey key, out bool exists)
        {
            ref var handle = ref Unsafe.AsRef(in _handle);
            ref readonly var reference = ref handle.GetValueRefOrNullRef(ref handle.Value, key);
            exists = !Unsafe.IsNullRef(ref Unsafe.AsRef(in reference));
            return ref reference;
        }

        /// <summary>
        ///     Returns an enumerator that iterates through the collection.
        /// </summary>
        /// <returns>An enumerator that iterates through the collection.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public NativeFrozenDictionary<TKey, TValue>.Enumerator GetEnumerator()
        {
            ref var handle = ref Unsafe.AsRef(in _handle);
            return handle.GetEnumerator(ref handle.Value);
        }
    }
}