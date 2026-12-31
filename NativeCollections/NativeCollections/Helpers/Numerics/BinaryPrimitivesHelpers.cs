using System;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Provides unaligned little-endian read and write operations for primitive values in byte memory.
    /// </summary>
    internal static class BinaryPrimitivesHelpers
    {
        /// <summary>
        ///     Reads a <see cref="UInt32" /> from the specified byte offset in little-endian order.
        /// </summary>
        /// <param name="source">
        ///     The byte span to read from.
        ///     It must contain at least 4 bytes starting at <paramref name="start" />.
        /// </param>
        /// <param name="start">The zero-based byte offset of the value to read.</param>
        /// <returns>The value read in little-endian order.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="start" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="start" /> is greater than the length of <paramref name="source" />.
        /// </exception>
        /// <remarks>
        ///     The bytes are interpreted as little-endian on every platform, and the read does not require
        ///     alignment. Only <paramref name="start" /> is validated when slicing; the remaining length is not
        ///     checked. If the span ends before 4 bytes have been read, the read extends past the span, which is
        ///     undefined behavior and may fault.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint ReadU32Le(ReadOnlySpan<byte> source, int start) => ReadU32Le(ref MemoryMarshal.GetReference(source.Slice(start)));

        /// <summary>
        ///     Reads a <see cref="UInt64" /> from the specified byte offset in little-endian order.
        /// </summary>
        /// <param name="source">
        ///     The byte span to read from.
        ///     It must contain at least 8 bytes starting at <paramref name="start" />.
        /// </param>
        /// <param name="start">The zero-based byte offset of the value to read.</param>
        /// <returns>The value read in little-endian order.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="start" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="start" /> is greater than the length of <paramref name="source" />.
        /// </exception>
        /// <remarks>
        ///     The bytes are interpreted as little-endian on every platform, and the read does not require
        ///     alignment. Only <paramref name="start" /> is validated when slicing; the remaining length is not
        ///     checked. If the span ends before 8 bytes have been read, the read extends past the span, which is
        ///     undefined behavior and may fault.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong ReadU64Le(ReadOnlySpan<byte> source, int start) => ReadU64Le(ref MemoryMarshal.GetReference(source.Slice(start)));

        /// <summary>
        ///     Reads an unaligned <see cref="UInt32" /> in little-endian order.
        /// </summary>
        /// <param name="source">The first of 4 readable bytes.</param>
        /// <returns>The value read in little-endian order.</returns>
        /// <remarks>
        ///     The read does not require alignment. The source is not validated, so callers must ensure that at
        ///     least 4 readable bytes are available. Otherwise, the result is undefined and the read may fault.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint ReadU32Le(ref byte source)
        {
            var result = Unsafe.ReadUnaligned<uint>(ref source);
            if (BitConverter.IsLittleEndian)
                return result;

            return BinaryPrimitives.ReverseEndianness(result);
        }

        /// <summary>
        ///     Writes an unaligned <see cref="UInt32" /> in little-endian order.
        /// </summary>
        /// <param name="destination">The first of 4 writable bytes.</param>
        /// <param name="value">The value to write.</param>
        /// <remarks>
        ///     The write does not require alignment. The destination is not validated, so callers must ensure that
        ///     at least 4 writable bytes are available. Otherwise, the result is undefined and the write may fault.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void WriteU32Le(ref byte destination, uint value) => Unsafe.WriteUnaligned(ref destination, BitConverter.IsLittleEndian ? value : BinaryPrimitives.ReverseEndianness(value));

        /// <summary>
        ///     Reads an unaligned <see cref="UInt64" /> in little-endian order.
        /// </summary>
        /// <param name="source">The first of 8 readable bytes.</param>
        /// <returns>The value read in little-endian order.</returns>
        /// <remarks>
        ///     The read does not require alignment. The source is not validated, so callers must ensure that at
        ///     least 8 readable bytes are available. Otherwise, the result is undefined and the read may fault.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong ReadU64Le(ref byte source)
        {
            var result = Unsafe.ReadUnaligned<ulong>(ref source);
            if (BitConverter.IsLittleEndian)
                return result;

            return BinaryPrimitives.ReverseEndianness(result);
        }

        /// <summary>
        ///     Reads an unaligned <see cref="nuint" /> in little-endian order.
        /// </summary>
        /// <param name="source">
        ///     The first byte of the value to read. Four bytes are read on a 32-bit process and eight bytes on a
        ///     64-bit process.
        /// </param>
        /// <returns>The value read in little-endian order.</returns>
        /// <remarks>
        ///     The bytes are interpreted as little-endian on every platform, and the read does not require
        ///     alignment. The source is not validated, so callers must ensure that a complete native-sized value is
        ///     readable. Otherwise, the result is undefined and the read may fault.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static nuint ReadUsizeLe(ref byte source) => Environment.Is64BitProcess ? Usize.FromU64Unchecked(ReadU64Le(ref source)) : Usize.FromU32Unchecked(ReadU32Le(ref source));
    }
}