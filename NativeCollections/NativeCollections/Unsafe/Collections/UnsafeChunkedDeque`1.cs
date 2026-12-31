using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Represents a double-ended collection of objects that supports insertion and removal from both ends.
    /// </summary>
    /// <typeparam name="T">The type of elements in the chunked deque.</typeparam>
    [StructLayout(LayoutKind.Sequential)]
    [UnsafeCollection(FromType.None)]
    public unsafe struct UnsafeChunkedDeque<T> : IIsCreated, IDisposable, IEquatable<UnsafeChunkedDeque<T>>, ICountableIterable<T> where T : unmanaged
    {
        /// <summary>
        ///     Pointer to the first chunk.
        /// </summary>
        private MemoryChunk* _head;

        /// <summary>
        ///     Pointer to the last chunk.
        /// </summary>
        private MemoryChunk* _tail;

        /// <summary>
        ///     Head of the free list of chunks available for reuse.
        /// </summary>
        private MemoryChunk* _freeList;

        /// <summary>
        ///     Gets the number of active chunks, excluding free chunks.
        /// </summary>
        private int _chunks;

        /// <summary>
        ///     Gets the number of chunks that are currently free and available for reuse.
        /// </summary>
        private int _freeChunks;

        /// <summary>
        ///     Gets the maximum number of free chunks that can be retained before excess chunks are freed.
        /// </summary>
        private readonly int _maxFreeChunks;

        /// <summary>
        ///     The number of elements each chunk can hold.
        /// </summary>
        private readonly int _size;

        /// <summary>
        ///     Current read position offset within the head chunk.
        /// </summary>
        private int _readOffset;

        /// <summary>
        ///     Current write position offset within the tail chunk.
        /// </summary>
        private int _writeOffset;

        /// <summary>
        ///     Gets the number of elements.
        /// </summary>
        private int _count;

        /// <summary>
        ///     Used to keep the enumerator synchronized with the collection.
        /// </summary>
        private int _version;

        /// <summary>
        ///     Initializes a new instance of this class with the specified state.
        /// </summary>
        /// <param name="head">Pointer to the first chunk.</param>
        /// <param name="maxFreeChunks">
        ///     The maximum number of free chunks that can be retained before excess chunks are freed.
        /// </param>
        /// <param name="size">The number of elements each chunk can hold.</param>
        private UnsafeChunkedDeque(MemoryChunk* head, int maxFreeChunks, int size)
        {
            _head = head;
            _tail = head;
            _freeList = null;
            _chunks = 1;
            _freeChunks = 0;
            _maxFreeChunks = maxFreeChunks;
            _size = size;
            _readOffset = 0;
            _writeOffset = 0;
            _count = 0;
            _version = 0;
        }

        /// <summary>
        ///     Creates a chunked deque with the specified chunk size and free-list limit.
        /// </summary>
        /// <param name="size">The number of elements each chunk can hold. Must be greater than zero.</param>
        /// <param name="maxFreeChunks">The maximum number of free chunks to retain. Must be non-negative.</param>
        /// <returns>A newly allocated chunked deque.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="size" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="size" /> is zero.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="maxFreeChunks" /> is negative.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when calculating the size of a chunk header and its elements overflows a native unsigned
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
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UnsafeChunkedDeque<T> Create(int size, int maxFreeChunks)
        {
            ThrowHelpers.ThrowIfNegativeOrZero(size, ExceptionArgument.size);
            ThrowHelpers.ThrowIfNegative(maxFreeChunks, ExceptionArgument.maxFreeChunks);
            var chunk = CreateChunk(size);
            return new UnsafeChunkedDeque<T>(chunk, maxFreeChunks, size);
        }

        /// <summary>
        ///     Gets a value that indicates whether this has been allocated or initialized.
        /// </summary>
        public readonly bool IsCreated => _head != null;

        /// <summary>
        ///     Gets a value that indicates whether this is empty.
        /// </summary>
        public readonly bool IsEmpty => _count == 0;

        /// <summary>
        ///     Gets the number of active chunks, excluding free chunks.
        /// </summary>
        public readonly int Chunks => _chunks;

        /// <summary>
        ///     Gets the number of chunks that are currently free and available for reuse.
        /// </summary>
        public readonly int FreeChunks => _freeChunks;

        /// <summary>
        ///     Gets the maximum number of free chunks that can be retained before excess chunks are freed.
        /// </summary>
        public readonly int MaxFreeChunks => _maxFreeChunks;

        /// <summary>
        ///     Gets the number of elements each chunk can hold.
        /// </summary>
        public readonly int Size => _size;

        /// <summary>
        ///     Gets the number of elements contained in this.
        /// </summary>
        public readonly int Count => _count;

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public readonly bool Equals(UnsafeChunkedDeque<T> other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public readonly override bool Equals(object? obj) => obj is UnsafeChunkedDeque<T> other && other.Equals(this);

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
        public readonly override string ToString() => SR.Format("UnsafeChunkedDeque<{0}>", SR.GetTypeName(typeof(T)));

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(UnsafeChunkedDeque<T> left, UnsafeChunkedDeque<T> right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(UnsafeChunkedDeque<T> left, UnsafeChunkedDeque<T> right) => !left.Equals(right);

        /// <summary>
        ///     Performs application-defined tasks associated with
        ///     freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        public void Dispose()
        {
            var node = _head;
            while (_chunks > 0)
            {
                _chunks = _chunks.WrappingSub(1);
                var temp = node;
                node = node->Next;
                NativeMemoryAllocator.AlignedFree(temp);
            }

            node = _freeList;
            while (_freeChunks > 0)
            {
                _freeChunks = _freeChunks.WrappingSub(1);
                var temp = node;
                node = node->Next;
                NativeMemoryAllocator.AlignedFree(temp);
            }
        }

        /// <summary>
        ///     Clears the contents of this.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Clear()
        {
            if (_chunks != 1)
            {
                _freeChunks = _freeChunks.WrappingAdd(_chunks.WrappingSub(1));
                _chunks = 1;
                var chunk = _head->Next;
                _tail->Next = _freeList;
                _freeList = chunk;
                TrimExcess(_maxFreeChunks);
                _tail = _head;
            }

            _readOffset = 0;
            _writeOffset = 0;
            _count = 0;
            _version = _version.WrappingAdd(1);
        }

        /// <summary>
        ///     Adds an item to the head of the deque.
        /// </summary>
        /// <param name="item">The item to add to the head of the deque.</param>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void EnqueueHead(T item)
        {
            if (_readOffset == 0)
            {
                _readOffset = _size;
                if (_count != 0)
                {
                    MemoryChunk* chunk;
                    if (_freeChunks == 0)
                    {
                        chunk = CreateChunk(_size);
                    }
                    else
                    {
                        chunk = _freeList;
                        _freeList = chunk->Next;
                        _freeChunks = _freeChunks.WrappingSub(1);
                    }

                    chunk->Next = _head;
                    _head->Previous = chunk;
                    _head = chunk;
                    _chunks = _chunks.WrappingAdd(1);
                }
                else
                {
                    _writeOffset = _size;
                }
            }

            _count = _count.WrappingAdd(1);
            Unsafe.Add(ref Unsafe.AsRef<T>(_head->Buffer), Isize.FromI32Unchecked(_readOffset = _readOffset.WrappingSub(1))) = item;
            _version = _version.WrappingAdd(1);
        }

        /// <summary>
        ///     Adds an item to the tail of the deque.
        /// </summary>
        /// <param name="item">The item to add to the tail of the deque.</param>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void EnqueueTail(T item)
        {
            if (_writeOffset == _size)
            {
                _writeOffset = 0;
                MemoryChunk* chunk;
                if (_freeChunks == 0)
                {
                    chunk = CreateChunk(_size);
                }
                else
                {
                    chunk = _freeList;
                    _freeList = chunk->Next;
                    _freeChunks = _freeChunks.WrappingSub(1);
                }

                chunk->Previous = _tail;
                _tail->Next = chunk;
                _tail = chunk;
                _chunks = _chunks.WrappingAdd(1);
            }

            _count = _count.WrappingAdd(1);
            Unsafe.Add(ref Unsafe.AsRef<T>(_tail->Buffer), Isize.FromI32Unchecked((_writeOffset = _writeOffset.WrappingAdd(1)).WrappingSub(1))) = item;
            _version = _version.WrappingAdd(1);
        }

        /// <summary>
        ///     Removes the item at the beginning of this, and copies it to the <paramref name="result" /> parameter.
        /// </summary>
        /// <param name="result">The removed item.</param>
        /// <returns>
        ///     <see langword="true" /> if the item is successfully
        ///     removed; <see langword="false" /> if this is empty.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryDequeueHead(out T result)
        {
            if (_count == 0)
            {
                result = default;
                return false;
            }

            _count = _count.WrappingSub(1);
            result = Unsafe.Add(ref Unsafe.AsRef<T>(_head->Buffer), Isize.FromI32Unchecked((_readOffset = _readOffset.WrappingAdd(1)).WrappingSub(1)));
            if (_readOffset == _size)
            {
                _readOffset = 0;
                if (_chunks != 1)
                {
                    var chunk = _head;
                    _head = chunk->Next;
                    if (_freeChunks == _maxFreeChunks)
                    {
                        NativeMemoryAllocator.AlignedFree(chunk);
                    }
                    else
                    {
                        chunk->Next = _freeList;
                        _freeList = chunk;
                        _freeChunks = _freeChunks.WrappingAdd(1);
                    }

                    _chunks = _chunks.WrappingSub(1);
                }
                else
                {
                    _writeOffset = 0;
                }
            }

            _version = _version.WrappingAdd(1);
            return true;
        }

        /// <summary>
        ///     Removes the item at the end of this, and copies it to the <paramref name="result" /> parameter.
        /// </summary>
        /// <param name="result">The removed item.</param>
        /// <returns>
        ///     <see langword="true" /> if the item is successfully
        ///     removed; <see langword="false" /> if this is empty.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryDequeueTail(out T result)
        {
            if (_count == 0)
            {
                result = default;
                return false;
            }

            _count = _count.WrappingSub(1);
            result = Unsafe.Add(ref Unsafe.AsRef<T>(_tail->Buffer), Isize.FromI32Unchecked(_writeOffset = _writeOffset.WrappingSub(1)));
            if (_writeOffset == 0 && _chunks != 1)
            {
                _writeOffset = _size;
                var chunk = _tail;
                _tail = chunk->Previous;
                if (_freeChunks == _maxFreeChunks)
                {
                    NativeMemoryAllocator.AlignedFree(chunk);
                }
                else
                {
                    chunk->Next = _freeList;
                    _freeList = chunk;
                    _freeChunks = _freeChunks.WrappingAdd(1);
                }

                _chunks = _chunks.WrappingSub(1);
            }

            _version = _version.WrappingAdd(1);
            return true;
        }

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
        public bool TryPeekHead(out T result)
        {
            if (_count == 0)
            {
                result = default;
                return false;
            }

            result = Unsafe.Add(ref Unsafe.AsRef<T>(_head->Buffer), Isize.FromI32Unchecked(_readOffset));
            return true;
        }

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
        public bool TryPeekTail(out T result)
        {
            if (_count == 0)
            {
                result = default;
                return false;
            }

            result = Unsafe.Add(ref Unsafe.AsRef<T>(_tail->Buffer), Isize.FromI32Unchecked(_writeOffset.WrappingSub(1)));
            return true;
        }

        /// <summary>
        ///     Ensures that this retains at least the specified number of free chunks, up to the configured maximum.
        /// </summary>
        /// <param name="capacity">The minimum number of free chunks to retain.</param>
        /// <returns>The number of free chunks retained by this.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="capacity" /> is negative.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int EnsureCapacity(int capacity)
        {
            ThrowHelpers.ThrowIfNegative(capacity, ExceptionArgument.capacity);
            capacity = Math.Min(capacity, _maxFreeChunks);
            while (_freeChunks < capacity)
            {
                _freeChunks = _freeChunks.WrappingAdd(1);
                var chunk = CreateChunk(_size);
                chunk->Next = _freeList;
                _freeList = chunk;
            }

            return _freeChunks;
        }

        /// <summary>
        ///     Releases all free chunks from this.
        /// </summary>
        /// <returns>The number of free chunks retained.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int TrimExcess()
        {
            var node = _freeList;
            while (_freeChunks > 0)
            {
                _freeChunks = _freeChunks.WrappingSub(1);
                var temp = node;
                node = node->Next;
                NativeMemoryAllocator.AlignedFree(temp);
            }

            _freeList = node;
            return 0;
        }

        /// <summary>
        ///     Trims the retained free-chunk capacity of this to the specified number of chunks.
        /// </summary>
        /// <param name="capacity">The maximum number of free chunks to retain.</param>
        /// <returns>The number of free chunks retained.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="capacity" /> is negative.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int TrimExcess(int capacity)
        {
            ThrowHelpers.ThrowIfNegative(capacity, ExceptionArgument.capacity);
            var node = _freeList;
            while (_freeChunks > capacity)
            {
                _freeChunks = _freeChunks.WrappingSub(1);
                var temp = node;
                node = node->Next;
                NativeMemoryAllocator.AlignedFree(temp);
            }

            _freeList = node;
            return _freeChunks;
        }

        /// <summary>
        ///     Copies up to the specified number of elements from this. The actual number of copied elements is
        ///     limited by the span's length, the specified count, and the current number of elements in this.
        /// </summary>
        /// <param name="buffer">The destination span to which elements are copied.</param>
        /// <param name="count">The maximum number of elements to copy. Must be non-negative.</param>
        /// <returns>The actual number of elements copied from this.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="count" /> is negative.</exception>
        public readonly int CopyTo([MustNotSelfAlias] Span<T> buffer, int count)
        {
            ThrowHelpers.ThrowIfNegative(count, ExceptionArgument.count);
            ref var reference = ref MemoryMarshal.GetReference(buffer);
            var result = count = Math.Min(buffer.Length, Math.Min(count, _count));
            if (count == 0)
                return 0;

            var node = _head;
            var elementCount = Math.Min(_size.WrappingSub(_readOffset), count);
            if (elementCount > 0)
            {
                UnsafeUtilities.Copy(ref Unsafe.As<T, byte>(ref reference), ref Unsafe.As<T, byte>(ref Unsafe.Add(ref Unsafe.AsRef<T>(node->Buffer), Isize.FromI32Unchecked(_readOffset))), Usize.FromI32Unchecked(elementCount).WrappingMul(Usize.FromI32Unchecked(Unsafe.SizeOf<T>())));
                count = count.WrappingSub(elementCount);
            }

            if (count == 0)
                return elementCount;

            reference = ref Unsafe.Add(ref reference, Isize.FromI32Unchecked(elementCount));
            elementCount = _size;
            var (chunks, remaining) = MathHelpers.DivRem(count, elementCount);
            for (var i = 0; i < chunks; i = i.WrappingAdd(1))
            {
                node = node->Next;
                UnsafeUtilities.Copy(ref Unsafe.As<T, byte>(ref reference), ref Unsafe.AsRef<byte>(node->Buffer), Usize.FromI32Unchecked(elementCount).WrappingMul(Usize.FromI32Unchecked(Unsafe.SizeOf<T>())));
                reference = ref Unsafe.Add(ref reference, Isize.FromI32Unchecked(elementCount));
            }

            if (remaining > 0)
            {
                elementCount = remaining;
                node = node->Next;
                UnsafeUtilities.Copy(ref Unsafe.As<T, byte>(ref reference), ref Unsafe.AsRef<byte>(node->Buffer), Usize.FromI32Unchecked(elementCount).WrappingMul(Usize.FromI32Unchecked(Unsafe.SizeOf<T>())));
            }

            return result;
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
        public readonly int CopyTo([MustNotSelfAlias] Span<byte> buffer, int count) => CopyTo(MemoryMarshal.Cast<byte, T>(buffer), count);

        /// <summary>
        ///     Copies all elements from this into a destination span. The span must
        ///     have a length at least equal to the current number of elements in this.
        /// </summary>
        /// <param name="buffer">The destination span to which all elements are copied.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="buffer" /> has insufficient length to hold all the elements of this.
        /// </exception>
        public readonly void CopyTo([MustNotSelfAlias] Span<T> buffer)
        {
            ThrowHelpers.ThrowIfLessThan(buffer.Length, Count, ExceptionArgument.buffer);
            ref var reference = ref MemoryMarshal.GetReference(buffer);
            var count = _count;
            if (count == 0)
                return;

            var node = _head;
            var elementCount = Math.Min(_size.WrappingSub(_readOffset), count);
            if (elementCount > 0)
            {
                UnsafeUtilities.Copy(ref Unsafe.As<T, byte>(ref reference), ref Unsafe.As<T, byte>(ref Unsafe.Add(ref Unsafe.AsRef<T>(node->Buffer), Isize.FromI32Unchecked(_readOffset))), Usize.FromI32Unchecked(elementCount).WrappingMul(Usize.FromI32Unchecked(Unsafe.SizeOf<T>())));
                count = count.WrappingSub(elementCount);
            }

            if (count == 0)
                return;

            reference = ref Unsafe.Add(ref reference, Isize.FromI32Unchecked(elementCount));
            elementCount = _size;
            var (chunks, remaining) = MathHelpers.DivRem(count, elementCount);
            for (var i = 0; i < chunks; i = i.WrappingAdd(1))
            {
                node = node->Next;
                UnsafeUtilities.Copy(ref Unsafe.As<T, byte>(ref reference), ref Unsafe.AsRef<byte>(node->Buffer), Usize.FromI32Unchecked(elementCount).WrappingMul(Usize.FromI32Unchecked(Unsafe.SizeOf<T>())));
                reference = ref Unsafe.Add(ref reference, Isize.FromI32Unchecked(elementCount));
            }

            if (remaining > 0)
            {
                elementCount = remaining;
                node = node->Next;
                UnsafeUtilities.Copy(ref Unsafe.As<T, byte>(ref reference), ref Unsafe.AsRef<byte>(node->Buffer), Usize.FromI32Unchecked(elementCount).WrappingMul(Usize.FromI32Unchecked(Unsafe.SizeOf<T>())));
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
        public readonly void CopyTo([MustNotSelfAlias] Span<byte> buffer) => CopyTo(MemoryMarshal.Cast<byte, T>(buffer));

        /// <summary>
        ///     Creates a new instance.
        /// </summary>
        /// <param name="size">The number of elements to store in the chunk.</param>
        /// <returns>
        ///     A pointer to the newly allocated chunk whose data region holds <paramref name="size" /> elements.
        /// </returns>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when calculating the size of a chunk header and its elements overflows a native unsigned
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
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static MemoryChunk* CreateChunk(int size)
        {
            var alignment = MathHelpers.Max(UnsafeUtilities.AlignOf<MemoryChunk>(), UnsafeUtilities.AlignOf<T>());
            var chunkByteCount = UnsafeUtilities.AlignUp(Usize.FromI32Unchecked(Unsafe.SizeOf<MemoryChunk>()), alignment);
            var chunk = (MemoryChunk*)NativeMemoryAllocator.AlignedAlloc(chunkByteCount + Usize.FromI32Unchecked(size) * Usize.FromI32Unchecked(Unsafe.SizeOf<T>()), alignment);
            chunk->Buffer = UnsafeHelpers.AddByteOffset<T>(chunk, Isize.FromUsizeUnchecked(chunkByteCount));
            return chunk;
        }

        /// <summary>
        ///     Represents a chunk that holds a buffer of elements and links to the next and previous chunks.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryChunk
        {
            /// <summary>
            ///     The next chunk in the linked list.
            /// </summary>
            public MemoryChunk* Next;

            /// <summary>
            ///     The previous chunk in the linked list.
            /// </summary>
            public MemoryChunk* Previous;

            /// <summary>
            ///     Represents a contiguous region of arbitrary memory.
            /// </summary>
            public T* Buffer;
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
        public struct Enumerator : IIterator<T>
        {
            /// <summary>
            ///     Gets the handle to the underlying object.
            /// </summary>
            private readonly UnsafeChunkedDeque<T>* _handle;

            /// <summary>
            ///     Used to keep the enumerator synchronized with the collection.
            /// </summary>
            private readonly int _version;

            /// <summary>
            ///     The chunk currently being enumerated.
            /// </summary>
            private MemoryChunk* _currentChunk;

            /// <summary>
            ///     Read position offset within the current chunk.
            /// </summary>
            private int _readOffset;

            /// <summary>
            ///     The number of elements remaining to be enumerated.
            /// </summary>
            private int _count;

            /// <summary>
            ///     The element in the collection at the current position of the enumerator.
            /// </summary>
            private T _current;

            /// <summary>
            ///     Initializes a new instance of this class.
            /// </summary>
            /// <param name="handle">The handle to the underlying object.</param>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private Enumerator(UnsafeChunkedDeque<T>* handle)
            {
                _handle = handle;
                _version = handle->_version;
                _currentChunk = handle->_head;
                _readOffset = handle->_readOffset;
                _count = handle->_count;
                _current = default;
            }

            /// <summary>
            ///     Creates a new instance of this class.
            /// </summary>
            /// <param name="handle">The handle to the underlying object.</param>
            /// <returns>A new instance of this class.</returns>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal static Enumerator From(UnsafeChunkedDeque<T>* handle) => new(handle);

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
                if (_count == 0)
                    return false;

                _count = _count.WrappingSub(1);
                _current = Unsafe.Add(ref Unsafe.AsRef<T>(_currentChunk->Buffer), Isize.FromI32Unchecked((_readOffset = _readOffset.WrappingAdd(1)).WrappingSub(1)));
                if (_readOffset == handle->_size && _count > 0)
                {
                    _readOffset = 0;
                    _currentChunk = _currentChunk->Next;
                }

                return true;
            }

            /// <summary>
            ///     Sets the enumerator to its initial position, which is before the first element in the collection.
            /// </summary>
            public void Reset()
            {
                var handle = _handle;
                _currentChunk = handle->_head;
                _readOffset = handle->_readOffset;
                _count = handle->_count;
                _current = default;
            }

            /// <summary>
            ///     Gets the element in the collection at the current position of the enumerator.
            /// </summary>
            /// <value>The element in the collection at the current position of the enumerator.</value>
            public readonly T Current
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                get => _current;
            }
        }
    }
}