using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Represents an allocator that acquires and releases non-negative indices.
    /// </summary>
    /// <remarks>
    ///     Acquired indices form a contiguous range starting at zero. Acquisition extends that range
    ///     by one and release removes its highest index. The allocator supports every non-negative
    ///     <see cref="int" /> value using a single native counter.
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    [NativeCollection(FromType.None)]
    public readonly unsafe struct NativeDynamicIndexAllocator : IIsCreated, IDisposable, IEquatable<NativeDynamicIndexAllocator>
    {
        /// <summary>
        ///     The number of non-negative indices representable by an <see cref="int" />.
        /// </summary>
        private const uint MAX_COUNT = 2147483648U;

        /// <summary>
        ///     The number of acquired indices in shared native storage.
        /// </summary>
        private readonly uint* _count;

        /// <summary>
        ///     Initializes an allocator over the shared counter.
        /// </summary>
        /// <param name="count">The initialized native counter.</param>
        private NativeDynamicIndexAllocator(uint* count) => _count = count;

        /// <summary>
        ///     Creates an allocator with all indices available.
        /// </summary>
        /// <returns>The initialized allocator.</returns>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        public static NativeDynamicIndexAllocator Create() => new(NativeMemoryAllocator.AlignedAllocZeroed<uint>(Usize.FromI32Unchecked(1)));

        /// <summary>
        ///     Gets a value that indicates whether this has been allocated or initialized.
        /// </summary>
        public bool IsCreated => _count != null;

        /// <summary>
        ///     Acquires the lowest available index.
        /// </summary>
        /// <param name="index">The acquired index on success, or zero on failure.</param>
        /// <returns>Whether an index was acquired. The operation fails when all indices are acquired.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryAcquire(out int index)
        {
            ref var count = ref Unsafe.AsRef<uint>(_count);
            var current = count;
            if (current == MAX_COUNT)
            {
                index = default;
                return false;
            }

            count = current.WrappingAdd(1U);
            index = I32.FromU32Unchecked(current);
            return true;
        }

        /// <summary>
        ///     Releases the highest acquired index.
        /// </summary>
        /// <param name="index">The released index on success, or zero on failure.</param>
        /// <returns>Whether an index was released. The operation fails when no index is acquired.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryRelease(out int index)
        {
            ref var count = ref Unsafe.AsRef<uint>(_count);
            var current = count;
            if (current == 0U)
            {
                index = default;
                return false;
            }

            var next = current.WrappingSub(1U);
            count = next;
            index = I32.FromU32Unchecked(next);
            return true;
        }

        /// <summary>
        ///     Performs application-defined tasks associated with
        ///     freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        public void Dispose() => NativeMemoryAllocator.AlignedFree(_count);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public bool Equals(NativeDynamicIndexAllocator other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public override bool Equals(object? obj) => obj is NativeDynamicIndexAllocator other && other.Equals(this);

        /// <summary>
        ///     Returns the hash code for this instance.
        /// </summary>
        /// <returns>The hash code for this instance.</returns>
        public override int GetHashCode() => NativeHashCode.GetHashCode(this);

        /// <summary>
        ///     Returns the string representation of this instance.
        /// </summary>
        /// <returns>The string representation of this instance.</returns>
        public override string ToString() => "NativeDynamicIndexAllocator";

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(NativeDynamicIndexAllocator left, NativeDynamicIndexAllocator right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(NativeDynamicIndexAllocator left, NativeDynamicIndexAllocator right) => !left.Equals(right);
    }
}