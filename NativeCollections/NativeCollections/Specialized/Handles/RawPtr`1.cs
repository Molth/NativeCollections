using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Represents a typed pointer to unmanaged memory.
    /// </summary>
    /// <typeparam name="T">The unmanaged type pointed to.</typeparam>
    /// <remarks>
    ///     Wrapping an address does not transfer ownership. Keep borrowed storage alive and pinned
    ///     while its address is in use. Call <see cref="Dispose" /> only for an owned allocation
    ///     compatible with <see cref="NativeMemoryAllocator.AlignedFree" />.
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    [InternalCollection(FromType.None)]
    internal unsafe struct RawPtr<T> : IIsCreated, IDisposable, IEquatable<RawPtr<T>> where T : unmanaged
    {
        /// <summary>
        ///     The pointer to the underlying value.
        /// </summary>
        public T* Handle;

        /// <summary>
        ///     Gets a value that indicates whether this has been allocated or initialized.
        /// </summary>
        public readonly bool IsCreated => Handle != null;

        /// <summary>
        ///     Gets a reference to the value at the location this points to.
        /// </summary>
        public readonly ref T Value
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => ref Unsafe.AsRef<T>(Handle);
        }

        /// <summary>
        ///     Initializes a new instance of this class.
        /// </summary>
        /// <param name="handle">A pointer to the unmanaged value.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private RawPtr(T* handle) => Handle = handle;

        /// <summary>
        ///     Creates a pointer wrapper for an existing native pointer.
        /// </summary>
        /// <param name="handle">The pointer to wrap.</param>
        /// <returns>A pointer wrapper that references <paramref name="handle" />.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static RawPtr<T> From(T* handle) => new(handle);

        /// <summary>
        ///     Creates a pointer wrapper from a native integer pointer value.
        /// </summary>
        /// <param name="handle">The native integer pointer value.</param>
        /// <returns>A pointer wrapper that references the address represented by <paramref name="handle" />.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static RawPtr<T> From(nuint handle) => From((T*)handle);

        /// <summary>
        ///     Creates a new instance.
        /// </summary>
        /// <param name="reference">The reference whose address is used as the pointer.</param>
        /// <returns>A pointer wrapper that references the address of <paramref name="reference" />.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static RawPtr<T> From([MustBePinned] ref T reference) => new(UnsafeHelpers.AsPointer(ref reference));

        /// <summary>
        ///     Creates a new instance.
        /// </summary>
        /// <param name="buffer">The span whose starting address is used as the pointer.</param>
        /// <returns>
        ///     A pointer wrapper that references the start of <paramref name="buffer" />.
        ///     An empty span supplies no element to access, even if the address is non-zero.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static RawPtr<T> From([MustBePinned] Span<T> buffer) => new(UnsafeHelpers.AsPointer(ref MemoryMarshal.GetReference(buffer)));

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public readonly bool Equals(RawPtr<T> other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public readonly override bool Equals(object? obj) => obj is RawPtr<T> other && other.Equals(this);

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
        public readonly override string ToString() => SR.Format("UnsafePtr<{0}>", SR.GetTypeName(typeof(T)));

        /// <summary>
        ///     Reinterprets the given location as a reference to a value of type <typeparamref name="T" />.
        /// </summary>
        /// <returns>A reference to the value at the address represented by this.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly ref T AsRef() => ref Unsafe.AsRef<T>(Handle);

        /// <summary>
        ///     Reinterprets the same address as a pointer to <typeparamref name="TTo" />.
        /// </summary>
        /// <typeparam name="TTo">The unmanaged type to reinterpret the pointer as.</typeparam>
        /// <returns>
        ///     A pointer wrapper that references the same address, reinterpreted as <typeparamref name="TTo" />.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly RawPtr<TTo> Cast<TTo>() where TTo : unmanaged => RawPtr<TTo>.From((TTo*)Handle);

        /// <summary>
        ///     Returns a span over one element at the referenced address.
        /// </summary>
        /// <returns>A span of length 1.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly Span<T> AsSpan() => MemoryMarshal.CreateSpan(ref Unsafe.AsRef<T>(Handle), 1);

        /// <summary>
        ///     Returns a read-only span over one element at the referenced address.
        /// </summary>
        /// <returns>A read-only span of length 1.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly ReadOnlySpan<T> AsReadOnlySpan() => MemoryMarshal.CreateReadOnlySpan(ref Unsafe.AsRef<T>(Handle), 1);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(RawPtr<T> left, RawPtr<T> right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(RawPtr<T> left, RawPtr<T> right) => !left.Equals(right);

        /// <summary>
        ///     Performs application-defined tasks associated with
        ///     freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        public readonly void Dispose() => NativeMemoryAllocator.AlignedFree(Handle);
    }
}