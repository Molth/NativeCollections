using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Represents a contiguous region of arbitrary native memory.
    /// </summary>
    /// <typeparam name="T">The unmanaged element type of the underlying native array.</typeparam>
    [StructLayout(LayoutKind.Sequential)]
    [NativeCollection(FromType.None)]
    public readonly struct NativeMemory<T> : IIsCreated, IDisposable, IEquatable<NativeMemory<T>> where T : unmanaged
    {
        /// <summary>
        ///     Gets the handle to the underlying object.
        /// </summary>
        private readonly GCHandle _handle;

        /// <summary>
        ///     Gets a value indicating whether the GC handle is allocated.
        ///     A weak handle can remain allocated after the memory manager has been collected.
        /// </summary>
        public bool IsCreated => _handle.IsAllocated;

        /// <summary>
        ///     Gets the memory manager wrapped by this instance.
        /// </summary>
        public NativeMemoryManager<T> Manager
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => (NativeMemoryManager<T>)_handle.Target!;
        }

        /// <summary>
        ///     Gets the memory block handled by the memory manager of this instance.
        /// </summary>
        /// <value>The memory block handled by the memory manager of this instance.</value>
        /// <exception cref="NullReferenceException">
        ///     Thrown when the memory manager has been collected through a weak handle.
        /// </exception>
        public Memory<T> Memory
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Manager.Memory;
        }

        /// <summary>
        ///     Initializes a new instance of this class.
        /// </summary>
        /// <param name="handle">The GC handle to wrap.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private NativeMemory(GCHandle handle) => _handle = handle;

        /// <summary>
        ///     Creates a native memory wrapper and a GC handle for the specified external memory manager.
        /// </summary>
        /// <param name="memoryManager">The memory manager to wrap.</param>
        /// <returns>A native memory wrapper that owns a new GC handle to <paramref name="memoryManager" />.</returns>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static NativeMemory<T> CreateAndFrom(NativeMemoryManager<T> memoryManager) => new(GCHandle.Alloc(memoryManager));

        /// <summary>
        ///     Creates a native memory wrapper and a GC handle of the specified type for the
        ///     specified external memory manager.
        /// </summary>
        /// <param name="memoryManager">The memory manager to wrap.</param>
        /// <param name="type">The type of GC handle to allocate.</param>
        /// <returns>
        ///     A native memory wrapper that owns a GC handle of
        ///     <paramref name="type" /> to <paramref name="memoryManager" />.
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     Thrown when <paramref name="type" /> is <see cref="GCHandleType.Pinned" /> and the object cannot be pinned.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="type" /> is not a valid <see cref="GCHandleType" /> value.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <remarks>
        ///     With a weak handle, keep the manager alive independently until all operations
        ///     that access it, including disposal of the manager, have completed.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static NativeMemory<T> CreateAndFrom(NativeMemoryManager<T> memoryManager, GCHandleType type) => new(GCHandle.Alloc(memoryManager, type));

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public bool Equals(NativeMemory<T> other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public override bool Equals(object? obj) => obj is NativeMemory<T> other && other.Equals(this);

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
        public override string ToString() => SR.Format("NativeMemory<{0}>", SR.GetTypeName(typeof(T)));

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(NativeMemory<T> left, NativeMemory<T> right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(NativeMemory<T> left, NativeMemory<T> right) => !left.Equals(right);

        /// <summary>
        ///     Performs application-defined tasks associated with
        ///     freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        /// <remarks>
        ///     <list type="bullet">
        ///         <item>
        ///             <description>
        ///                 Releases the GC handle that this instance owns.
        ///             </description>
        ///         </item>
        ///         <item>
        ///             <description>
        ///                 The native buffer held by <see cref="Manager" /> is not released; call
        ///                 <see cref="Dispose(bool)" /> with <see langword="true" /> to release it.
        ///             </description>
        ///         </item>
        ///     </list>
        /// </remarks>
        public void Dispose()
        {
            var handle = _handle;
            if (!handle.IsAllocated)
                return;

            handle.Free();
        }

        /// <summary>
        ///     Performs application-defined tasks associated with
        ///     freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        /// <param name="disposing">
        ///     <see langword="true" /> to release the native buffer held by <see cref="Manager" />
        ///     as well; <see langword="false" /> to release only the GC handle.
        /// </param>
        /// <exception cref="NullReferenceException">
        ///     Thrown when <paramref name="disposing" /> is <see langword="true" /> and the memory manager has been
        ///     collected through a weak handle.
        /// </exception>
        /// <remarks>
        ///     <list type="bullet">
        ///         <item>
        ///             <description>
        ///                 The GC handle is released after any requested disposal of the memory manager completes.
        ///             </description>
        ///         </item>
        ///         <item>
        ///             <description>
        ///                 The native buffer held by <see cref="Manager" /> is released as
        ///                 well when <paramref name="disposing" /> is <see langword="true" />.
        ///             </description>
        ///         </item>
        ///     </list>
        /// </remarks>
        public void Dispose(bool disposing)
        {
            var handle = _handle;
            if (!handle.IsAllocated)
                return;

            if (disposing)
                Manager.Dispose();

            handle.Free();
        }
    }
}