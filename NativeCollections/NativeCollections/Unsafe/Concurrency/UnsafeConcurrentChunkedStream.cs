using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Provides a stream that stores its data in a chain of fixed-size unmanaged
    ///     memory chunks and synchronizes access with an internal spin lock.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    [UnsafeCollection(FromType.None)]
    [BindingType(typeof(UnsafeChunkedStream))]
    public unsafe struct UnsafeConcurrentChunkedStream : IIsCreated, IDisposable, IEquatable<UnsafeConcurrentChunkedStream>
    {
        /// <summary>
        ///     Gets the handle to the underlying object.
        /// </summary>
        private UnsafeChunkedStream _handle;

        /// <summary>
        ///     Internal spin lock used to synchronize updates to the shared state.
        /// </summary>
        private UnsafeConcurrentSpinLock _spinLock;

        /// <summary>
        ///     Initializes a new instance of this class with the specified state.
        /// </summary>
        /// <param name="handle">The handle to the underlying object.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private UnsafeConcurrentChunkedStream(UnsafeChunkedStream handle)
        {
            _handle = handle;
            _spinLock = default;
        }

        /// <summary>
        ///     Creates a concurrent chunked stream with the specified chunk size and free-list limit.
        /// </summary>
        /// <param name="size">
        ///     The number of bytes each chunk can hold. Must be greater than zero.
        /// </param>
        /// <param name="maxFreeChunks">The maximum number of free chunks to retain. Must be non-negative.</param>
        /// <returns>A newly allocated concurrent chunked stream.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="size" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="size" /> is zero.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="maxFreeChunks" /> is negative.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when using the built-in native allocator and the required allocation size exceeds the maximum
        ///     native-sized signed value in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UnsafeConcurrentChunkedStream Create(int size, int maxFreeChunks) => new(UnsafeChunkedStream.Create(size, maxFreeChunks));

        /// <summary>
        ///     Gets a value that indicates whether this has been allocated or initialized.
        /// </summary>
        public readonly bool IsCreated => _handle.IsCreated;

        /// <summary>
        ///     Gets a value that indicates whether this is empty.
        /// </summary>
        /// <remarks>
        ///     This property is read without taking the internal lock, so the
        ///     value may be stale when it is observed concurrently.
        /// </remarks>
        public readonly bool IsEmpty => _handle.IsEmpty;

        /// <summary>
        ///     Gets the number of active chunks, excluding free chunks.
        /// </summary>
        /// <remarks>
        ///     A read ending at a chunk boundary can leave the consumed head chunk
        ///     in the active chain until a later read advances past it.
        ///     This property is read without taking the internal lock, so the
        ///     value may be stale when it is observed concurrently.
        /// </remarks>
        public readonly int Chunks => _handle.Chunks;

        /// <summary>
        ///     Gets the number of chunks that are currently free and available for reuse.
        /// </summary>
        /// <remarks>
        ///     This property is read without taking the internal lock, so the
        ///     value may be stale when it is observed concurrently.
        /// </remarks>
        public readonly int FreeChunks => _handle.FreeChunks;

        /// <summary>
        ///     Gets the maximum number of free chunks that can be retained before excess chunks are freed.
        /// </summary>
        public readonly int MaxFreeChunks => _handle.MaxFreeChunks;

        /// <summary>
        ///     Gets the number of bytes each chunk can hold.
        /// </summary>
        public readonly int Size => _handle.Size;

        /// <summary>
        ///     Gets the length in bytes of the stream.
        /// </summary>
        /// <remarks>
        ///     This property is read without taking the internal lock, so the
        ///     value may be stale when it is observed concurrently.
        /// </remarks>
        public readonly int Length => _handle.Length;

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public readonly bool Equals(UnsafeConcurrentChunkedStream other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public readonly override bool Equals(object? obj) => obj is UnsafeConcurrentChunkedStream other && other.Equals(this);

        /// <summary>
        ///     Returns the hash code for this instance.
        /// </summary>
        /// <returns>The hash code for this instance.</returns>
        public readonly override int GetHashCode() => NativeHashCode.GetHashCode(this);

        /// <summary>
        ///     Returns the string representation of this instance.
        /// </summary>
        /// <returns>The string representation of this instance.</returns>
        public readonly override string ToString() => "UnsafeConcurrentChunkedStream";

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(UnsafeConcurrentChunkedStream left, UnsafeConcurrentChunkedStream right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(UnsafeConcurrentChunkedStream left, UnsafeConcurrentChunkedStream right) => !left.Equals(right);

        /// <summary>
        ///     Performs application-defined tasks associated with
        ///     freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        public void Dispose() => _handle.Dispose();

        /// <summary>
        ///     Reads and removes bytes from the beginning of the stream.
        /// </summary>
        /// <param name="buffer">A pointer to the buffer that receives the bytes read from the stream.</param>
        /// <param name="length">The maximum number of bytes to read.</param>
        /// <returns>The number of bytes read.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="length" /> is negative.
        /// </exception>
        public int Read([MustNotSelfAlias] byte* buffer, int length)
        {
            using (_spinLock.EnterRefScope())
            {
                return _handle.Read(buffer, length);
            }
        }

        /// <summary>
        ///     Appends the specified bytes to the stream.
        /// </summary>
        /// <param name="buffer">A pointer to the buffer containing the bytes to write to the stream.</param>
        /// <param name="length">The number of bytes to write.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="length" /> is negative.
        /// </exception>
        /// <exception cref="IOException">
        ///     Thrown when the resulting stream length exceeds <see cref="int.MaxValue" /> bytes.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when appending bytes requires allocating an additional chunk and memory allocation fails
        ///     and the configured abort callback returns.
        /// </exception>
        public void Write([MustNotSelfAlias] byte* buffer, int length)
        {
            using (_spinLock.EnterRefScope())
            {
                _handle.Write(buffer, length);
            }
        }

        /// <summary>
        ///     Reads and removes bytes from the beginning of the stream.
        /// </summary>
        /// <param name="buffer">The buffer that receives the bytes read from the stream.</param>
        /// <returns>The number of bytes read.</returns>
        public int Read([MustNotSelfAlias] Span<byte> buffer)
        {
            using (_spinLock.EnterRefScope())
            {
                return _handle.Read(buffer);
            }
        }

        /// <summary>
        ///     Appends the specified bytes to the stream.
        /// </summary>
        /// <param name="buffer">The buffer containing the bytes to write to the stream.</param>
        /// <exception cref="IOException">
        ///     Thrown when the resulting stream length exceeds <see cref="int.MaxValue" /> bytes.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when appending bytes requires allocating an additional chunk and memory allocation fails
        ///     and the configured abort callback returns.
        /// </exception>
        public void Write([MustNotSelfAlias] ReadOnlySpan<byte> buffer)
        {
            using (_spinLock.EnterRefScope())
            {
                _handle.Write(buffer);
            }
        }

        /// <summary>
        ///     Discards up to <paramref name="length" /> bytes from the start of this stream without
        ///     copying them anywhere, and returns the number of bytes discarded.
        /// </summary>
        /// <param name="length">The maximum number of bytes to discard.</param>
        /// <returns>
        ///     The number of bytes discarded, which is <paramref name="length" /> limited by the
        ///     number of bytes currently buffered.
        /// </returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="length" /> is negative.
        /// </exception>
        /// <remarks>
        ///     An empty stream retains one active chunk.
        /// </remarks>
        public int Read(int length)
        {
            using (_spinLock.EnterRefScope())
            {
                return _handle.Read(length);
            }
        }

        /// <summary>
        ///     Increases the length of this stream by the specified number of bytes without writing any data.
        /// </summary>
        /// <param name="length">The number of bytes to add to the stream length.</param>
        /// <exception cref="IOException">
        ///     Thrown when the resulting stream length exceeds <see cref="int.MaxValue" /> bytes.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="length" /> is negative.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when appending bytes requires allocating an additional chunk and memory allocation fails
        ///     and the configured abort callback returns.
        /// </exception>
        /// <remarks>
        ///     The newly exposed bytes are not guaranteed to be zero.
        /// </remarks>
        public void Write(int length)
        {
            using (_spinLock.EnterRefScope())
            {
                _handle.Write(length);
            }
        }

        /// <summary>
        ///     Ensures that this retains at least the specified number of free chunks, up to the configured maximum.
        /// </summary>
        /// <param name="capacity">The minimum number of free chunks to retain.</param>
        /// <returns>The number of free chunks retained by this.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="capacity" /> is negative.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when the requested free-chunk capacity, limited by <see cref="MaxFreeChunks" />, exceeds the
        ///     number of currently retained free chunks and memory allocation fails and the configured abort callback returns.
        /// </exception>
        public int EnsureCapacity(int capacity)
        {
            using (_spinLock.EnterRefScope())
            {
                return _handle.EnsureCapacity(capacity);
            }
        }

        /// <summary>
        ///     Releases all free chunks from this.
        /// </summary>
        /// <returns>The number of free chunks retained.</returns>
        public int TrimExcess()
        {
            using (_spinLock.EnterRefScope())
            {
                _handle.TrimExcess();
                return 0;
            }
        }

        /// <summary>
        ///     Trims the retained free-chunk capacity of this to the specified number of chunks.
        /// </summary>
        /// <param name="capacity">The maximum number of free chunks to retain.</param>
        /// <returns>The number of free chunks retained.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="capacity" /> is negative.
        /// </exception>
        public int TrimExcess(int capacity)
        {
            using (_spinLock.EnterRefScope())
            {
                return _handle.TrimExcess(capacity);
            }
        }

        /// <summary>
        ///     Copies up to the specified number of bytes from this. The actual number of copied bytes
        ///     is limited by the span's length, the specified count, and the current length of this.
        /// </summary>
        /// <param name="buffer">The destination span to which bytes are copied.</param>
        /// <param name="count">The maximum number of bytes to copy. Must be non-negative.</param>
        /// <returns>The actual number of bytes copied from this.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="count" /> is negative.</exception>
        public int CopyTo([MustNotSelfAlias] Span<byte> buffer, int count)
        {
            using (_spinLock.EnterRefScope())
            {
                return _handle.CopyTo(buffer, count);
            }
        }

        /// <summary>
        ///     Copies all bytes from this into a destination span. The span
        ///     must have a length at least equal to the current length of this.
        /// </summary>
        /// <param name="buffer">The destination span to which all bytes are copied.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="buffer" /> has insufficient length to hold all the bytes of this.
        /// </exception>
        public void CopyTo([MustNotSelfAlias] Span<byte> buffer)
        {
            using (_spinLock.EnterRefScope())
            {
                _handle.CopyTo(buffer);
            }
        }
    }
}