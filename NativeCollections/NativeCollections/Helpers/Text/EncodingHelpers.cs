using System;
using System.Runtime.CompilerServices;
using System.Text;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Encodes characters into a span of bytes.
    /// </summary>
    internal static class EncodingHelpers
    {
        /// <summary>
        ///     Encodes into a span of bytes a set of characters from the
        ///     specified read-only span if the destination is large enough.
        /// </summary>
        /// <param name="encoding">The encoding used to encode <paramref name="chars" /> into <paramref name="bytes" />.</param>
        /// <param name="chars">The span containing the set of characters to encode.</param>
        /// <param name="bytes">The byte span to hold the encoded bytes.</param>
        /// <param name="bytesWritten">
        ///     Upon successful completion of the operation, the number of bytes encoded into <paramref name="bytes" />.
        /// </param>
        /// <returns>
        ///     <see langword="true" /> if all of the characters were encoded into the destination;
        ///     <see langword="false" /> if the destination was too small to contain all the encoded bytes.
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     Thrown when the encoded byte count exceeds <see cref="int.MaxValue" /> in builds targeting .NET Standard 2.1 or
        ///     .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="NullReferenceException">Thrown if <paramref name="encoding" /> is null.</exception>
        /// <exception cref="EncoderFallbackException">
        ///     Thrown when an encoding fallback occurs and <paramref name="encoding" /> uses
        ///     <see cref="EncoderExceptionFallback" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool TryGetBytes(Encoding encoding, ReadOnlySpan<char> chars, Span<byte> bytes, out int bytesWritten)
        {
#if NET8_0_OR_GREATER
            return encoding.TryGetBytes(chars, bytes, out bytesWritten);
#else
            var required = encoding.GetByteCount(chars);
            if (required <= bytes.Length)
            {
                bytesWritten = encoding.GetBytes(chars, bytes);
                return true;
            }

            bytesWritten = 0;
            return false;
#endif
        }
    }
}