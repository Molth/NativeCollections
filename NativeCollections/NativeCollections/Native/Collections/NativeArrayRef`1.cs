using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Represents a reference to a managed array held by a <see cref="GCHandle" />.
    ///     Overloads without a handle type keep the array alive without pinning it.
    ///     A weak handle allows the array to be collected while the handle is still allocated.
    /// </summary>
    /// <typeparam name="T">The element type of the managed array.</typeparam>
    [StructLayout(LayoutKind.Sequential)]
    [NativeCollection(FromType.None)]
    public readonly struct NativeArrayRef<T> : IIsCreated, IDisposable, IEquatable<NativeArrayRef<T>>, ICountableIterable<T>
    {
        /// <summary>
        ///     Gets the handle to the underlying object.
        /// </summary>
        private readonly GCHandle _handle;

        /// <summary>
        ///     Gets the total number of elements the internal data structure can hold.
        /// </summary>
        private readonly int _length;

        /// <summary>
        ///     Initializes a new instance of this class with the specified handle.
        /// </summary>
        /// <param name="handle">The handle to the underlying object.</param>
        /// <param name="length">The total number of elements the internal data structure can hold.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private NativeArrayRef(GCHandle handle, int length)
        {
            _handle = handle;
            _length = length;
        }

        /// <summary>
        ///     Creates a managed array reference with the specified length and a normal <see cref="GCHandle" />.
        /// </summary>
        /// <param name="length">
        ///     The number of elements in the array. Must be non-negative.
        /// </param>
        /// <returns>A newly allocated managed array reference.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="length" /> is negative.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static NativeArrayRef<T> Create(int length)
        {
            ThrowHelpers.ThrowIfNegative(length, ExceptionArgument.length);
            return new NativeArrayRef<T>(GCHandle.Alloc(new T[length], GCHandleType.Normal), length);
        }

        /// <summary>
        ///     Creates a managed array reference with the specified length and handle type.
        /// </summary>
        /// <param name="length">
        ///     The number of elements in the array. Must be non-negative.
        /// </param>
        /// <param name="type">The type of GCHandle to use.</param>
        /// <returns>A newly allocated managed array reference.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="length" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="type" /> is not a valid <see cref="GCHandleType" /> value.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when <paramref name="type" /> is <see cref="GCHandleType.Pinned" /> and the object cannot be pinned.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <remarks>
        ///     With a weak handle, the new array can be collected before the first access to
        ///     <see cref="Buffer" />. Use <see cref="GCHandleType.Normal" /> to keep it alive
        ///     or <see cref="GCHandleType.Pinned" /> to also keep its address stable.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static NativeArrayRef<T> Create(int length, GCHandleType type)
        {
            ThrowHelpers.ThrowIfNegative(length, ExceptionArgument.length);
            return new NativeArrayRef<T>(GCHandle.Alloc(new T[length], type), length);
        }

        /// <summary>
        ///     Wraps an external managed array using a new normal <see cref="GCHandle" />.
        /// </summary>
        /// <param name="buffer">The managed array to wrap.</param>
        /// <returns>A native array reference that owns the created GC handle and wraps <paramref name="buffer" />.</returns>
        /// <exception cref="ArgumentNullException">
        ///     Thrown when <paramref name="buffer" /> is <see langword="null" />.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static NativeArrayRef<T> CreateAndFrom(T[] buffer)
        {
            ThrowHelpers.ThrowIfNull(buffer, ExceptionArgument.buffer);
            return new NativeArrayRef<T>(GCHandle.Alloc(buffer, GCHandleType.Normal), buffer.Length);
        }

        /// <summary>
        ///     Wraps an external managed array using a new GC handle of the specified type.
        /// </summary>
        /// <param name="buffer">The managed array to wrap.</param>
        /// <param name="type">The type of GCHandle to use.</param>
        /// <returns>A native array reference that owns the created GC handle and wraps <paramref name="buffer" />.</returns>
        /// <exception cref="ArgumentNullException">
        ///     Thrown when <paramref name="buffer" /> is <see langword="null" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when <paramref name="type" /> is <see cref="GCHandleType.Pinned" /> and the object cannot be pinned.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="type" /> is not a valid <see cref="GCHandleType" /> value.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <remarks>
        ///     When using a weak handle, keep a strong reference to <paramref name="buffer" />
        ///     for as long as the array is needed.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static NativeArrayRef<T> CreateAndFrom(T[] buffer, GCHandleType type)
        {
            ThrowHelpers.ThrowIfNull(buffer, ExceptionArgument.buffer);
            return new NativeArrayRef<T>(GCHandle.Alloc(buffer, type), buffer.Length);
        }

        /// <summary>
        ///     Gets a value indicating whether the GC handle is allocated.
        ///     A weak handle can remain allocated after the array has been collected.
        /// </summary>
        public bool IsCreated => _handle.IsAllocated;

        /// <summary>
        ///     Gets a value that indicates whether this is empty.
        /// </summary>
        public bool IsEmpty => _length == 0;

        /// <summary>
        ///     Gets a reference to the element at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index of the element to access.</param>
        /// <exception cref="IndexOutOfRangeException">
        ///     Thrown when the underlying array is not <see langword="null" /> and <paramref name="index" /> is negative.
        /// </exception>
        /// <exception cref="IndexOutOfRangeException">
        ///     Thrown when the underlying array is not <see langword="null" /> and <paramref name="index" /> is
        ///     greater than or equal to the array length.
        /// </exception>
        /// <exception cref="NullReferenceException">
        ///     Thrown when the array has been collected through a weak handle.
        /// </exception>
        /// <exception cref="ArrayTypeMismatchException">
        ///     Thrown when the underlying array has been covariantly converted and its runtime element type is not
        ///     <typeparamref name="T" />.
        /// </exception>
        public ref T this[int index]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => ref Buffer[index];
        }

        /// <summary>
        ///     Gets the target array. A weak handle can return <see langword="null" />
        ///     after the array has been collected.
        /// </summary>
        public T[] Buffer
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (T[])_handle.Target!;
        }

        /// <summary>
        ///     Gets the total number of elements in all the dimensions of the instance.
        /// </summary>
        public int Length => _length;

        /// <summary>
        ///     Gets the number of elements contained in this.
        /// </summary>
        public int Count => _length;

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public bool Equals(NativeArrayRef<T> other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public override bool Equals(object? obj) => obj is NativeArrayRef<T> other && other.Equals(this);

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
        public override string ToString() => SR.Format("NativeArrayRef<{0}>", SR.GetTypeName(typeof(T)));

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(NativeArrayRef<T> left, NativeArrayRef<T> right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(NativeArrayRef<T> left, NativeArrayRef<T> right) => !left.Equals(right);

        /// <summary>
        ///     Performs application-defined tasks associated with
        ///     freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        public void Dispose()
        {
            var handle = _handle;
            if (!handle.IsAllocated)
                return;

            handle.Free();
        }

        /// <summary>
        ///     Returns an enumerator that iterates through the collection.
        /// </summary>
        /// <returns>An enumerator that iterates through the collection.</returns>
        public Enumerator GetEnumerator() => Enumerator.From(Buffer);

        /// <summary>
        ///     Supports a simple iteration over a generic collection.
        /// </summary>
        [IsReferenceOrContainsReferences]
        [StructLayout(LayoutKind.Sequential)]
        public struct Enumerator : IRefIterator<T>
        {
            /// <summary>
            ///     Gets the handle to the underlying object.
            /// </summary>
            private readonly T[] _handle;

            /// <summary>
            ///     The current index.
            /// </summary>
            private int _index;

            /// <summary>
            ///     Initializes a new instance of this class.
            /// </summary>
            /// <param name="handle">The handle to the underlying object.</param>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private Enumerator(T[] handle)
            {
                _handle = handle;
                _index = -1;
            }

            /// <summary>
            ///     Creates a new instance of this class.
            /// </summary>
            /// <param name="handle">The handle to the underlying object.</param>
            /// <returns>A new instance of this class.</returns>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal static Enumerator From(T[] handle) => new(handle);

            /// <summary>
            ///     Advances the enumerator to the next element of the collection.
            /// </summary>
            /// <returns>
            ///     <see langword="true" /> if the enumerator was successfully advanced to the next element;
            ///     <see langword="false" /> if the enumerator has passed the end of the collection.
            /// </returns>
            /// <exception cref="NullReferenceException">
            ///     Thrown when the array had already been collected through a weak handle when the enumerator was created.
            /// </exception>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool MoveNext()
            {
                var index = _index.WrappingAdd(1);
                if (index < _handle.Length)
                {
                    _index = index;
                    return true;
                }

                return false;
            }

            /// <summary>
            ///     Sets the enumerator to its initial position, which is before the first element in the collection.
            /// </summary>
            public void Reset() => _index = -1;

            /// <summary>
            ///     Gets the element in the collection at the current position of the enumerator.
            /// </summary>
            /// <value>The element in the collection at the current position of the enumerator.</value>
            /// <exception cref="IndexOutOfRangeException">
            ///     Thrown when the underlying array is not <see langword="null" /> and the enumerator is positioned
            ///     before the first element.
            /// </exception>
            /// <exception cref="NullReferenceException">
            ///     Thrown when the array had already been collected through a weak handle when the enumerator was created.
            /// </exception>
            /// <exception cref="ArrayTypeMismatchException">
            ///     Thrown when the underlying array has been covariantly converted and its runtime element type is not
            ///     <typeparamref name="T" />.
            /// </exception>
            public readonly ref T Current
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                get => ref _handle[_index];
            }
        }
    }
}