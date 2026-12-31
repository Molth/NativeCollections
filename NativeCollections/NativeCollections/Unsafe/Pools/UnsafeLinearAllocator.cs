using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Represents a linear allocator that hands out sequential blocks from a preallocated buffer.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    [UnsafeCollection(FromType.None)]
    public unsafe struct UnsafeLinearAllocator : IIsCreated, IDisposable, IEquatable<UnsafeLinearAllocator>
    {
        /// <summary>
        ///     Represents a contiguous region of arbitrary memory.
        /// </summary>
        public readonly byte* Buffer;

        /// <summary>
        ///     Gets the size of the buffer in bytes.
        /// </summary>
        public readonly int Length;

        /// <summary>
        ///     Gets the current position within the buffer.
        /// </summary>
        private int _position;

        /// <summary>
        ///     Initializes a new instance of this class with the specified buffer and length.
        /// </summary>
        /// <param name="buffer">Represents a contiguous region of arbitrary memory.</param>
        /// <param name="length">
        ///     The size of the buffer in bytes. Must be non-negative.
        /// </param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private UnsafeLinearAllocator(byte* buffer, int length)
        {
            Buffer = buffer;
            Length = length;
            _position = 0;
        }

        /// <summary>
        ///     Creates an allocator over the specified native buffer.
        /// </summary>
        /// <param name="buffer">Represents a contiguous region of arbitrary memory.</param>
        /// <param name="length">The size of the buffer in bytes. Must be non-negative.</param>
        /// <returns>
        ///     An allocator over <paramref name="buffer" /> whose total size is
        ///     <paramref name="length" /> bytes and whose current position is zero.
        /// </returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="length" /> is negative.
        /// </exception>
        /// <remarks>
        ///     Call <see cref="Dispose" /> only if ownership of <paramref name="buffer" /> is transferred to the allocator
        ///     and the buffer was allocated by <see cref="NativeMemoryAllocator" /> or a compatible allocator.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UnsafeLinearAllocator From(byte* buffer, int length)
        {
            ThrowHelpers.ThrowIfNegative(length, ExceptionArgument.length);
            return new UnsafeLinearAllocator(buffer, length);
        }

        /// <summary>
        ///     Creates a new instance that references the specified span.
        /// </summary>
        /// <param name="buffer">The span to reference as the allocator buffer.</param>
        /// <returns>
        ///     An allocator over <paramref name="buffer" /> whose total
        ///     size is the span length and whose current position is zero.
        /// </returns>
        /// <remarks>
        ///     Do not call <see cref="Dispose" /> on the returned allocator.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UnsafeLinearAllocator From([MustBePinned] Span<byte> buffer) => From(UnsafeHelpers.AsPointer(ref MemoryMarshal.GetReference(buffer)), buffer.Length);

        /// <summary>
        ///     Performs application-defined tasks associated with
        ///     freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        public readonly void Dispose() => NativeMemoryAllocator.AlignedFree(Buffer);

        /// <summary>
        ///     Gets a value that indicates whether this has been allocated or initialized.
        /// </summary>
        public readonly bool IsCreated => Buffer != null;

        /// <summary>
        ///     Gets the current position within the buffer.
        /// </summary>
        public readonly int Position => _position;

        /// <summary>
        ///     Gets the number of remaining bytes in the buffer.
        /// </summary>
        public readonly int Remaining => Length.WrappingSub(_position);

        /// <summary>
        ///     Gets a pointer to the byte at the specified byte offset.
        /// </summary>
        /// <param name="index">The byte offset from the start of the buffer at which to access a byte.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is greater than or equal to <see cref="Length" />.
        /// </exception>
        public readonly byte* this[int index]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                ThrowHelpers.ThrowIfGreaterThanOrEqual(U32.FromI32Unchecked(index), U32.FromI32Unchecked(Length), ExceptionArgument.index);
                return UnsafeHelpers.AddByteOffset<byte>(Buffer, Isize.FromI32Unchecked(index));
            }
        }

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public readonly bool Equals(UnsafeLinearAllocator other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public readonly override bool Equals(object? obj) => obj is UnsafeLinearAllocator other && other.Equals(this);

        /// <summary>
        ///     Returns the hash code for this instance.
        /// </summary>
        /// <returns>The hash code for this instance.</returns>
        public readonly override int GetHashCode() => NativeHashCode.GetHashCode(this);

        /// <summary>
        ///     Returns the string representation of this instance.
        /// </summary>
        /// <returns>The string representation of this instance.</returns>
        public readonly override string ToString() => "UnsafeLinearAllocator";

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(UnsafeLinearAllocator left, UnsafeLinearAllocator right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(UnsafeLinearAllocator left, UnsafeLinearAllocator right) => !left.Equals(right);

        /// <summary>
        ///     Advances the current position by <paramref name="count" /> bytes.
        /// </summary>
        /// <param name="count">The number of bytes by which to advance the position.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="count" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting position would exceed <see cref="Length" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Advance(int count)
        {
            ThrowHelpers.ThrowIfGreaterThan(U32.FromI32Unchecked(count), U32.FromI32Unchecked(Remaining), ExceptionArgument.count);
            _position = _position.WrappingAdd(count);
        }

        /// <summary>
        ///     Attempts to advance the current position by <paramref name="count" /> bytes.
        /// </summary>
        /// <param name="count">The number of bytes by which to advance the position.</param>
        /// <returns>
        ///     <see langword="true" /> if the position was advanced; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     A negative <paramref name="count" /> is rejected: the method returns
        ///     <see langword="false" /> and the position is not changed.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryAdvance(int count)
        {
            if (U32.FromI32Unchecked(count) > U32.FromI32Unchecked(Remaining))
                return false;

            _position = _position.WrappingAdd(count);
            return true;
        }

        /// <summary>
        ///     Sets the current position within the buffer.
        /// </summary>
        /// <param name="position">The position to set.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the position is set to a negative value.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the position is set to a value greater than <see cref="Length" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetPosition(int position)
        {
            ThrowHelpers.ThrowIfGreaterThan(U32.FromI32Unchecked(position), U32.FromI32Unchecked(Length), ExceptionArgument.position);
            _position = position;
        }

        /// <summary>
        ///     Attempts to set the current position within the buffer.
        /// </summary>
        /// <param name="position">The position to set.</param>
        /// <returns><see langword="true" /> if the position was set; otherwise, <see langword="false" />.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TrySetPosition(int position)
        {
            if (U32.FromI32Unchecked(position) > U32.FromI32Unchecked(Length))
                return false;

            _position = position;
            return true;
        }

        /// <summary>
        ///     Attempts to allocate aligned storage for unmanaged elements.
        /// </summary>
        /// <param name="elementCount">The number of elements to allocate.</param>
        /// <param name="ptr">
        ///     When this method returns, contains a pointer to the allocated
        ///     block, or <see langword="null" /> if the allocation failed.
        /// </param>
        /// <typeparam name="T">The unmanaged element type to allocate.</typeparam>
        /// <returns><see langword="true" /> if the allocation succeeded; otherwise, <see langword="false" />.</returns>
        /// <exception cref="OverflowException">
        ///     Thrown when the byte count required for <paramref name="elementCount" /> elements
        ///     exceeds the maximum native-sized value.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryAlignedAlloc<T>(nuint elementCount, out T* ptr) where T : unmanaged
        {
            var byteCount = elementCount * Usize.FromI32Unchecked(Unsafe.SizeOf<T>());
            if (TryAlignedAlloc(byteCount, UnsafeUtilities.AlignOf<T>(), out var voidPtr))
            {
                ptr = (T*)voidPtr;
                return true;
            }

            ptr = null;
            return false;
        }

        /// <summary>
        ///     Attempts to allocate aligned storage for unmanaged elements and clear the requested bytes.
        /// </summary>
        /// <param name="elementCount">The number of elements to allocate.</param>
        /// <param name="ptr">
        ///     When this method returns, contains a pointer to the allocated and
        ///     zeroed block, or <see langword="null" /> if the allocation failed.
        /// </param>
        /// <typeparam name="T">The unmanaged element type to allocate.</typeparam>
        /// <returns><see langword="true" /> if the allocation succeeded; otherwise, <see langword="false" />.</returns>
        /// <exception cref="OverflowException">
        ///     Thrown when the byte count required for <paramref name="elementCount" /> elements
        ///     exceeds the maximum native-sized value.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryAlignedAllocZeroed<T>(nuint elementCount, out T* ptr) where T : unmanaged
        {
            var byteCount = elementCount * Usize.FromI32Unchecked(Unsafe.SizeOf<T>());
            if (TryAlignedAllocZeroed(byteCount, UnsafeUtilities.AlignOf<T>(), out var voidPtr))
            {
                ptr = (T*)voidPtr;
                return true;
            }

            ptr = null;
            return false;
        }

        /// <summary>
        ///     Attempts to allocate an aligned block of memory of the specified size and alignment, in bytes.
        /// </summary>
        /// <param name="byteCount">The number of bytes to allocate.</param>
        /// <param name="alignment">The required alignment in bytes. The value must be a power of two.</param>
        /// <param name="ptr">
        ///     When this method returns, contains a pointer to the allocated
        ///     block, or <see langword="null" /> if the allocation failed.
        /// </param>
        /// <returns><see langword="true" /> if the allocation succeeded; otherwise, <see langword="false" />.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown when <paramref name="alignment" /> is not a power of two.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when rounding the current address up to <paramref name="alignment" /> overflows a native unsigned integer.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryAlignedAlloc(nuint byteCount, nuint alignment, out void* ptr)
        {
            ThrowHelpers.ThrowIfAlignmentNotBePow2(alignment, ExceptionArgument.alignment);
            var bufferAddress = Usize.FromPtrUnchecked(Buffer);
            var currentAddress = bufferAddress.WrappingAdd(Usize.FromI32Unchecked(_position));
            var position = UnsafeUtilities.AlignUp(currentAddress, alignment);
            var bufferEnd = bufferAddress.WrappingAdd(Usize.FromI32Unchecked(Length));
            if (position < currentAddress || position > bufferEnd || byteCount > bufferEnd.WrappingSub(position))
            {
                ptr = null;
                return false;
            }

            ptr = (void*)position;
            _position = I32.FromUsizeUnchecked(position.WrappingAdd(byteCount).WrappingSub(bufferAddress));
            return true;
        }

        /// <summary>
        ///     Attempts to allocate and zero an aligned block of memory of the specified size and alignment, in bytes.
        /// </summary>
        /// <param name="byteCount">The number of bytes to allocate.</param>
        /// <param name="alignment">The required alignment in bytes. The value must be a power of two.</param>
        /// <param name="ptr">
        ///     When this method returns, contains a pointer to the allocated and
        ///     zeroed block, or <see langword="null" /> if the allocation failed.
        /// </param>
        /// <returns><see langword="true" /> if the allocation succeeded; otherwise, <see langword="false" />.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown when <paramref name="alignment" /> is not a power of two.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when rounding the current address up to the requested alignment overflows a native unsigned integer.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryAlignedAllocZeroed(nuint byteCount, nuint alignment, out void* ptr)
        {
            if (!TryAlignedAlloc(byteCount, alignment, out ptr))
                return false;

            UnsafeUtilities.Set(ref Unsafe.AsRef<byte>(ptr), U8.FromI32Unchecked(0), byteCount);
            return true;
        }

        /// <summary>
        ///     Returns a span over the entire allocator buffer.
        /// </summary>
        /// <returns>A span of <see cref="Length" /> bytes, regardless of the current position.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly Span<byte> AsSpan() => MemoryMarshal.CreateSpan(ref Unsafe.AsRef<byte>(Buffer), Length);

        /// <summary>
        ///     Returns a read-only span over the entire allocator buffer.
        /// </summary>
        /// <returns>A read-only span of <see cref="Length" /> bytes, regardless of the current position.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly ReadOnlySpan<byte> AsReadOnlySpan() => MemoryMarshal.CreateReadOnlySpan(ref Unsafe.AsRef<byte>(Buffer), Length);
    }
}