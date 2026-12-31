using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace NativeCollections
{
    public static partial class UnsafeStringBuilderExtensions
    {
        /// <summary>
        ///     Appends the string returned by processing a composite format string, which contains zero or more
        ///     format items, to this instance as UTF-8 encoded bytes. Each format item is replaced
        ///     by the string representation of a corresponding argument.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted string as UTF-8 encoded bytes.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <param name="format">The composite format string.</param>
        /// <param name="arg0">The argument to format.</param>
        /// <typeparam name="T0">The type of the first argument to format.</typeparam>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> contains an unescaped closing brace followed by a different character.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the argument index must
        ///     begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an argument index of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the alignment magnitude
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an alignment magnitude of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     argument index and any trailing spaces, where an alignment field, format specifier, or closing brace
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     alignment field and any trailing spaces, where a format specifier or closing brace must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format specifier in <paramref name="format" /> contains an opening brace.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> ends before a brace or format item can be completed.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when the index of a format item is greater than or equal to the number of arguments supplied.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when managed memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when no custom formatter is obtained and a format specifier is invalid for the argument being formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and a format specifier is invalid for the argument being formatted during fallback formatting.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of a literal segment exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of an argument formatted to UTF-8
        ///     instead of being appended directly as a character sequence exceeds <see cref="int.MaxValue" /> in builds
        ///     targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of a non-left-justified argument
        ///     supplied as a string, a character array segment, or character memory exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns non-null text,
        ///     and the UTF-8 byte count of that text exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />,
        ///     and the UTF-8 byte count of the text produced by fallback formatting exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public static void AppendFormat<T0>(in this UnsafeStringBuilder<byte> builder, IFormatProvider? provider, [MustNotSelfAlias] [StringSyntax(StringSyntaxAttribute.CompositeFormat)] ReadOnlySpan<char> format, T0 arg0)
        {
            ref var builderRef = ref builder.AsRef();
            var customFormatter = (ICustomFormatter?)provider?.GetFormat(typeof(ICustomFormatter));
            string? itemFormat = null;
            var position = 0;
            while (true)
            {
                if (!ParseFormat(ref builderRef, format, ref position, out var width, out var leftJustify, out var itemFormatSpan1, out var index))
                    return;

                if (U32.FromI32Unchecked(index) >= 1U)
                    ThrowHelpers.ThrowFormatIndexOutOfRange();

                var itemFormatSpan2 = MemoryMarshal.CreateReadOnlySpan(ref MemoryMarshal.GetReference(itemFormatSpan1), itemFormatSpan1.Length);
                Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg0, width, leftJustify);
            }
        }

        /// <summary>
        ///     Appends the string returned by processing a composite format string, which contains zero or more
        ///     format items, to this instance as UTF-8 encoded bytes. Each format item is replaced
        ///     by the string representation of a corresponding argument.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted string as UTF-8 encoded bytes.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <param name="format">The composite format string.</param>
        /// <param name="arg0">The argument to format.</param>
        /// <param name="arg1">The argument to format.</param>
        /// <typeparam name="T0">The type of the first argument to format.</typeparam>
        /// <typeparam name="T1">The type of the second argument to format.</typeparam>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> contains an unescaped closing brace followed by a different character.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the argument index must
        ///     begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an argument index of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the alignment magnitude
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an alignment magnitude of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     argument index and any trailing spaces, where an alignment field, format specifier, or closing brace
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     alignment field and any trailing spaces, where a format specifier or closing brace must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format specifier in <paramref name="format" /> contains an opening brace.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> ends before a brace or format item can be completed.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when the index of a format item is greater than or equal to the number of arguments supplied.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when managed memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when no custom formatter is obtained and a format specifier is invalid for the argument being formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and a format specifier is invalid for the argument being formatted during fallback formatting.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of a literal segment exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of an argument formatted to UTF-8
        ///     instead of being appended directly as a character sequence exceeds <see cref="int.MaxValue" /> in builds
        ///     targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of a non-left-justified argument
        ///     supplied as a string, a character array segment, or character memory exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns non-null text,
        ///     and the UTF-8 byte count of that text exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />,
        ///     and the UTF-8 byte count of the text produced by fallback formatting exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public static void AppendFormat<T0, T1>(in this UnsafeStringBuilder<byte> builder, IFormatProvider? provider, [MustNotSelfAlias] [StringSyntax(StringSyntaxAttribute.CompositeFormat)] ReadOnlySpan<char> format, T0 arg0, T1 arg1)
        {
            ref var builderRef = ref builder.AsRef();
            var customFormatter = (ICustomFormatter?)provider?.GetFormat(typeof(ICustomFormatter));
            string? itemFormat = null;
            var position = 0;
            while (true)
            {
                if (!ParseFormat(ref builderRef, format, ref position, out var width, out var leftJustify, out var itemFormatSpan1, out var index))
                    return;

                if (U32.FromI32Unchecked(index) >= 2U)
                    ThrowHelpers.ThrowFormatIndexOutOfRange();

                var itemFormatSpan2 = MemoryMarshal.CreateReadOnlySpan(ref MemoryMarshal.GetReference(itemFormatSpan1), itemFormatSpan1.Length);
                switch (index)
                {
                    case 0:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg0, width, leftJustify);
                        break;

                    case 1:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg1, width, leftJustify);
                        break;
                }
            }
        }

        /// <summary>
        ///     Appends the string returned by processing a composite format string, which contains zero or more
        ///     format items, to this instance as UTF-8 encoded bytes. Each format item is replaced
        ///     by the string representation of a corresponding argument.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted string as UTF-8 encoded bytes.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <param name="format">The composite format string.</param>
        /// <param name="arg0">The argument to format.</param>
        /// <param name="arg1">The argument to format.</param>
        /// <param name="arg2">The argument to format.</param>
        /// <typeparam name="T0">The type of the first argument to format.</typeparam>
        /// <typeparam name="T1">The type of the second argument to format.</typeparam>
        /// <typeparam name="T2">The type of the third argument to format.</typeparam>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> contains an unescaped closing brace followed by a different character.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the argument index must
        ///     begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an argument index of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the alignment magnitude
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an alignment magnitude of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     argument index and any trailing spaces, where an alignment field, format specifier, or closing brace
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     alignment field and any trailing spaces, where a format specifier or closing brace must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format specifier in <paramref name="format" /> contains an opening brace.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> ends before a brace or format item can be completed.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when the index of a format item is greater than or equal to the number of arguments supplied.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when managed memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when no custom formatter is obtained and a format specifier is invalid for the argument being formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and a format specifier is invalid for the argument being formatted during fallback formatting.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of a literal segment exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of an argument formatted to UTF-8
        ///     instead of being appended directly as a character sequence exceeds <see cref="int.MaxValue" /> in builds
        ///     targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of a non-left-justified argument
        ///     supplied as a string, a character array segment, or character memory exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns non-null text,
        ///     and the UTF-8 byte count of that text exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />,
        ///     and the UTF-8 byte count of the text produced by fallback formatting exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public static void AppendFormat<T0, T1, T2>(in this UnsafeStringBuilder<byte> builder, IFormatProvider? provider, [MustNotSelfAlias] [StringSyntax(StringSyntaxAttribute.CompositeFormat)] ReadOnlySpan<char> format, T0 arg0, T1 arg1, T2 arg2)
        {
            ref var builderRef = ref builder.AsRef();
            var customFormatter = (ICustomFormatter?)provider?.GetFormat(typeof(ICustomFormatter));
            string? itemFormat = null;
            var position = 0;
            while (true)
            {
                if (!ParseFormat(ref builderRef, format, ref position, out var width, out var leftJustify, out var itemFormatSpan1, out var index))
                    return;

                if (U32.FromI32Unchecked(index) >= 3U)
                    ThrowHelpers.ThrowFormatIndexOutOfRange();

                var itemFormatSpan2 = MemoryMarshal.CreateReadOnlySpan(ref MemoryMarshal.GetReference(itemFormatSpan1), itemFormatSpan1.Length);
                switch (index)
                {
                    case 0:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg0, width, leftJustify);
                        break;

                    case 1:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg1, width, leftJustify);
                        break;

                    case 2:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg2, width, leftJustify);
                        break;
                }
            }
        }

        /// <summary>
        ///     Appends the string returned by processing a composite format string, which contains zero or more
        ///     format items, to this instance as UTF-8 encoded bytes. Each format item is replaced
        ///     by the string representation of a corresponding argument.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted string as UTF-8 encoded bytes.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <param name="format">The composite format string.</param>
        /// <param name="arg0">The argument to format.</param>
        /// <param name="arg1">The argument to format.</param>
        /// <param name="arg2">The argument to format.</param>
        /// <param name="arg3">The argument to format.</param>
        /// <typeparam name="T0">The type of the first argument to format.</typeparam>
        /// <typeparam name="T1">The type of the second argument to format.</typeparam>
        /// <typeparam name="T2">The type of the third argument to format.</typeparam>
        /// <typeparam name="T3">The type of the fourth argument to format.</typeparam>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> contains an unescaped closing brace followed by a different character.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the argument index must
        ///     begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an argument index of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the alignment magnitude
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an alignment magnitude of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     argument index and any trailing spaces, where an alignment field, format specifier, or closing brace
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     alignment field and any trailing spaces, where a format specifier or closing brace must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format specifier in <paramref name="format" /> contains an opening brace.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> ends before a brace or format item can be completed.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when the index of a format item is greater than or equal to the number of arguments supplied.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when managed memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when no custom formatter is obtained and a format specifier is invalid for the argument being formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and a format specifier is invalid for the argument being formatted during fallback formatting.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of a literal segment exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of an argument formatted to UTF-8
        ///     instead of being appended directly as a character sequence exceeds <see cref="int.MaxValue" /> in builds
        ///     targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of a non-left-justified argument
        ///     supplied as a string, a character array segment, or character memory exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns non-null text,
        ///     and the UTF-8 byte count of that text exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />,
        ///     and the UTF-8 byte count of the text produced by fallback formatting exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public static void AppendFormat<T0, T1, T2, T3>(in this UnsafeStringBuilder<byte> builder, IFormatProvider? provider, [MustNotSelfAlias] [StringSyntax(StringSyntaxAttribute.CompositeFormat)] ReadOnlySpan<char> format, T0 arg0, T1 arg1, T2 arg2, T3 arg3)
        {
            ref var builderRef = ref builder.AsRef();
            var customFormatter = (ICustomFormatter?)provider?.GetFormat(typeof(ICustomFormatter));
            string? itemFormat = null;
            var position = 0;
            while (true)
            {
                if (!ParseFormat(ref builderRef, format, ref position, out var width, out var leftJustify, out var itemFormatSpan1, out var index))
                    return;

                if (U32.FromI32Unchecked(index) >= 4U)
                    ThrowHelpers.ThrowFormatIndexOutOfRange();

                var itemFormatSpan2 = MemoryMarshal.CreateReadOnlySpan(ref MemoryMarshal.GetReference(itemFormatSpan1), itemFormatSpan1.Length);
                switch (index)
                {
                    case 0:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg0, width, leftJustify);
                        break;

                    case 1:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg1, width, leftJustify);
                        break;

                    case 2:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg2, width, leftJustify);
                        break;

                    case 3:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg3, width, leftJustify);
                        break;
                }
            }
        }

        /// <summary>
        ///     Appends the string returned by processing a composite format string, which contains zero or more
        ///     format items, to this instance as UTF-8 encoded bytes. Each format item is replaced
        ///     by the string representation of a corresponding argument.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted string as UTF-8 encoded bytes.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <param name="format">The composite format string.</param>
        /// <param name="arg0">The argument to format.</param>
        /// <param name="arg1">The argument to format.</param>
        /// <param name="arg2">The argument to format.</param>
        /// <param name="arg3">The argument to format.</param>
        /// <param name="arg4">The argument to format.</param>
        /// <typeparam name="T0">The type of the first argument to format.</typeparam>
        /// <typeparam name="T1">The type of the second argument to format.</typeparam>
        /// <typeparam name="T2">The type of the third argument to format.</typeparam>
        /// <typeparam name="T3">The type of the fourth argument to format.</typeparam>
        /// <typeparam name="T4">The type of the fifth argument to format.</typeparam>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> contains an unescaped closing brace followed by a different character.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the argument index must
        ///     begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an argument index of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the alignment magnitude
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an alignment magnitude of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     argument index and any trailing spaces, where an alignment field, format specifier, or closing brace
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     alignment field and any trailing spaces, where a format specifier or closing brace must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format specifier in <paramref name="format" /> contains an opening brace.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> ends before a brace or format item can be completed.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when the index of a format item is greater than or equal to the number of arguments supplied.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when managed memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when no custom formatter is obtained and a format specifier is invalid for the argument being formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and a format specifier is invalid for the argument being formatted during fallback formatting.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of a literal segment exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of an argument formatted to UTF-8
        ///     instead of being appended directly as a character sequence exceeds <see cref="int.MaxValue" /> in builds
        ///     targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of a non-left-justified argument
        ///     supplied as a string, a character array segment, or character memory exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns non-null text,
        ///     and the UTF-8 byte count of that text exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />,
        ///     and the UTF-8 byte count of the text produced by fallback formatting exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public static void AppendFormat<T0, T1, T2, T3, T4>(in this UnsafeStringBuilder<byte> builder, IFormatProvider? provider, [MustNotSelfAlias] [StringSyntax(StringSyntaxAttribute.CompositeFormat)] ReadOnlySpan<char> format, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4)
        {
            ref var builderRef = ref builder.AsRef();
            var customFormatter = (ICustomFormatter?)provider?.GetFormat(typeof(ICustomFormatter));
            string? itemFormat = null;
            var position = 0;
            while (true)
            {
                if (!ParseFormat(ref builderRef, format, ref position, out var width, out var leftJustify, out var itemFormatSpan1, out var index))
                    return;

                if (U32.FromI32Unchecked(index) >= 5U)
                    ThrowHelpers.ThrowFormatIndexOutOfRange();

                var itemFormatSpan2 = MemoryMarshal.CreateReadOnlySpan(ref MemoryMarshal.GetReference(itemFormatSpan1), itemFormatSpan1.Length);
                switch (index)
                {
                    case 0:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg0, width, leftJustify);
                        break;

                    case 1:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg1, width, leftJustify);
                        break;

                    case 2:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg2, width, leftJustify);
                        break;

                    case 3:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg3, width, leftJustify);
                        break;

                    case 4:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg4, width, leftJustify);
                        break;
                }
            }
        }

        /// <summary>
        ///     Appends the string returned by processing a composite format string, which contains zero or more
        ///     format items, to this instance as UTF-8 encoded bytes. Each format item is replaced
        ///     by the string representation of a corresponding argument.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted string as UTF-8 encoded bytes.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <param name="format">The composite format string.</param>
        /// <param name="arg0">The argument to format.</param>
        /// <param name="arg1">The argument to format.</param>
        /// <param name="arg2">The argument to format.</param>
        /// <param name="arg3">The argument to format.</param>
        /// <param name="arg4">The argument to format.</param>
        /// <param name="arg5">The argument to format.</param>
        /// <typeparam name="T0">The type of the first argument to format.</typeparam>
        /// <typeparam name="T1">The type of the second argument to format.</typeparam>
        /// <typeparam name="T2">The type of the third argument to format.</typeparam>
        /// <typeparam name="T3">The type of the fourth argument to format.</typeparam>
        /// <typeparam name="T4">The type of the fifth argument to format.</typeparam>
        /// <typeparam name="T5">The type of the sixth argument to format.</typeparam>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> contains an unescaped closing brace followed by a different character.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the argument index must
        ///     begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an argument index of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the alignment magnitude
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an alignment magnitude of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     argument index and any trailing spaces, where an alignment field, format specifier, or closing brace
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     alignment field and any trailing spaces, where a format specifier or closing brace must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format specifier in <paramref name="format" /> contains an opening brace.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> ends before a brace or format item can be completed.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when the index of a format item is greater than or equal to the number of arguments supplied.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when managed memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when no custom formatter is obtained and a format specifier is invalid for the argument being formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and a format specifier is invalid for the argument being formatted during fallback formatting.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of a literal segment exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of an argument formatted to UTF-8
        ///     instead of being appended directly as a character sequence exceeds <see cref="int.MaxValue" /> in builds
        ///     targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of a non-left-justified argument
        ///     supplied as a string, a character array segment, or character memory exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns non-null text,
        ///     and the UTF-8 byte count of that text exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />,
        ///     and the UTF-8 byte count of the text produced by fallback formatting exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public static void AppendFormat<T0, T1, T2, T3, T4, T5>(in this UnsafeStringBuilder<byte> builder, IFormatProvider? provider, [MustNotSelfAlias] [StringSyntax(StringSyntaxAttribute.CompositeFormat)] ReadOnlySpan<char> format, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5)
        {
            ref var builderRef = ref builder.AsRef();
            var customFormatter = (ICustomFormatter?)provider?.GetFormat(typeof(ICustomFormatter));
            string? itemFormat = null;
            var position = 0;
            while (true)
            {
                if (!ParseFormat(ref builderRef, format, ref position, out var width, out var leftJustify, out var itemFormatSpan1, out var index))
                    return;

                if (U32.FromI32Unchecked(index) >= 6U)
                    ThrowHelpers.ThrowFormatIndexOutOfRange();

                var itemFormatSpan2 = MemoryMarshal.CreateReadOnlySpan(ref MemoryMarshal.GetReference(itemFormatSpan1), itemFormatSpan1.Length);
                switch (index)
                {
                    case 0:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg0, width, leftJustify);
                        break;

                    case 1:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg1, width, leftJustify);
                        break;

                    case 2:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg2, width, leftJustify);
                        break;

                    case 3:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg3, width, leftJustify);
                        break;

                    case 4:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg4, width, leftJustify);
                        break;

                    case 5:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg5, width, leftJustify);
                        break;
                }
            }
        }

        /// <summary>
        ///     Appends the string returned by processing a composite format string, which contains zero or more
        ///     format items, to this instance as UTF-8 encoded bytes. Each format item is replaced
        ///     by the string representation of a corresponding argument.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted string as UTF-8 encoded bytes.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <param name="format">The composite format string.</param>
        /// <param name="arg0">The argument to format.</param>
        /// <param name="arg1">The argument to format.</param>
        /// <param name="arg2">The argument to format.</param>
        /// <param name="arg3">The argument to format.</param>
        /// <param name="arg4">The argument to format.</param>
        /// <param name="arg5">The argument to format.</param>
        /// <param name="arg6">The argument to format.</param>
        /// <typeparam name="T0">The type of the first argument to format.</typeparam>
        /// <typeparam name="T1">The type of the second argument to format.</typeparam>
        /// <typeparam name="T2">The type of the third argument to format.</typeparam>
        /// <typeparam name="T3">The type of the fourth argument to format.</typeparam>
        /// <typeparam name="T4">The type of the fifth argument to format.</typeparam>
        /// <typeparam name="T5">The type of the sixth argument to format.</typeparam>
        /// <typeparam name="T6">The type of the seventh argument to format.</typeparam>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> contains an unescaped closing brace followed by a different character.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the argument index must
        ///     begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an argument index of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the alignment magnitude
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an alignment magnitude of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     argument index and any trailing spaces, where an alignment field, format specifier, or closing brace
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     alignment field and any trailing spaces, where a format specifier or closing brace must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format specifier in <paramref name="format" /> contains an opening brace.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> ends before a brace or format item can be completed.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when the index of a format item is greater than or equal to the number of arguments supplied.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when managed memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when no custom formatter is obtained and a format specifier is invalid for the argument being formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and a format specifier is invalid for the argument being formatted during fallback formatting.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of a literal segment exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of an argument formatted to UTF-8
        ///     instead of being appended directly as a character sequence exceeds <see cref="int.MaxValue" /> in builds
        ///     targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of a non-left-justified argument
        ///     supplied as a string, a character array segment, or character memory exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns non-null text,
        ///     and the UTF-8 byte count of that text exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />,
        ///     and the UTF-8 byte count of the text produced by fallback formatting exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public static void AppendFormat<T0, T1, T2, T3, T4, T5, T6>(in this UnsafeStringBuilder<byte> builder, IFormatProvider? provider, [MustNotSelfAlias] [StringSyntax(StringSyntaxAttribute.CompositeFormat)] ReadOnlySpan<char> format, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6)
        {
            ref var builderRef = ref builder.AsRef();
            var customFormatter = (ICustomFormatter?)provider?.GetFormat(typeof(ICustomFormatter));
            string? itemFormat = null;
            var position = 0;
            while (true)
            {
                if (!ParseFormat(ref builderRef, format, ref position, out var width, out var leftJustify, out var itemFormatSpan1, out var index))
                    return;

                if (U32.FromI32Unchecked(index) >= 7U)
                    ThrowHelpers.ThrowFormatIndexOutOfRange();

                var itemFormatSpan2 = MemoryMarshal.CreateReadOnlySpan(ref MemoryMarshal.GetReference(itemFormatSpan1), itemFormatSpan1.Length);
                switch (index)
                {
                    case 0:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg0, width, leftJustify);
                        break;

                    case 1:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg1, width, leftJustify);
                        break;

                    case 2:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg2, width, leftJustify);
                        break;

                    case 3:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg3, width, leftJustify);
                        break;

                    case 4:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg4, width, leftJustify);
                        break;

                    case 5:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg5, width, leftJustify);
                        break;

                    case 6:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg6, width, leftJustify);
                        break;
                }
            }
        }

        /// <summary>
        ///     Appends the string returned by processing a composite format string, which contains zero or more
        ///     format items, to this instance as UTF-8 encoded bytes. Each format item is replaced
        ///     by the string representation of a corresponding argument.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted string as UTF-8 encoded bytes.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <param name="format">The composite format string.</param>
        /// <param name="arg0">The argument to format.</param>
        /// <param name="arg1">The argument to format.</param>
        /// <param name="arg2">The argument to format.</param>
        /// <param name="arg3">The argument to format.</param>
        /// <param name="arg4">The argument to format.</param>
        /// <param name="arg5">The argument to format.</param>
        /// <param name="arg6">The argument to format.</param>
        /// <param name="arg7">The argument to format.</param>
        /// <typeparam name="T0">The type of the first argument to format.</typeparam>
        /// <typeparam name="T1">The type of the second argument to format.</typeparam>
        /// <typeparam name="T2">The type of the third argument to format.</typeparam>
        /// <typeparam name="T3">The type of the fourth argument to format.</typeparam>
        /// <typeparam name="T4">The type of the fifth argument to format.</typeparam>
        /// <typeparam name="T5">The type of the sixth argument to format.</typeparam>
        /// <typeparam name="T6">The type of the seventh argument to format.</typeparam>
        /// <typeparam name="T7">The type of the eighth argument to format.</typeparam>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> contains an unescaped closing brace followed by a different character.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the argument index must
        ///     begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an argument index of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the alignment magnitude
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an alignment magnitude of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     argument index and any trailing spaces, where an alignment field, format specifier, or closing brace
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     alignment field and any trailing spaces, where a format specifier or closing brace must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format specifier in <paramref name="format" /> contains an opening brace.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> ends before a brace or format item can be completed.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when the index of a format item is greater than or equal to the number of arguments supplied.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when managed memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when no custom formatter is obtained and a format specifier is invalid for the argument being formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and a format specifier is invalid for the argument being formatted during fallback formatting.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of a literal segment exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of an argument formatted to UTF-8
        ///     instead of being appended directly as a character sequence exceeds <see cref="int.MaxValue" /> in builds
        ///     targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of a non-left-justified argument
        ///     supplied as a string, a character array segment, or character memory exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns non-null text,
        ///     and the UTF-8 byte count of that text exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />,
        ///     and the UTF-8 byte count of the text produced by fallback formatting exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public static void AppendFormat<T0, T1, T2, T3, T4, T5, T6, T7>(in this UnsafeStringBuilder<byte> builder, IFormatProvider? provider, [MustNotSelfAlias] [StringSyntax(StringSyntaxAttribute.CompositeFormat)] ReadOnlySpan<char> format, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6, T7 arg7)
        {
            ref var builderRef = ref builder.AsRef();
            var customFormatter = (ICustomFormatter?)provider?.GetFormat(typeof(ICustomFormatter));
            string? itemFormat = null;
            var position = 0;
            while (true)
            {
                if (!ParseFormat(ref builderRef, format, ref position, out var width, out var leftJustify, out var itemFormatSpan1, out var index))
                    return;

                if (U32.FromI32Unchecked(index) >= 8U)
                    ThrowHelpers.ThrowFormatIndexOutOfRange();

                var itemFormatSpan2 = MemoryMarshal.CreateReadOnlySpan(ref MemoryMarshal.GetReference(itemFormatSpan1), itemFormatSpan1.Length);
                switch (index)
                {
                    case 0:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg0, width, leftJustify);
                        break;

                    case 1:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg1, width, leftJustify);
                        break;

                    case 2:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg2, width, leftJustify);
                        break;

                    case 3:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg3, width, leftJustify);
                        break;

                    case 4:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg4, width, leftJustify);
                        break;

                    case 5:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg5, width, leftJustify);
                        break;

                    case 6:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg6, width, leftJustify);
                        break;

                    case 7:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg7, width, leftJustify);
                        break;
                }
            }
        }

        /// <summary>
        ///     Appends the string returned by processing a composite format string, which contains zero or more
        ///     format items, to this instance as UTF-8 encoded bytes. Each format item is replaced
        ///     by the string representation of a corresponding argument.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted string as UTF-8 encoded bytes.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <param name="format">The composite format string.</param>
        /// <param name="arg0">The argument to format.</param>
        /// <param name="arg1">The argument to format.</param>
        /// <param name="arg2">The argument to format.</param>
        /// <param name="arg3">The argument to format.</param>
        /// <param name="arg4">The argument to format.</param>
        /// <param name="arg5">The argument to format.</param>
        /// <param name="arg6">The argument to format.</param>
        /// <param name="arg7">The argument to format.</param>
        /// <param name="arg8">The argument to format.</param>
        /// <typeparam name="T0">The type of the first argument to format.</typeparam>
        /// <typeparam name="T1">The type of the second argument to format.</typeparam>
        /// <typeparam name="T2">The type of the third argument to format.</typeparam>
        /// <typeparam name="T3">The type of the fourth argument to format.</typeparam>
        /// <typeparam name="T4">The type of the fifth argument to format.</typeparam>
        /// <typeparam name="T5">The type of the sixth argument to format.</typeparam>
        /// <typeparam name="T6">The type of the seventh argument to format.</typeparam>
        /// <typeparam name="T7">The type of the eighth argument to format.</typeparam>
        /// <typeparam name="T8">The type of the ninth argument to format.</typeparam>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> contains an unescaped closing brace followed by a different character.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the argument index must
        ///     begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an argument index of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the alignment magnitude
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an alignment magnitude of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     argument index and any trailing spaces, where an alignment field, format specifier, or closing brace
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     alignment field and any trailing spaces, where a format specifier or closing brace must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format specifier in <paramref name="format" /> contains an opening brace.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> ends before a brace or format item can be completed.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when the index of a format item is greater than or equal to the number of arguments supplied.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when managed memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when no custom formatter is obtained and a format specifier is invalid for the argument being formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and a format specifier is invalid for the argument being formatted during fallback formatting.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of a literal segment exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of an argument formatted to UTF-8
        ///     instead of being appended directly as a character sequence exceeds <see cref="int.MaxValue" /> in builds
        ///     targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of a non-left-justified argument
        ///     supplied as a string, a character array segment, or character memory exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns non-null text,
        ///     and the UTF-8 byte count of that text exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />,
        ///     and the UTF-8 byte count of the text produced by fallback formatting exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public static void AppendFormat<T0, T1, T2, T3, T4, T5, T6, T7, T8>(in this UnsafeStringBuilder<byte> builder, IFormatProvider? provider, [MustNotSelfAlias] [StringSyntax(StringSyntaxAttribute.CompositeFormat)] ReadOnlySpan<char> format, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6, T7 arg7, T8 arg8)
        {
            ref var builderRef = ref builder.AsRef();
            var customFormatter = (ICustomFormatter?)provider?.GetFormat(typeof(ICustomFormatter));
            string? itemFormat = null;
            var position = 0;
            while (true)
            {
                if (!ParseFormat(ref builderRef, format, ref position, out var width, out var leftJustify, out var itemFormatSpan1, out var index))
                    return;

                if (U32.FromI32Unchecked(index) >= 9U)
                    ThrowHelpers.ThrowFormatIndexOutOfRange();

                var itemFormatSpan2 = MemoryMarshal.CreateReadOnlySpan(ref MemoryMarshal.GetReference(itemFormatSpan1), itemFormatSpan1.Length);
                switch (index)
                {
                    case 0:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg0, width, leftJustify);
                        break;

                    case 1:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg1, width, leftJustify);
                        break;

                    case 2:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg2, width, leftJustify);
                        break;

                    case 3:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg3, width, leftJustify);
                        break;

                    case 4:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg4, width, leftJustify);
                        break;

                    case 5:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg5, width, leftJustify);
                        break;

                    case 6:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg6, width, leftJustify);
                        break;

                    case 7:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg7, width, leftJustify);
                        break;

                    case 8:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg8, width, leftJustify);
                        break;
                }
            }
        }

        /// <summary>
        ///     Appends the string returned by processing a composite format string, which contains zero or more
        ///     format items, to this instance as UTF-8 encoded bytes. Each format item is replaced
        ///     by the string representation of a corresponding argument.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted string as UTF-8 encoded bytes.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <param name="format">The composite format string.</param>
        /// <param name="arg0">The argument to format.</param>
        /// <param name="arg1">The argument to format.</param>
        /// <param name="arg2">The argument to format.</param>
        /// <param name="arg3">The argument to format.</param>
        /// <param name="arg4">The argument to format.</param>
        /// <param name="arg5">The argument to format.</param>
        /// <param name="arg6">The argument to format.</param>
        /// <param name="arg7">The argument to format.</param>
        /// <param name="arg8">The argument to format.</param>
        /// <param name="arg9">The argument to format.</param>
        /// <typeparam name="T0">The type of the first argument to format.</typeparam>
        /// <typeparam name="T1">The type of the second argument to format.</typeparam>
        /// <typeparam name="T2">The type of the third argument to format.</typeparam>
        /// <typeparam name="T3">The type of the fourth argument to format.</typeparam>
        /// <typeparam name="T4">The type of the fifth argument to format.</typeparam>
        /// <typeparam name="T5">The type of the sixth argument to format.</typeparam>
        /// <typeparam name="T6">The type of the seventh argument to format.</typeparam>
        /// <typeparam name="T7">The type of the eighth argument to format.</typeparam>
        /// <typeparam name="T8">The type of the ninth argument to format.</typeparam>
        /// <typeparam name="T9">The type of the tenth argument to format.</typeparam>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> contains an unescaped closing brace followed by a different character.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the argument index must
        ///     begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an argument index of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the alignment magnitude
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an alignment magnitude of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     argument index and any trailing spaces, where an alignment field, format specifier, or closing brace
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     alignment field and any trailing spaces, where a format specifier or closing brace must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format specifier in <paramref name="format" /> contains an opening brace.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> ends before a brace or format item can be completed.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when the index of a format item is greater than or equal to the number of arguments supplied.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when managed memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when no custom formatter is obtained and a format specifier is invalid for the argument being formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and a format specifier is invalid for the argument being formatted during fallback formatting.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of a literal segment exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of an argument formatted to UTF-8
        ///     instead of being appended directly as a character sequence exceeds <see cref="int.MaxValue" /> in builds
        ///     targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of a non-left-justified argument
        ///     supplied as a string, a character array segment, or character memory exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns non-null text,
        ///     and the UTF-8 byte count of that text exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />,
        ///     and the UTF-8 byte count of the text produced by fallback formatting exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public static void AppendFormat<T0, T1, T2, T3, T4, T5, T6, T7, T8, T9>(in this UnsafeStringBuilder<byte> builder, IFormatProvider? provider, [MustNotSelfAlias] [StringSyntax(StringSyntaxAttribute.CompositeFormat)] ReadOnlySpan<char> format, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6, T7 arg7, T8 arg8, T9 arg9)
        {
            ref var builderRef = ref builder.AsRef();
            var customFormatter = (ICustomFormatter?)provider?.GetFormat(typeof(ICustomFormatter));
            string? itemFormat = null;
            var position = 0;
            while (true)
            {
                if (!ParseFormat(ref builderRef, format, ref position, out var width, out var leftJustify, out var itemFormatSpan1, out var index))
                    return;

                if (U32.FromI32Unchecked(index) >= 10U)
                    ThrowHelpers.ThrowFormatIndexOutOfRange();

                var itemFormatSpan2 = MemoryMarshal.CreateReadOnlySpan(ref MemoryMarshal.GetReference(itemFormatSpan1), itemFormatSpan1.Length);
                switch (index)
                {
                    case 0:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg0, width, leftJustify);
                        break;

                    case 1:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg1, width, leftJustify);
                        break;

                    case 2:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg2, width, leftJustify);
                        break;

                    case 3:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg3, width, leftJustify);
                        break;

                    case 4:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg4, width, leftJustify);
                        break;

                    case 5:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg5, width, leftJustify);
                        break;

                    case 6:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg6, width, leftJustify);
                        break;

                    case 7:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg7, width, leftJustify);
                        break;

                    case 8:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg8, width, leftJustify);
                        break;

                    case 9:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg9, width, leftJustify);
                        break;
                }
            }
        }

        /// <summary>
        ///     Appends the string returned by processing a composite format string, which contains zero or more
        ///     format items, to this instance as UTF-8 encoded bytes. Each format item is replaced
        ///     by the string representation of a corresponding argument.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted string as UTF-8 encoded bytes.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <param name="format">The composite format string.</param>
        /// <param name="arg0">The argument to format.</param>
        /// <param name="arg1">The argument to format.</param>
        /// <param name="arg2">The argument to format.</param>
        /// <param name="arg3">The argument to format.</param>
        /// <param name="arg4">The argument to format.</param>
        /// <param name="arg5">The argument to format.</param>
        /// <param name="arg6">The argument to format.</param>
        /// <param name="arg7">The argument to format.</param>
        /// <param name="arg8">The argument to format.</param>
        /// <param name="arg9">The argument to format.</param>
        /// <param name="arg10">The argument to format.</param>
        /// <typeparam name="T0">The type of the first argument to format.</typeparam>
        /// <typeparam name="T1">The type of the second argument to format.</typeparam>
        /// <typeparam name="T2">The type of the third argument to format.</typeparam>
        /// <typeparam name="T3">The type of the fourth argument to format.</typeparam>
        /// <typeparam name="T4">The type of the fifth argument to format.</typeparam>
        /// <typeparam name="T5">The type of the sixth argument to format.</typeparam>
        /// <typeparam name="T6">The type of the seventh argument to format.</typeparam>
        /// <typeparam name="T7">The type of the eighth argument to format.</typeparam>
        /// <typeparam name="T8">The type of the ninth argument to format.</typeparam>
        /// <typeparam name="T9">The type of the tenth argument to format.</typeparam>
        /// <typeparam name="T10">The type of the eleventh argument to format.</typeparam>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> contains an unescaped closing brace followed by a different character.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the argument index must
        ///     begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an argument index of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the alignment magnitude
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an alignment magnitude of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     argument index and any trailing spaces, where an alignment field, format specifier, or closing brace
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     alignment field and any trailing spaces, where a format specifier or closing brace must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format specifier in <paramref name="format" /> contains an opening brace.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> ends before a brace or format item can be completed.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when the index of a format item is greater than or equal to the number of arguments supplied.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when managed memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when no custom formatter is obtained and a format specifier is invalid for the argument being formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and a format specifier is invalid for the argument being formatted during fallback formatting.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of a literal segment exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of an argument formatted to UTF-8
        ///     instead of being appended directly as a character sequence exceeds <see cref="int.MaxValue" /> in builds
        ///     targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of a non-left-justified argument
        ///     supplied as a string, a character array segment, or character memory exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns non-null text,
        ///     and the UTF-8 byte count of that text exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />,
        ///     and the UTF-8 byte count of the text produced by fallback formatting exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public static void AppendFormat<T0, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(in this UnsafeStringBuilder<byte> builder, IFormatProvider? provider, [MustNotSelfAlias] [StringSyntax(StringSyntaxAttribute.CompositeFormat)] ReadOnlySpan<char> format, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6, T7 arg7, T8 arg8, T9 arg9, T10 arg10)
        {
            ref var builderRef = ref builder.AsRef();
            var customFormatter = (ICustomFormatter?)provider?.GetFormat(typeof(ICustomFormatter));
            string? itemFormat = null;
            var position = 0;
            while (true)
            {
                if (!ParseFormat(ref builderRef, format, ref position, out var width, out var leftJustify, out var itemFormatSpan1, out var index))
                    return;

                if (U32.FromI32Unchecked(index) >= 11U)
                    ThrowHelpers.ThrowFormatIndexOutOfRange();

                var itemFormatSpan2 = MemoryMarshal.CreateReadOnlySpan(ref MemoryMarshal.GetReference(itemFormatSpan1), itemFormatSpan1.Length);
                switch (index)
                {
                    case 0:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg0, width, leftJustify);
                        break;

                    case 1:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg1, width, leftJustify);
                        break;

                    case 2:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg2, width, leftJustify);
                        break;

                    case 3:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg3, width, leftJustify);
                        break;

                    case 4:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg4, width, leftJustify);
                        break;

                    case 5:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg5, width, leftJustify);
                        break;

                    case 6:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg6, width, leftJustify);
                        break;

                    case 7:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg7, width, leftJustify);
                        break;

                    case 8:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg8, width, leftJustify);
                        break;

                    case 9:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg9, width, leftJustify);
                        break;

                    case 10:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg10, width, leftJustify);
                        break;
                }
            }
        }

        /// <summary>
        ///     Appends the string returned by processing a composite format string, which contains zero or more
        ///     format items, to this instance as UTF-8 encoded bytes. Each format item is replaced
        ///     by the string representation of a corresponding argument.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted string as UTF-8 encoded bytes.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <param name="format">The composite format string.</param>
        /// <param name="arg0">The argument to format.</param>
        /// <param name="arg1">The argument to format.</param>
        /// <param name="arg2">The argument to format.</param>
        /// <param name="arg3">The argument to format.</param>
        /// <param name="arg4">The argument to format.</param>
        /// <param name="arg5">The argument to format.</param>
        /// <param name="arg6">The argument to format.</param>
        /// <param name="arg7">The argument to format.</param>
        /// <param name="arg8">The argument to format.</param>
        /// <param name="arg9">The argument to format.</param>
        /// <param name="arg10">The argument to format.</param>
        /// <param name="arg11">The argument to format.</param>
        /// <typeparam name="T0">The type of the first argument to format.</typeparam>
        /// <typeparam name="T1">The type of the second argument to format.</typeparam>
        /// <typeparam name="T2">The type of the third argument to format.</typeparam>
        /// <typeparam name="T3">The type of the fourth argument to format.</typeparam>
        /// <typeparam name="T4">The type of the fifth argument to format.</typeparam>
        /// <typeparam name="T5">The type of the sixth argument to format.</typeparam>
        /// <typeparam name="T6">The type of the seventh argument to format.</typeparam>
        /// <typeparam name="T7">The type of the eighth argument to format.</typeparam>
        /// <typeparam name="T8">The type of the ninth argument to format.</typeparam>
        /// <typeparam name="T9">The type of the tenth argument to format.</typeparam>
        /// <typeparam name="T10">The type of the eleventh argument to format.</typeparam>
        /// <typeparam name="T11">The type of the twelfth argument to format.</typeparam>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> contains an unescaped closing brace followed by a different character.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the argument index must
        ///     begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an argument index of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the alignment magnitude
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an alignment magnitude of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     argument index and any trailing spaces, where an alignment field, format specifier, or closing brace
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     alignment field and any trailing spaces, where a format specifier or closing brace must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format specifier in <paramref name="format" /> contains an opening brace.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> ends before a brace or format item can be completed.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when the index of a format item is greater than or equal to the number of arguments supplied.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when managed memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when no custom formatter is obtained and a format specifier is invalid for the argument being formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and a format specifier is invalid for the argument being formatted during fallback formatting.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of a literal segment exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of an argument formatted to UTF-8
        ///     instead of being appended directly as a character sequence exceeds <see cref="int.MaxValue" /> in builds
        ///     targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of a non-left-justified argument
        ///     supplied as a string, a character array segment, or character memory exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns non-null text,
        ///     and the UTF-8 byte count of that text exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />,
        ///     and the UTF-8 byte count of the text produced by fallback formatting exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public static void AppendFormat<T0, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(in this UnsafeStringBuilder<byte> builder, IFormatProvider? provider, [MustNotSelfAlias] [StringSyntax(StringSyntaxAttribute.CompositeFormat)] ReadOnlySpan<char> format, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6, T7 arg7, T8 arg8, T9 arg9, T10 arg10, T11 arg11)
        {
            ref var builderRef = ref builder.AsRef();
            var customFormatter = (ICustomFormatter?)provider?.GetFormat(typeof(ICustomFormatter));
            string? itemFormat = null;
            var position = 0;
            while (true)
            {
                if (!ParseFormat(ref builderRef, format, ref position, out var width, out var leftJustify, out var itemFormatSpan1, out var index))
                    return;

                if (U32.FromI32Unchecked(index) >= 12U)
                    ThrowHelpers.ThrowFormatIndexOutOfRange();

                var itemFormatSpan2 = MemoryMarshal.CreateReadOnlySpan(ref MemoryMarshal.GetReference(itemFormatSpan1), itemFormatSpan1.Length);
                switch (index)
                {
                    case 0:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg0, width, leftJustify);
                        break;

                    case 1:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg1, width, leftJustify);
                        break;

                    case 2:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg2, width, leftJustify);
                        break;

                    case 3:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg3, width, leftJustify);
                        break;

                    case 4:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg4, width, leftJustify);
                        break;

                    case 5:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg5, width, leftJustify);
                        break;

                    case 6:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg6, width, leftJustify);
                        break;

                    case 7:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg7, width, leftJustify);
                        break;

                    case 8:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg8, width, leftJustify);
                        break;

                    case 9:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg9, width, leftJustify);
                        break;

                    case 10:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg10, width, leftJustify);
                        break;

                    case 11:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg11, width, leftJustify);
                        break;
                }
            }
        }

        /// <summary>
        ///     Appends the string returned by processing a composite format string, which contains zero or more
        ///     format items, to this instance as UTF-8 encoded bytes. Each format item is replaced
        ///     by the string representation of a corresponding argument.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted string as UTF-8 encoded bytes.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <param name="format">The composite format string.</param>
        /// <param name="arg0">The argument to format.</param>
        /// <param name="arg1">The argument to format.</param>
        /// <param name="arg2">The argument to format.</param>
        /// <param name="arg3">The argument to format.</param>
        /// <param name="arg4">The argument to format.</param>
        /// <param name="arg5">The argument to format.</param>
        /// <param name="arg6">The argument to format.</param>
        /// <param name="arg7">The argument to format.</param>
        /// <param name="arg8">The argument to format.</param>
        /// <param name="arg9">The argument to format.</param>
        /// <param name="arg10">The argument to format.</param>
        /// <param name="arg11">The argument to format.</param>
        /// <param name="arg12">The argument to format.</param>
        /// <typeparam name="T0">The type of the first argument to format.</typeparam>
        /// <typeparam name="T1">The type of the second argument to format.</typeparam>
        /// <typeparam name="T2">The type of the third argument to format.</typeparam>
        /// <typeparam name="T3">The type of the fourth argument to format.</typeparam>
        /// <typeparam name="T4">The type of the fifth argument to format.</typeparam>
        /// <typeparam name="T5">The type of the sixth argument to format.</typeparam>
        /// <typeparam name="T6">The type of the seventh argument to format.</typeparam>
        /// <typeparam name="T7">The type of the eighth argument to format.</typeparam>
        /// <typeparam name="T8">The type of the ninth argument to format.</typeparam>
        /// <typeparam name="T9">The type of the tenth argument to format.</typeparam>
        /// <typeparam name="T10">The type of the eleventh argument to format.</typeparam>
        /// <typeparam name="T11">The type of the twelfth argument to format.</typeparam>
        /// <typeparam name="T12">The type of the thirteenth argument to format.</typeparam>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> contains an unescaped closing brace followed by a different character.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the argument index must
        ///     begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an argument index of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the alignment magnitude
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an alignment magnitude of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     argument index and any trailing spaces, where an alignment field, format specifier, or closing brace
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     alignment field and any trailing spaces, where a format specifier or closing brace must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format specifier in <paramref name="format" /> contains an opening brace.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> ends before a brace or format item can be completed.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when the index of a format item is greater than or equal to the number of arguments supplied.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when managed memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when no custom formatter is obtained and a format specifier is invalid for the argument being formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and a format specifier is invalid for the argument being formatted during fallback formatting.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of a literal segment exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of an argument formatted to UTF-8
        ///     instead of being appended directly as a character sequence exceeds <see cref="int.MaxValue" /> in builds
        ///     targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of a non-left-justified argument
        ///     supplied as a string, a character array segment, or character memory exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns non-null text,
        ///     and the UTF-8 byte count of that text exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />,
        ///     and the UTF-8 byte count of the text produced by fallback formatting exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public static void AppendFormat<T0, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(in this UnsafeStringBuilder<byte> builder, IFormatProvider? provider, [MustNotSelfAlias] [StringSyntax(StringSyntaxAttribute.CompositeFormat)] ReadOnlySpan<char> format, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6, T7 arg7, T8 arg8, T9 arg9, T10 arg10, T11 arg11, T12 arg12)
        {
            ref var builderRef = ref builder.AsRef();
            var customFormatter = (ICustomFormatter?)provider?.GetFormat(typeof(ICustomFormatter));
            string? itemFormat = null;
            var position = 0;
            while (true)
            {
                if (!ParseFormat(ref builderRef, format, ref position, out var width, out var leftJustify, out var itemFormatSpan1, out var index))
                    return;

                if (U32.FromI32Unchecked(index) >= 13U)
                    ThrowHelpers.ThrowFormatIndexOutOfRange();

                var itemFormatSpan2 = MemoryMarshal.CreateReadOnlySpan(ref MemoryMarshal.GetReference(itemFormatSpan1), itemFormatSpan1.Length);
                switch (index)
                {
                    case 0:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg0, width, leftJustify);
                        break;

                    case 1:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg1, width, leftJustify);
                        break;

                    case 2:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg2, width, leftJustify);
                        break;

                    case 3:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg3, width, leftJustify);
                        break;

                    case 4:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg4, width, leftJustify);
                        break;

                    case 5:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg5, width, leftJustify);
                        break;

                    case 6:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg6, width, leftJustify);
                        break;

                    case 7:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg7, width, leftJustify);
                        break;

                    case 8:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg8, width, leftJustify);
                        break;

                    case 9:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg9, width, leftJustify);
                        break;

                    case 10:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg10, width, leftJustify);
                        break;

                    case 11:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg11, width, leftJustify);
                        break;

                    case 12:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg12, width, leftJustify);
                        break;
                }
            }
        }

        /// <summary>
        ///     Appends the string returned by processing a composite format string, which contains zero or more
        ///     format items, to this instance as UTF-8 encoded bytes. Each format item is replaced
        ///     by the string representation of a corresponding argument.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted string as UTF-8 encoded bytes.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <param name="format">The composite format string.</param>
        /// <param name="arg0">The argument to format.</param>
        /// <param name="arg1">The argument to format.</param>
        /// <param name="arg2">The argument to format.</param>
        /// <param name="arg3">The argument to format.</param>
        /// <param name="arg4">The argument to format.</param>
        /// <param name="arg5">The argument to format.</param>
        /// <param name="arg6">The argument to format.</param>
        /// <param name="arg7">The argument to format.</param>
        /// <param name="arg8">The argument to format.</param>
        /// <param name="arg9">The argument to format.</param>
        /// <param name="arg10">The argument to format.</param>
        /// <param name="arg11">The argument to format.</param>
        /// <param name="arg12">The argument to format.</param>
        /// <param name="arg13">The argument to format.</param>
        /// <typeparam name="T0">The type of the first argument to format.</typeparam>
        /// <typeparam name="T1">The type of the second argument to format.</typeparam>
        /// <typeparam name="T2">The type of the third argument to format.</typeparam>
        /// <typeparam name="T3">The type of the fourth argument to format.</typeparam>
        /// <typeparam name="T4">The type of the fifth argument to format.</typeparam>
        /// <typeparam name="T5">The type of the sixth argument to format.</typeparam>
        /// <typeparam name="T6">The type of the seventh argument to format.</typeparam>
        /// <typeparam name="T7">The type of the eighth argument to format.</typeparam>
        /// <typeparam name="T8">The type of the ninth argument to format.</typeparam>
        /// <typeparam name="T9">The type of the tenth argument to format.</typeparam>
        /// <typeparam name="T10">The type of the eleventh argument to format.</typeparam>
        /// <typeparam name="T11">The type of the twelfth argument to format.</typeparam>
        /// <typeparam name="T12">The type of the thirteenth argument to format.</typeparam>
        /// <typeparam name="T13">The type of the fourteenth argument to format.</typeparam>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> contains an unescaped closing brace followed by a different character.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the argument index must
        ///     begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an argument index of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the alignment magnitude
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an alignment magnitude of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     argument index and any trailing spaces, where an alignment field, format specifier, or closing brace
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     alignment field and any trailing spaces, where a format specifier or closing brace must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format specifier in <paramref name="format" /> contains an opening brace.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> ends before a brace or format item can be completed.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when the index of a format item is greater than or equal to the number of arguments supplied.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when managed memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when no custom formatter is obtained and a format specifier is invalid for the argument being formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and a format specifier is invalid for the argument being formatted during fallback formatting.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of a literal segment exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of an argument formatted to UTF-8
        ///     instead of being appended directly as a character sequence exceeds <see cref="int.MaxValue" /> in builds
        ///     targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of a non-left-justified argument
        ///     supplied as a string, a character array segment, or character memory exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns non-null text,
        ///     and the UTF-8 byte count of that text exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />,
        ///     and the UTF-8 byte count of the text produced by fallback formatting exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public static void AppendFormat<T0, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(in this UnsafeStringBuilder<byte> builder, IFormatProvider? provider, [MustNotSelfAlias] [StringSyntax(StringSyntaxAttribute.CompositeFormat)] ReadOnlySpan<char> format, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6, T7 arg7, T8 arg8, T9 arg9, T10 arg10, T11 arg11, T12 arg12, T13 arg13)
        {
            ref var builderRef = ref builder.AsRef();
            var customFormatter = (ICustomFormatter?)provider?.GetFormat(typeof(ICustomFormatter));
            string? itemFormat = null;
            var position = 0;
            while (true)
            {
                if (!ParseFormat(ref builderRef, format, ref position, out var width, out var leftJustify, out var itemFormatSpan1, out var index))
                    return;

                if (U32.FromI32Unchecked(index) >= 14U)
                    ThrowHelpers.ThrowFormatIndexOutOfRange();

                var itemFormatSpan2 = MemoryMarshal.CreateReadOnlySpan(ref MemoryMarshal.GetReference(itemFormatSpan1), itemFormatSpan1.Length);
                switch (index)
                {
                    case 0:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg0, width, leftJustify);
                        break;

                    case 1:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg1, width, leftJustify);
                        break;

                    case 2:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg2, width, leftJustify);
                        break;

                    case 3:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg3, width, leftJustify);
                        break;

                    case 4:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg4, width, leftJustify);
                        break;

                    case 5:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg5, width, leftJustify);
                        break;

                    case 6:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg6, width, leftJustify);
                        break;

                    case 7:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg7, width, leftJustify);
                        break;

                    case 8:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg8, width, leftJustify);
                        break;

                    case 9:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg9, width, leftJustify);
                        break;

                    case 10:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg10, width, leftJustify);
                        break;

                    case 11:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg11, width, leftJustify);
                        break;

                    case 12:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg12, width, leftJustify);
                        break;

                    case 13:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg13, width, leftJustify);
                        break;
                }
            }
        }

        /// <summary>
        ///     Appends the string returned by processing a composite format string, which contains zero or more
        ///     format items, to this instance as UTF-8 encoded bytes. Each format item is replaced
        ///     by the string representation of a corresponding argument.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted string as UTF-8 encoded bytes.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <param name="format">The composite format string.</param>
        /// <param name="arg0">The argument to format.</param>
        /// <param name="arg1">The argument to format.</param>
        /// <param name="arg2">The argument to format.</param>
        /// <param name="arg3">The argument to format.</param>
        /// <param name="arg4">The argument to format.</param>
        /// <param name="arg5">The argument to format.</param>
        /// <param name="arg6">The argument to format.</param>
        /// <param name="arg7">The argument to format.</param>
        /// <param name="arg8">The argument to format.</param>
        /// <param name="arg9">The argument to format.</param>
        /// <param name="arg10">The argument to format.</param>
        /// <param name="arg11">The argument to format.</param>
        /// <param name="arg12">The argument to format.</param>
        /// <param name="arg13">The argument to format.</param>
        /// <param name="arg14">The argument to format.</param>
        /// <typeparam name="T0">The type of the first argument to format.</typeparam>
        /// <typeparam name="T1">The type of the second argument to format.</typeparam>
        /// <typeparam name="T2">The type of the third argument to format.</typeparam>
        /// <typeparam name="T3">The type of the fourth argument to format.</typeparam>
        /// <typeparam name="T4">The type of the fifth argument to format.</typeparam>
        /// <typeparam name="T5">The type of the sixth argument to format.</typeparam>
        /// <typeparam name="T6">The type of the seventh argument to format.</typeparam>
        /// <typeparam name="T7">The type of the eighth argument to format.</typeparam>
        /// <typeparam name="T8">The type of the ninth argument to format.</typeparam>
        /// <typeparam name="T9">The type of the tenth argument to format.</typeparam>
        /// <typeparam name="T10">The type of the eleventh argument to format.</typeparam>
        /// <typeparam name="T11">The type of the twelfth argument to format.</typeparam>
        /// <typeparam name="T12">The type of the thirteenth argument to format.</typeparam>
        /// <typeparam name="T13">The type of the fourteenth argument to format.</typeparam>
        /// <typeparam name="T14">The type of the fifteenth argument to format.</typeparam>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> contains an unescaped closing brace followed by a different character.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the argument index must
        ///     begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an argument index of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the alignment magnitude
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an alignment magnitude of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     argument index and any trailing spaces, where an alignment field, format specifier, or closing brace
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     alignment field and any trailing spaces, where a format specifier or closing brace must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format specifier in <paramref name="format" /> contains an opening brace.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> ends before a brace or format item can be completed.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when the index of a format item is greater than or equal to the number of arguments supplied.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when managed memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when no custom formatter is obtained and a format specifier is invalid for the argument being formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and a format specifier is invalid for the argument being formatted during fallback formatting.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of a literal segment exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of an argument formatted to UTF-8
        ///     instead of being appended directly as a character sequence exceeds <see cref="int.MaxValue" /> in builds
        ///     targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of a non-left-justified argument
        ///     supplied as a string, a character array segment, or character memory exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns non-null text,
        ///     and the UTF-8 byte count of that text exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />,
        ///     and the UTF-8 byte count of the text produced by fallback formatting exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public static void AppendFormat<T0, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(in this UnsafeStringBuilder<byte> builder, IFormatProvider? provider, [MustNotSelfAlias] [StringSyntax(StringSyntaxAttribute.CompositeFormat)] ReadOnlySpan<char> format, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6, T7 arg7, T8 arg8, T9 arg9, T10 arg10, T11 arg11, T12 arg12, T13 arg13, T14 arg14)
        {
            ref var builderRef = ref builder.AsRef();
            var customFormatter = (ICustomFormatter?)provider?.GetFormat(typeof(ICustomFormatter));
            string? itemFormat = null;
            var position = 0;
            while (true)
            {
                if (!ParseFormat(ref builderRef, format, ref position, out var width, out var leftJustify, out var itemFormatSpan1, out var index))
                    return;

                if (U32.FromI32Unchecked(index) >= 15U)
                    ThrowHelpers.ThrowFormatIndexOutOfRange();

                var itemFormatSpan2 = MemoryMarshal.CreateReadOnlySpan(ref MemoryMarshal.GetReference(itemFormatSpan1), itemFormatSpan1.Length);
                switch (index)
                {
                    case 0:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg0, width, leftJustify);
                        break;

                    case 1:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg1, width, leftJustify);
                        break;

                    case 2:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg2, width, leftJustify);
                        break;

                    case 3:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg3, width, leftJustify);
                        break;

                    case 4:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg4, width, leftJustify);
                        break;

                    case 5:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg5, width, leftJustify);
                        break;

                    case 6:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg6, width, leftJustify);
                        break;

                    case 7:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg7, width, leftJustify);
                        break;

                    case 8:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg8, width, leftJustify);
                        break;

                    case 9:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg9, width, leftJustify);
                        break;

                    case 10:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg10, width, leftJustify);
                        break;

                    case 11:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg11, width, leftJustify);
                        break;

                    case 12:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg12, width, leftJustify);
                        break;

                    case 13:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg13, width, leftJustify);
                        break;

                    case 14:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg14, width, leftJustify);
                        break;
                }
            }
        }

        /// <summary>
        ///     Appends the string returned by processing a composite format string, which contains zero or more
        ///     format items, to this instance as UTF-8 encoded bytes. Each format item is replaced
        ///     by the string representation of a corresponding argument.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted string as UTF-8 encoded bytes.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <param name="format">The composite format string.</param>
        /// <param name="arg0">The argument to format.</param>
        /// <param name="arg1">The argument to format.</param>
        /// <param name="arg2">The argument to format.</param>
        /// <param name="arg3">The argument to format.</param>
        /// <param name="arg4">The argument to format.</param>
        /// <param name="arg5">The argument to format.</param>
        /// <param name="arg6">The argument to format.</param>
        /// <param name="arg7">The argument to format.</param>
        /// <param name="arg8">The argument to format.</param>
        /// <param name="arg9">The argument to format.</param>
        /// <param name="arg10">The argument to format.</param>
        /// <param name="arg11">The argument to format.</param>
        /// <param name="arg12">The argument to format.</param>
        /// <param name="arg13">The argument to format.</param>
        /// <param name="arg14">The argument to format.</param>
        /// <param name="arg15">The argument to format.</param>
        /// <typeparam name="T0">The type of the first argument to format.</typeparam>
        /// <typeparam name="T1">The type of the second argument to format.</typeparam>
        /// <typeparam name="T2">The type of the third argument to format.</typeparam>
        /// <typeparam name="T3">The type of the fourth argument to format.</typeparam>
        /// <typeparam name="T4">The type of the fifth argument to format.</typeparam>
        /// <typeparam name="T5">The type of the sixth argument to format.</typeparam>
        /// <typeparam name="T6">The type of the seventh argument to format.</typeparam>
        /// <typeparam name="T7">The type of the eighth argument to format.</typeparam>
        /// <typeparam name="T8">The type of the ninth argument to format.</typeparam>
        /// <typeparam name="T9">The type of the tenth argument to format.</typeparam>
        /// <typeparam name="T10">The type of the eleventh argument to format.</typeparam>
        /// <typeparam name="T11">The type of the twelfth argument to format.</typeparam>
        /// <typeparam name="T12">The type of the thirteenth argument to format.</typeparam>
        /// <typeparam name="T13">The type of the fourteenth argument to format.</typeparam>
        /// <typeparam name="T14">The type of the fifteenth argument to format.</typeparam>
        /// <typeparam name="T15">The type of the sixteenth argument to format.</typeparam>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> contains an unescaped closing brace followed by a different character.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the argument index must
        ///     begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an argument index of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains a non-ASCII-digit where the alignment magnitude
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an alignment magnitude of 10,000,000 or greater.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     argument index and any trailing spaces, where an alignment field, format specifier, or closing brace
        ///     must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format item in <paramref name="format" /> contains an invalid character after its complete
        ///     alignment field and any trailing spaces, where a format specifier or closing brace must begin.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a format specifier in <paramref name="format" /> contains an opening brace.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> ends before a brace or format item can be completed.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when the index of a format item is greater than or equal to the number of arguments supplied.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when managed memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when no custom formatter is obtained and a format specifier is invalid for the argument being formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and a format specifier is invalid for the argument being formatted during fallback formatting.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of a literal segment exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of an argument formatted to UTF-8
        ///     instead of being appended directly as a character sequence exceeds <see cref="int.MaxValue" /> in builds
        ///     targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of a non-left-justified argument
        ///     supplied as a string, a character array segment, or character memory exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns non-null text,
        ///     and the UTF-8 byte count of that text exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />,
        ///     and the UTF-8 byte count of the text produced by fallback formatting exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public static void AppendFormat<T0, T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(in this UnsafeStringBuilder<byte> builder, IFormatProvider? provider, [MustNotSelfAlias] [StringSyntax(StringSyntaxAttribute.CompositeFormat)] ReadOnlySpan<char> format, T0 arg0, T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5, T6 arg6, T7 arg7, T8 arg8, T9 arg9, T10 arg10, T11 arg11, T12 arg12, T13 arg13, T14 arg14, T15 arg15)
        {
            ref var builderRef = ref builder.AsRef();
            var customFormatter = (ICustomFormatter?)provider?.GetFormat(typeof(ICustomFormatter));
            string? itemFormat = null;
            var position = 0;
            while (true)
            {
                if (!ParseFormat(ref builderRef, format, ref position, out var width, out var leftJustify, out var itemFormatSpan1, out var index))
                    return;

                if (U32.FromI32Unchecked(index) >= 16U)
                    ThrowHelpers.ThrowFormatIndexOutOfRange();

                var itemFormatSpan2 = MemoryMarshal.CreateReadOnlySpan(ref MemoryMarshal.GetReference(itemFormatSpan1), itemFormatSpan1.Length);
                switch (index)
                {
                    case 0:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg0, width, leftJustify);
                        break;

                    case 1:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg1, width, leftJustify);
                        break;

                    case 2:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg2, width, leftJustify);
                        break;

                    case 3:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg3, width, leftJustify);
                        break;

                    case 4:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg4, width, leftJustify);
                        break;

                    case 5:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg5, width, leftJustify);
                        break;

                    case 6:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg6, width, leftJustify);
                        break;

                    case 7:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg7, width, leftJustify);
                        break;

                    case 8:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg8, width, leftJustify);
                        break;

                    case 9:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg9, width, leftJustify);
                        break;

                    case 10:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg10, width, leftJustify);
                        break;

                    case 11:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg11, width, leftJustify);
                        break;

                    case 12:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg12, width, leftJustify);
                        break;

                    case 13:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg13, width, leftJustify);
                        break;

                    case 14:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg14, width, leftJustify);
                        break;

                    case 15:
                        Append(ref builderRef, provider, customFormatter, ref itemFormat, itemFormatSpan2, arg15, width, leftJustify);
                        break;
                }
            }
        }
    }
}