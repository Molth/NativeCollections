using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Formats values into byte spans as UTF-8.
    /// </summary>
    internal static unsafe class Utf8FormatHelpers
    {
        /// <summary>
        ///     Formats the specified value into the destination byte span as UTF-8.
        ///     If the destination is too small, the method returns <see langword="false" />.
        ///     The destination may have been partially written.
        /// </summary>
        /// <param name="value">The value to format.</param>
        /// <param name="destination">The buffer to receive the formatted bytes.</param>
        /// <param name="bytesWritten">
        ///     When this method returns, the number of bytes written to <paramref name="destination" />.
        /// </param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <typeparam name="T">The type of the value to format.</typeparam>
        /// <returns>
        ///     <see langword="true" /> if the value was formatted into the destination;
        ///     otherwise, <see langword="false" /> if the destination was too small.
        /// </returns>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the formatted value exceeds <see cref="int.MaxValue" /> in builds
        ///     targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when UTF-16 span formatting requires more than <see cref="int.MaxValue" /> characters in builds targeting
        ///     .NET 6 or later.
        /// </exception>
        /// <remarks>
        ///     Character-sequence values (<see cref="string" />, <see cref="ArraySegment{T}" /> of
        ///     <see cref="char" />, <see cref="ReadOnlyMemory{T}" /> and <see cref="Memory{T}" /> of
        ///     <see cref="char" />, and their nullable forms) are written as their UTF-8 content;
        ///     <paramref name="format" /> is ignored for them.
        /// </remarks>
        public static bool TryFormat<T>(T? value, Span<byte> destination, out int bytesWritten, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            if (typeof(T) == typeof(string))
            {
                var obj = Unsafe.As<T?, string?>(ref value);
                if (obj == null)
                {
                    bytesWritten = 0;
                    return true;
                }

                return TryGetBytes(obj.AsSpan(), destination, out bytesWritten);
            }

            if (typeof(T) == typeof(ArraySegment<char>))
            {
                var obj = Unsafe.As<T, ArraySegment<char>>(ref value!);
                return TryGetBytes(obj.AsSpan(), destination, out bytesWritten);
            }

            if (typeof(T) == typeof(ReadOnlyMemory<char>))
            {
                var obj = Unsafe.As<T, ReadOnlyMemory<char>>(ref value!);
                return TryGetBytes(obj.Span, destination, out bytesWritten);
            }

            if (typeof(T) == typeof(Memory<char>))
            {
                var obj = Unsafe.As<T, Memory<char>>(ref value!);
                return TryGetBytes(obj.Span, destination, out bytesWritten);
            }

            if (typeof(T) == typeof(bool))
                return TryGetBytes(Unsafe.As<T, bool>(ref value!).ToString().AsSpan(), destination, out bytesWritten);

            if (typeof(T) == typeof(decimal))
                return TryFormatUtf8(Unsafe.As<T, decimal>(ref value!), destination, out bytesWritten, format, provider);

            if (typeof(T) == typeof(DateTime))
                return TryFormatUtf8(Unsafe.As<T, DateTime>(ref value!), destination, out bytesWritten, format, provider);

            if (typeof(T) == typeof(byte))
                return TryFormatUtf8(Unsafe.As<T, byte>(ref value!), destination, out bytesWritten, format, provider);

            if (typeof(T) == typeof(DateTimeOffset))
                return TryFormatUtf8(Unsafe.As<T, DateTimeOffset>(ref value!), destination, out bytesWritten, format, provider);

            if (typeof(T) == typeof(double))
                return TryFormatUtf8(Unsafe.As<T, double>(ref value!), destination, out bytesWritten, format, provider);

            if (typeof(T) == typeof(Guid))
                return TryFormatUtf8(Unsafe.As<T, Guid>(ref value!), destination, out bytesWritten, format, provider);

#if NET5_0_OR_GREATER
            if (typeof(T) == typeof(Half))
                return TryFormatUtf8(Unsafe.As<T, Half>(ref value!), destination, out bytesWritten, format, provider);
#endif

            if (typeof(T) == typeof(short))
                return TryFormatUtf8(Unsafe.As<T, short>(ref value!), destination, out bytesWritten, format, provider);

            if (typeof(T) == typeof(int))
                return TryFormatUtf8(Unsafe.As<T, int>(ref value!), destination, out bytesWritten, format, provider);

            if (typeof(T) == typeof(long))
                return TryFormatUtf8(Unsafe.As<T, long>(ref value!), destination, out bytesWritten, format, provider);

            if (typeof(T) == typeof(sbyte))
                return TryFormatUtf8(Unsafe.As<T, sbyte>(ref value!), destination, out bytesWritten, format, provider);

            if (typeof(T) == typeof(float))
                return TryFormatUtf8(Unsafe.As<T, float>(ref value!), destination, out bytesWritten, format, provider);

            if (typeof(T) == typeof(TimeSpan))
                return TryFormatUtf8(Unsafe.As<T, TimeSpan>(ref value!), destination, out bytesWritten, format, provider);

            if (typeof(T) == typeof(ushort))
                return TryFormatUtf8(Unsafe.As<T, ushort>(ref value!), destination, out bytesWritten, format, provider);

            if (typeof(T) == typeof(uint))
                return TryFormatUtf8(Unsafe.As<T, uint>(ref value!), destination, out bytesWritten, format, provider);

            if (typeof(T) == typeof(ulong))
                return TryFormatUtf8(Unsafe.As<T, ulong>(ref value!), destination, out bytesWritten, format, provider);

            if (typeof(T) == typeof(nint))
                return Environment.Is64BitProcess ? TryFormatUtf8(Unsafe.As<T, long>(ref value!), destination, out bytesWritten, format, provider) : TryFormatUtf8(Unsafe.As<T, int>(ref value!), destination, out bytesWritten, format, provider);

            if (typeof(T) == typeof(nuint))
                return Environment.Is64BitProcess ? TryFormatUtf8(Unsafe.As<T, ulong>(ref value!), destination, out bytesWritten, format, provider) : TryFormatUtf8(Unsafe.As<T, uint>(ref value!), destination, out bytesWritten, format, provider);

            if (typeof(T) == typeof(Version))
            {
                var obj = Unsafe.As<T?, Version?>(ref value);
                if (obj == null)
                {
                    bytesWritten = 0;
                    return true;
                }

                return TryFormatUtf8(obj, destination, out bytesWritten, format, provider);
            }

            if (typeof(T) == typeof(ArraySegment<char>?))
            {
                var nullable = Unsafe.As<T?, ArraySegment<char>?>(ref value);
                if (!nullable.HasValue)
                {
                    bytesWritten = 0;
                    return true;
                }

                return TryGetBytes(nullable.GetValueOrDefault().AsSpan(), destination, out bytesWritten);
            }

            if (typeof(T) == typeof(ReadOnlyMemory<char>?))
            {
                var nullable = Unsafe.As<T?, ReadOnlyMemory<char>?>(ref value);
                if (!nullable.HasValue)
                {
                    bytesWritten = 0;
                    return true;
                }

                return TryGetBytes(nullable.GetValueOrDefault().Span, destination, out bytesWritten);
            }

            if (typeof(T) == typeof(Memory<char>?))
            {
                var nullable = Unsafe.As<T?, Memory<char>?>(ref value);
                if (!nullable.HasValue)
                {
                    bytesWritten = 0;
                    return true;
                }

                return TryGetBytes(nullable.GetValueOrDefault().Span, destination, out bytesWritten);
            }

            if (typeof(T) == typeof(bool?))
            {
                var nullable = Unsafe.As<T?, bool?>(ref value);
                if (!nullable.HasValue)
                {
                    bytesWritten = 0;
                    return true;
                }

                return TryGetBytes(nullable.GetValueOrDefault().ToString().AsSpan(), destination, out bytesWritten);
            }

            if (typeof(T) == typeof(decimal?))
            {
                var nullable = Unsafe.As<T?, decimal?>(ref value);
                if (!nullable.HasValue)
                {
                    bytesWritten = 0;
                    return true;
                }

                return TryFormatUtf8(nullable.GetValueOrDefault(), destination, out bytesWritten, format, provider);
            }

            if (typeof(T) == typeof(DateTime?))
            {
                var nullable = Unsafe.As<T?, DateTime?>(ref value);
                if (!nullable.HasValue)
                {
                    bytesWritten = 0;
                    return true;
                }

                return TryFormatUtf8(nullable.GetValueOrDefault(), destination, out bytesWritten, format, provider);
            }

            if (typeof(T) == typeof(byte?))
            {
                var nullable = Unsafe.As<T?, byte?>(ref value);
                if (!nullable.HasValue)
                {
                    bytesWritten = 0;
                    return true;
                }

                return TryFormatUtf8(nullable.GetValueOrDefault(), destination, out bytesWritten, format, provider);
            }

            if (typeof(T) == typeof(DateTimeOffset?))
            {
                var nullable = Unsafe.As<T?, DateTimeOffset?>(ref value);
                if (!nullable.HasValue)
                {
                    bytesWritten = 0;
                    return true;
                }

                return TryFormatUtf8(nullable.GetValueOrDefault(), destination, out bytesWritten, format, provider);
            }

            if (typeof(T) == typeof(double?))
            {
                var nullable = Unsafe.As<T?, double?>(ref value);
                if (!nullable.HasValue)
                {
                    bytesWritten = 0;
                    return true;
                }

                return TryFormatUtf8(nullable.GetValueOrDefault(), destination, out bytesWritten, format, provider);
            }

            if (typeof(T) == typeof(Guid?))
            {
                var nullable = Unsafe.As<T?, Guid?>(ref value);
                if (!nullable.HasValue)
                {
                    bytesWritten = 0;
                    return true;
                }

                return TryFormatUtf8(nullable.GetValueOrDefault(), destination, out bytesWritten, format, provider);
            }

#if NET5_0_OR_GREATER
            if (typeof(T) == typeof(Half?))
            {
                var nullable = Unsafe.As<T?, Half?>(ref value);
                if (!nullable.HasValue)
                {
                    bytesWritten = 0;
                    return true;
                }

                return TryFormatUtf8(nullable.GetValueOrDefault(), destination, out bytesWritten, format, provider);
            }
#endif

            if (typeof(T) == typeof(short?))
            {
                var nullable = Unsafe.As<T?, short?>(ref value);
                if (!nullable.HasValue)
                {
                    bytesWritten = 0;
                    return true;
                }

                return TryFormatUtf8(nullable.GetValueOrDefault(), destination, out bytesWritten, format, provider);
            }

            if (typeof(T) == typeof(int?))
            {
                var nullable = Unsafe.As<T?, int?>(ref value);
                if (!nullable.HasValue)
                {
                    bytesWritten = 0;
                    return true;
                }

                return TryFormatUtf8(nullable.GetValueOrDefault(), destination, out bytesWritten, format, provider);
            }

            if (typeof(T) == typeof(long?))
            {
                var nullable = Unsafe.As<T?, long?>(ref value);
                if (!nullable.HasValue)
                {
                    bytesWritten = 0;
                    return true;
                }

                return TryFormatUtf8(nullable.GetValueOrDefault(), destination, out bytesWritten, format, provider);
            }

            if (typeof(T) == typeof(sbyte?))
            {
                var nullable = Unsafe.As<T?, sbyte?>(ref value);
                if (!nullable.HasValue)
                {
                    bytesWritten = 0;
                    return true;
                }

                return TryFormatUtf8(nullable.GetValueOrDefault(), destination, out bytesWritten, format, provider);
            }

            if (typeof(T) == typeof(float?))
            {
                var nullable = Unsafe.As<T?, float?>(ref value);
                if (!nullable.HasValue)
                {
                    bytesWritten = 0;
                    return true;
                }

                return TryFormatUtf8(nullable.GetValueOrDefault(), destination, out bytesWritten, format, provider);
            }

            if (typeof(T) == typeof(TimeSpan?))
            {
                var nullable = Unsafe.As<T?, TimeSpan?>(ref value);
                if (!nullable.HasValue)
                {
                    bytesWritten = 0;
                    return true;
                }

                return TryFormatUtf8(nullable.GetValueOrDefault(), destination, out bytesWritten, format, provider);
            }

            if (typeof(T) == typeof(ushort?))
            {
                var nullable = Unsafe.As<T?, ushort?>(ref value);
                if (!nullable.HasValue)
                {
                    bytesWritten = 0;
                    return true;
                }

                return TryFormatUtf8(nullable.GetValueOrDefault(), destination, out bytesWritten, format, provider);
            }

            if (typeof(T) == typeof(uint?))
            {
                var nullable = Unsafe.As<T?, uint?>(ref value);
                if (!nullable.HasValue)
                {
                    bytesWritten = 0;
                    return true;
                }

                return TryFormatUtf8(nullable.GetValueOrDefault(), destination, out bytesWritten, format, provider);
            }

            if (typeof(T) == typeof(ulong?))
            {
                var nullable = Unsafe.As<T?, ulong?>(ref value);
                if (!nullable.HasValue)
                {
                    bytesWritten = 0;
                    return true;
                }

                return TryFormatUtf8(nullable.GetValueOrDefault(), destination, out bytesWritten, format, provider);
            }

            if (typeof(T) == typeof(nint?))
            {
                var nullable = Unsafe.As<T?, nint?>(ref value);
                if (!nullable.HasValue)
                {
                    bytesWritten = 0;
                    return true;
                }

                return Environment.Is64BitProcess ? TryFormatUtf8(I64.FromIsizeUnchecked(nullable.GetValueOrDefault()), destination, out bytesWritten, format, provider) : TryFormatUtf8(I32.FromIsizeUnchecked(nullable.GetValueOrDefault()), destination, out bytesWritten, format, provider);
            }

            if (typeof(T) == typeof(nuint?))
            {
                var nullable = Unsafe.As<T?, nuint?>(ref value);
                if (!nullable.HasValue)
                {
                    bytesWritten = 0;
                    return true;
                }

                return Environment.Is64BitProcess ? TryFormatUtf8(U64.FromUsizeUnchecked(nullable.GetValueOrDefault()), destination, out bytesWritten, format, provider) : TryFormatUtf8(U32.FromUsizeUnchecked(nullable.GetValueOrDefault()), destination, out bytesWritten, format, provider);
            }

            return TryFormatFallback(value, destination, out bytesWritten, format, provider);
        }

        /// <summary>
        ///     Formats the specified value as UTF-8 using the fallback formatting paths. Formatting
        ///     is attempted with the UTF-8 span-formattable (.NET 8+ targets) and span-formattable (.NET 6+ targets) interfaces,
        ///     then with
        ///     <see cref="IFormattable" />, and finally with the string representation of the value.
        /// </summary>
        /// <param name="value">The value to format.</param>
        /// <param name="destination">The buffer to receive the formatted bytes.</param>
        /// <param name="bytesWritten">
        ///     When this method returns, the number of bytes written to <paramref name="destination" />.
        /// </param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <typeparam name="T">The type of the value to format.</typeparam>
        /// <returns>
        ///     <see langword="true" /> if the value was formatted into the destination;
        ///     otherwise, <see langword="false" /> if the destination was too small.
        /// </returns>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the formatted value exceeds <see cref="int.MaxValue" /> in builds
        ///     targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when UTF-16 span formatting requires more than <see cref="int.MaxValue" /> characters in builds targeting
        ///     .NET 6 or later.
        /// </exception>
        /// <remarks>
        ///     When <paramref name="format" /> is empty, <see langword="null" /> is passed as the
        ///     format string to <see cref="IFormattable" /> so that the value uses its default formatting.
        /// </remarks>
        [SkipLocalsInit]
        private static bool TryFormatFallback<T>(T? value, Span<byte> destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider? provider)
        {
#if NET8_0_OR_GREATER
            if (value is IUtf8SpanFormattable utf8SpanFormattable)
                return utf8SpanFormattable.TryFormat(destination, out bytesWritten, format, provider);
#endif

#if NET6_0_OR_GREATER
            if (value is ISpanFormattable spanFormattable)
            {
                using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
                {
                    temp.AppendFormattable(spanFormattable, format, provider);
                    return TryGetBytes(temp.Text, destination, out bytesWritten);
                }
            }
#endif

            var result = value is IFormattable formattable ? formattable.ToString(format.IsEmpty ? null : format.ToString(), provider) : value?.ToString();
            var obj = (result ?? "").AsSpan();
            return TryGetBytes(obj, destination, out bytesWritten);
        }

        /// <summary>
        ///     Formats the specified value into the destination byte span as UTF-8.
        ///     If the destination is too small, the method returns <see langword="false" />.
        ///     The destination may have been partially written.
        /// </summary>
        /// <param name="value">The value to format.</param>
        /// <param name="destination">The buffer to receive the formatted bytes.</param>
        /// <param name="bytesWritten">
        ///     When this method returns, the number of bytes written to <paramref name="destination" />.
        /// </param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <typeparam name="T">The type of the value to format.</typeparam>
        /// <returns>
        ///     <see langword="true" /> if the value was formatted into the destination;
        ///     otherwise, <see langword="false" /> if the destination was too small.
        /// </returns>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the formatted value exceeds <see cref="int.MaxValue" /> in builds
        ///     targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        [SkipLocalsInit]
        private static bool TryFormatUtf8<T>(T value, Span<byte> destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider? provider)
#if NET8_0_OR_GREATER
            where T : IUtf8SpanFormattable
#elif NET6_0_OR_GREATER
            where T : ISpanFormattable
#endif
        {
#if NET8_0_OR_GREATER
            return value.TryFormat(destination, out bytesWritten, format, provider);
#else
            using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
            {
#if NET6_0_OR_GREATER
                temp.AppendFormattable(value, format, provider);
#else
                temp.AppendFormat(value, format, provider);
#endif

                return TryGetBytes(temp.Text, destination, out bytesWritten);
            }
#endif
        }

        /// <summary>
        ///     Encodes into a span of bytes a set of characters from the
        ///     specified read-only span if the destination is large enough.
        /// </summary>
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
        ///     Thrown when the UTF-8 byte count of <paramref name="chars" /> exceeds <see cref="int.MaxValue" /> in
        ///     builds targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool TryGetBytes(ReadOnlySpan<char> chars, Span<byte> bytes, out int bytesWritten) => EncodingHelpers.TryGetBytes(Encoding.UTF8, chars, bytes, out bytesWritten);

        /// <summary>
        ///     Represents a 2‑byte structure used for unaligned memory operations.
        /// </summary>
        [StructLayout(LayoutKind.Sequential, Size = 2)]
        public readonly struct DummyBytes2
        {
            /// <summary>
            ///     Padding byte used for alignment calculation.
            /// </summary>
            private readonly byte _dummy;
        }

        /// <summary>
        ///     Represents a 3‑byte structure used for unaligned memory operations.
        /// </summary>
        [StructLayout(LayoutKind.Sequential, Size = 3)]
        public readonly struct DummyBytes3
        {
            /// <summary>
            ///     Padding byte used for alignment calculation.
            /// </summary>
            private readonly byte _dummy;
        }
    }
}