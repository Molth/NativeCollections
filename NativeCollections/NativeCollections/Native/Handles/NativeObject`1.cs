using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Represents a reference to an object held by a <see cref="GCHandle" />.
    /// </summary>
    /// <typeparam name="T">The type of the object referenced by the handle.</typeparam>
    [StructLayout(LayoutKind.Sequential)]
    [NativeCollection(FromType.None)]
    public readonly struct NativeObject<T> : IIsCreated, IDisposable, IEquatable<NativeObject<T>>
    {
        /// <summary>
        ///     Gets the handle to the underlying object.
        /// </summary>
        private readonly GCHandle _handle;

        /// <summary>
        ///     Initializes a new instance of this class.
        /// </summary>
        /// <param name="handle">The GC handle to wrap.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private NativeObject(GCHandle handle) => _handle = handle;

        /// <summary>
        ///     Creates a GC handle for the specified external object using the default
        ///     <see cref="GCHandleType.Normal" /> handle type.
        /// </summary>
        /// <param name="value">The object that the GC handle is created for.</param>
        /// <returns>A wrapper for the newly allocated GC handle.</returns>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static NativeObject<T> CreateAndFrom(T value) => new(GCHandle.Alloc(value));

        /// <summary>
        ///     Creates a GC handle of the specified type for the specified external object.
        /// </summary>
        /// <param name="value">The object that the GC handle is created for.</param>
        /// <param name="type">
        ///     The type of GC handle to create; the object is pinned only when
        ///     <see cref="GCHandleType.Pinned" /> is specified.
        /// </param>
        /// <returns>A wrapper for the newly allocated GC handle.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown when <paramref name="type" /> is <see cref="GCHandleType.Pinned" /> and the object cannot be pinned.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="type" /> is not a valid <see cref="GCHandleType" /> value.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <remarks>
        ///     With a weak handle, keep a strong reference to the target for as long as it is needed.
        ///     For a boxed value, retaining the original value does not keep the box alive.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static NativeObject<T> CreateAndFrom(T value, GCHandleType type) => new(GCHandle.Alloc(value, type));

        /// <summary>
        ///     Creates an object wrapper for an existing GC handle.
        /// </summary>
        /// <param name="handle">The GC handle to wrap.</param>
        /// <returns>A new instance of this class.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static NativeObject<T> From(GCHandle handle) => new(handle);

        /// <summary>
        ///     Gets a value that indicates whether the handle is allocated, not whether its target is alive or pinned.
        /// </summary>
        public bool IsCreated => _handle.IsAllocated;

        /// <summary>
        ///     Gets the handle to the underlying object.
        /// </summary>
        public GCHandle Handle => _handle;

        /// <summary>
        ///     Gets the object this handle represents, or <see langword="null" /> if the handle has no live target.
        /// </summary>
        public object? Target => _handle.Target;

        /// <summary>
        ///     Gets the value of the underlying object.
        /// </summary>
        /// <exception cref="InvalidCastException">
        ///     Thrown when the target of the supplied GC handle is non-null and cannot be cast to
        ///     <typeparamref name="T" />.
        /// </exception>
        /// <exception cref="NullReferenceException">
        ///     Thrown when the GC handle target is <see langword="null" /> and <typeparamref name="T" /> is a
        ///     non-nullable value type.
        /// </exception>
        public T Value
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (T)_handle.Target!;
        }

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public bool Equals(NativeObject<T> other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public override bool Equals(object? obj) => obj is NativeObject<T> other && other.Equals(this);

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
        public override string ToString() => SR.Format("NativeObject<{0}>", SR.GetTypeName(typeof(T)));

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(NativeObject<T> left, NativeObject<T> right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(NativeObject<T> left, NativeObject<T> right) => !left.Equals(right);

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
    }
}