using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Represents a fixed-size circular buffer that supports insertion and
    ///     removal from both ends. When full, enqueuing at either end overwrites the element at the opposite end.
    /// </summary>
    /// <typeparam name="T">The type of elements in the ring buffer.</typeparam>
    [StructLayout(LayoutKind.Sequential)]
    [NativeCollection(FromType.None)]
    [BindingType(typeof(UnsafeRingBuffer<>))]
    public readonly unsafe struct NativeRingBuffer<T> : IIsCreated, IDisposable, IEquatable<NativeRingBuffer<T>>, ICountableIterable<T> where T : unmanaged
    {
        /// <summary>
        ///     Gets the handle to the underlying object.
        /// </summary>
        private readonly UnsafeRingBuffer<T>* _handle;

        /// <summary>
        ///     Initializes a new instance of this class with the specified handle.
        /// </summary>
        /// <param name="handle">The handle to the underlying object.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private NativeRingBuffer(UnsafeRingBuffer<T>* handle) => _handle = handle;

        /// <summary>
        ///     Creates a new instance of the class with the specified initial capacity.
        /// </summary>
        /// <param name="capacity">
        ///     The initial number of elements that the instance can hold. Must be non-negative.
        /// </param>
        /// <returns>A newly allocated ring buffer.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="capacity" /> is negative.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when the required byte count for the elements exceeds the maximum native-sized unsigned
        ///     integer.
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
        /// <remarks>
        ///     The requested capacity is clamped to a minimum of 2; read <see cref="Capacity" /> for the effective value.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static NativeRingBuffer<T> Create(int capacity)
        {
            var value = UnsafeRingBuffer<T>.Create(capacity);
            return new NativeRingBuffer<T>(Box.New(ref value));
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
        ///     Gets a value that indicates whether this is full.
        /// </summary>
        /// <value><see langword="true" /> if this is full; otherwise, <see langword="false" />.</value>
        public bool IsFull => _handle->IsFull;

        /// <summary>
        ///     Gets the number of elements contained in this.
        /// </summary>
        public int Count => _handle->Count;

        /// <summary>
        ///     Gets the total number of elements the internal data structure can hold.
        /// </summary>
        public int Capacity => _handle->Capacity;

        /// <summary>
        ///     Gets a reference to the element at the specified index.
        /// </summary>
        /// <param name="index">
        ///     The zero-based index of the element to access, where index <c>0</c> refers
        ///     to the head element.
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is greater than or equal to <see cref="Count" />.
        /// </exception>
        public ref T this[int index]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => ref Unsafe.AsRef<UnsafeRingBuffer<T>>(_handle)[index];
        }

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public bool Equals(NativeRingBuffer<T> other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public override bool Equals(object? obj) => obj is NativeRingBuffer<T> other && other.Equals(this);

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
        public override string ToString() => SR.Format("NativeRingBuffer<{0}>", SR.GetTypeName(typeof(T)));

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(NativeRingBuffer<T> left, NativeRingBuffer<T> right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(NativeRingBuffer<T> left, NativeRingBuffer<T> right) => !left.Equals(right);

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
        ///     Adds an item to the head of the ring buffer. If the buffer
        ///     is full, the element at the tail end is overwritten.
        /// </summary>
        /// <param name="item">The item to add.</param>
        /// <returns>
        ///     An <see cref="InsertResult" /> value indicating whether the item was
        ///     added as <see cref="InsertResult.Success" />, or <see cref="InsertResult.Overwritten" />
        ///     if an existing element was overwritten.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public InsertResult EnqueueHead(T item) => _handle->EnqueueHead(item);

        /// <summary>
        ///     Adds an item to the head of the ring buffer. If the buffer is full, the
        ///     element at the tail end is overwritten and returned via <paramref name="overwritten" />.
        /// </summary>
        /// <param name="item">The item to add.</param>
        /// <param name="overwritten">
        ///     When this method returns, contains the element that was overwritten if the
        ///     buffer was full; otherwise, the default value of <typeparamref name="T" />.
        /// </param>
        /// <returns>
        ///     An <see cref="InsertResult" /> value indicating whether the item was
        ///     added as <see cref="InsertResult.Success" />, or <see cref="InsertResult.Overwritten" />
        ///     if an existing element was overwritten.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public InsertResult EnqueueHead(T item, out T overwritten) => _handle->EnqueueHead(item, out overwritten);

        /// <summary>
        ///     Attempts to add an item to the head of the ring buffer.
        /// </summary>
        /// <param name="item">The item to add.</param>
        /// <returns>
        ///     <see langword="true" /> if the item was successfully added to the ring buffer;
        ///     <see langword="false" /> if the ring buffer is already full and the item could not be enqueued.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryEnqueueHead(T item) => _handle->TryEnqueueHead(item);

        /// <summary>
        ///     Adds an item to the tail of the ring buffer. If the buffer
        ///     is full, the element at the head is overwritten.
        /// </summary>
        /// <param name="item">The item to add.</param>
        /// <returns>
        ///     An <see cref="InsertResult" /> value indicating whether the item was
        ///     added as <see cref="InsertResult.Success" />, or <see cref="InsertResult.Overwritten" />
        ///     if an existing element was overwritten.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public InsertResult EnqueueTail(T item) => _handle->EnqueueTail(item);

        /// <summary>
        ///     Adds an item to the tail of the ring buffer. If the buffer is full, the
        ///     element at the head is overwritten and returned via <paramref name="overwritten" />.
        /// </summary>
        /// <param name="item">The item to add.</param>
        /// <param name="overwritten">
        ///     When this method returns, contains the element that was overwritten if the
        ///     buffer was full; otherwise, the default value of <typeparamref name="T" />.
        /// </param>
        /// <returns>
        ///     An <see cref="InsertResult" /> value indicating whether the item was
        ///     added as <see cref="InsertResult.Success" />, or <see cref="InsertResult.Overwritten" />
        ///     if an existing element was overwritten.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public InsertResult EnqueueTail(T item, out T overwritten) => _handle->EnqueueTail(item, out overwritten);

        /// <summary>
        ///     Attempts to add an item to the tail of the ring buffer.
        /// </summary>
        /// <param name="item">The item to add.</param>
        /// <returns>
        ///     <see langword="true" /> if the item was successfully added to the ring buffer;
        ///     <see langword="false" /> if the ring buffer is already full and the item could not be enqueued.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryEnqueueTail(T item) => _handle->TryEnqueueTail(item);

        /// <summary>
        ///     Removes the item at the beginning of this, and copies it to the <paramref name="result" /> parameter.
        /// </summary>
        /// <param name="result">The removed item.</param>
        /// <returns>
        ///     <see langword="true" /> if the item is successfully
        ///     removed; <see langword="false" /> if this is empty.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryDequeueHead(out T result) => _handle->TryDequeueHead(out result);

        /// <summary>
        ///     Removes the item at the end of this, and copies it to the <paramref name="result" /> parameter.
        /// </summary>
        /// <param name="result">The removed item.</param>
        /// <returns>
        ///     <see langword="true" /> if the item is successfully
        ///     removed; <see langword="false" /> if this is empty.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryDequeueTail(out T result) => _handle->TryDequeueTail(out result);

        /// <summary>
        ///     Returns a value that indicates whether there is an item at the beginning of this, and if one is
        ///     present, copies it to the <paramref name="result" /> parameter. The item is not removed from this.
        /// </summary>
        /// <param name="result">
        ///     If present, the item at the beginning of this;
        ///     otherwise, the default value of <typeparamref name="T" />.
        /// </param>
        /// <returns>
        ///     <see langword="true" /> if there is an item at the
        ///     beginning of this; <see langword="false" /> if this is empty.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryPeekHead(out T result) => _handle->TryPeekHead(out result);

        /// <summary>
        ///     Returns a value that indicates whether there is an item at the end of this, and if one is
        ///     present, copies it to the <paramref name="result" /> parameter. The item is not removed from this.
        /// </summary>
        /// <param name="result">
        ///     If present, the item at the end of this; otherwise, the default value of <typeparamref name="T" />.
        /// </param>
        /// <returns>
        ///     <see langword="true" /> if there is an item at the
        ///     end of this; <see langword="false" /> if this is empty.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryPeekTail(out T result) => _handle->TryPeekTail(out result);

        /// <summary>
        ///     Copies up to the specified number of elements from this. The actual number of copied elements is
        ///     limited by the span's length, the specified count, and the current number of elements in this.
        /// </summary>
        /// <param name="buffer">The destination span to which elements are copied.</param>
        /// <param name="count">The maximum number of elements to copy. Must be non-negative.</param>
        /// <returns>The actual number of elements copied from this.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="count" /> is negative.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int CopyTo([MustNotSelfAlias] Span<T> buffer, int count) => _handle->CopyTo(buffer, count);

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
        public int CopyTo([MustNotSelfAlias] Span<byte> buffer, int count) => _handle->CopyTo(buffer, count);

        /// <summary>
        ///     Copies all elements from this into a destination span. The span must
        ///     have a length at least equal to the current number of elements in this.
        /// </summary>
        /// <param name="buffer">The destination span to which all elements are copied.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="buffer" /> has insufficient length to hold all the elements of this.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void CopyTo([MustNotSelfAlias] Span<T> buffer) => _handle->CopyTo(buffer);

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
        public UnsafeRingBuffer<T>.Enumerator GetEnumerator() => _handle->GetEnumerator();
    }
}