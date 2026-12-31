using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Represents a disposable scope that holds a reference to a resource and releases it when disposed.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    [NativeCollection(FromType.None)]
    public readonly unsafe struct NativeEpochCollectorScope : IIsCreated, IDisposable, IEquatable<NativeEpochCollectorScope>
    {
        /// <summary>
        ///     Gets the handle to the underlying object.
        /// </summary>
        private readonly RawEpochCollector* _handle;

        /// <summary>
        ///     The current epoch number that the caller is pinned to.
        /// </summary>
        private readonly uint _epoch;

        /// <summary>
        ///     Gets a value that indicates whether this has been allocated or initialized.
        /// </summary>
        public bool IsCreated => _handle != null;

        /// <summary>
        ///     The current epoch number that the caller is pinned to.
        /// </summary>
        public uint Epoch => _epoch;

        /// <summary>
        ///     Initializes a new instance of this class.
        /// </summary>
        /// <param name="handle">The handle to the underlying object.</param>
        /// <param name="epoch">The current epoch number that the caller is pinned to.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private NativeEpochCollectorScope(RawEpochCollector* handle, uint epoch)
        {
            _handle = handle;
            _epoch = epoch;
        }

        /// <summary>
        ///     Creates a new instance of this class.
        /// </summary>
        /// <param name="handle">The handle to the underlying object.</param>
        /// <param name="epoch">The current epoch number that the caller is pinned to.</param>
        /// <returns>A new instance of this class.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static NativeEpochCollectorScope From(RawEpochCollector* handle, uint epoch) => new(handle, epoch);

        /// <summary>
        ///     Performs application-defined tasks associated with
        ///     freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        public void Dispose()
        {
            var handle = _handle;
            if (handle == null)
                return;

            handle->Unpin(_epoch);
        }

        /// <summary>
        ///     Retires a pointer to be freed when it is safe to do so.
        /// </summary>
        /// <param name="data">The pointer to be freed.</param>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        /// <remarks>
        ///     The pointer will be deallocated using <see cref="NativeMemoryAllocator.AlignedFree" />.
        ///     This method is thread-safe. Enqueuing can wait for another thread to finish linking a segment.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Retire(void* data) => _handle->Retire(_epoch, data);

        /// <summary>
        ///     Retires a pointer to be freed using a custom deallocation function when it is safe to do so.
        /// </summary>
        /// <param name="data">The pointer to be freed.</param>
        /// <param name="call">
        ///     A function pointer that deallocates the memory pointed to by <paramref name="data" />.
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     Thrown when <paramref name="call" /> is <see langword="null" />.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        /// <remarks>
        ///     This method is thread-safe. Enqueuing can wait for another thread to finish linking a segment.
        ///     The callback must not throw. It is invoked once when the retired item is reclaimed. Disposing the
        ///     collector instead invokes all pending callbacks immediately on the disposing
        ///     thread, without advancing the epoch and regardless of pin counts.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Retire(void* data, delegate* managed<void*, void> call) => _handle->Retire(_epoch, data, call);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public bool Equals(NativeEpochCollectorScope other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public override bool Equals(object? obj) => obj is NativeEpochCollectorScope other && other.Equals(this);

        /// <summary>
        ///     Returns the hash code for this instance.
        /// </summary>
        /// <returns>The hash code for this instance.</returns>
        public override int GetHashCode() => NativeHashCode.GetHashCode(this);

        /// <summary>
        ///     Returns the string representation of this instance.
        /// </summary>
        /// <returns>The string representation of this instance.</returns>
        public override string ToString() => "NativeEpochCollectorScope";

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(NativeEpochCollectorScope left, NativeEpochCollectorScope right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(NativeEpochCollectorScope left, NativeEpochCollectorScope right) => !left.Equals(right);
    }
}