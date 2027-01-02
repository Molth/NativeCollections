using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace NativeCollections
{
    public static partial class UnsafeStringBuilderExtensions
    {
        /// <summary>
        ///     Parses the next format item from the format string, appending literal text to the builder,
        ///     and extracts the argument index, alignment, formatting string, and alignment direction.
        /// </summary>
        /// <param name="builderRef">Reference to the string builder to which literal text is appended.</param>
        /// <param name="format">The format string containing placeholders.</param>
        /// <param name="position">The current position in the format string; updated to after the parsed item.</param>
        /// <param name="width">The minimum width in UTF-16 code units, or 0 if no alignment is specified.</param>
        /// <param name="leftJustify"><see langword="true" /> if left‑justified; otherwise, right‑justified.</param>
        /// <param name="itemFormatSpan1">The format specifier for the argument (after ':'), or empty if none.</param>
        /// <param name="index">The zero-based argument index of the placeholder.</param>
        /// <returns>
        ///     <see langword="true" /> if a valid format item was parsed;
        ///     <see langword="false" /> if the end of the string was reached.
        /// </returns>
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
        ///     Thrown when a format specifier in <paramref name="format" /> contains an opening
        ///     brace.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> ends before a brace or format item can be completed.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required byte count plus alignment and allocation metadata exceeds the maximum
        ///     native-sized unsigned integer when using the built-in native allocator in the .NET Standard 2.1
        ///     or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        private static bool ParseFormat(ref UnsafeStringBuilder<char> builderRef, [MustNotSelfAlias] ReadOnlySpan<char> format, ref int position, out int width, out bool leftJustify, out ReadOnlySpan<char> itemFormatSpan1, out int index)
        {
            index = default;
            leftJustify = default;
            itemFormatSpan1 = default;
            width = default;
            char ch;
            while (true)
            {
                if (U32.FromI32Unchecked(position) >= U32.FromI32Unchecked(format.Length))
                    return false;

                var remainder = format.Slice(position);
                var countUntilNextBrace = remainder.IndexOfAny('{', '}');
                if (countUntilNextBrace < 0)
                {
                    builderRef.Append(remainder);
                    return false;
                }

                builderRef.Append(remainder.Slice(0, countUntilNextBrace));
                position = position.WrappingAdd(countUntilNextBrace);
                var brace = format[position];
                ch = MoveNext(format, ref position);
                if (I32.FromCharUnchecked(brace) == I32.FromCharUnchecked(ch))
                {
                    builderRef.Append(ch);
                    position = position.WrappingAdd(1);
                    continue;
                }

                if (I32.FromCharUnchecked(brace) != I32.FromCharUnchecked('{'))
                    ThrowHelpers.ThrowFormatInvalidString(position, ExceptionResource.Format_UnexpectedClosingBrace);

                break;
            }

            width = 0;
            leftJustify = false;
            itemFormatSpan1 = default;
            index = I32.FromCharUnchecked(ch.WrappingSub('0'));
            if (U32.FromI32Unchecked(index) >= 10U)
                ThrowHelpers.ThrowFormatInvalidString(position, ExceptionResource.Format_ExpectedAsciiDigit);

            ch = MoveNext(format, ref position);
            if (I32.FromCharUnchecked(ch) != I32.FromCharUnchecked('}'))
            {
                while (CharHelpers.IsAsciiDigit(ch) && index < 1_000_000)
                {
                    index = index.WrappingMul(10).WrappingAdd(I32.FromCharUnchecked(ch.WrappingSub('0')));
                    ch = MoveNext(format, ref position);
                }

                while (I32.FromCharUnchecked(ch) == I32.FromCharUnchecked(' '))
                    ch = MoveNext(format, ref position);

                if (I32.FromCharUnchecked(ch) == I32.FromCharUnchecked(','))
                {
                    while (true)
                    {
                        ch = MoveNext(format, ref position);

                        if (I32.FromCharUnchecked(ch) != I32.FromCharUnchecked(' '))
                            break;
                    }

                    if (I32.FromCharUnchecked(ch) == I32.FromCharUnchecked('-'))
                    {
                        leftJustify = true;
                        ch = MoveNext(format, ref position);
                    }

                    width = I32.FromCharUnchecked(ch.WrappingSub('0'));
                    if (U32.FromI32Unchecked(width) >= 10U)
                        ThrowHelpers.ThrowFormatInvalidString(position, ExceptionResource.Format_ExpectedAsciiDigit);

                    ch = MoveNext(format, ref position);
                    while (CharHelpers.IsAsciiDigit(ch) && width < 1_000_000)
                    {
                        width = width.WrappingMul(10).WrappingAdd(I32.FromCharUnchecked(ch.WrappingSub('0')));
                        ch = MoveNext(format, ref position);
                    }

                    while (I32.FromCharUnchecked(ch) == I32.FromCharUnchecked(' '))
                        ch = MoveNext(format, ref position);
                }

                if (I32.FromCharUnchecked(ch) != I32.FromCharUnchecked('}'))
                {
                    if (I32.FromCharUnchecked(ch) != I32.FromCharUnchecked(':'))
                        ThrowHelpers.ThrowFormatInvalidString(position, ExceptionResource.Format_UnclosedFormatItem);

                    var startingPosition = position;
                    while (true)
                    {
                        ch = MoveNext(format, ref position);
                        if (I32.FromCharUnchecked(ch) == I32.FromCharUnchecked('}'))
                            break;

                        if (I32.FromCharUnchecked(ch) == I32.FromCharUnchecked('{'))
                            ThrowHelpers.ThrowFormatInvalidString(position, ExceptionResource.Format_UnclosedFormatItem);
                    }

                    startingPosition = startingPosition.WrappingAdd(1);
                    itemFormatSpan1 = format.Slice(startingPosition, position.WrappingSub(startingPosition));
                }
            }

            position = position.WrappingAdd(1);
            return true;
        }

        /// <summary>
        ///     Appends the formatted representation of an argument to
        ///     the builder, considering alignment and format specifier.
        /// </summary>
        /// <param name="builderRef">Reference to the string builder to append to.</param>
        /// <param name="itemFormatSpan1">The format specifier for the argument, or empty for default.</param>
        /// <param name="arg">The argument to format and append.</param>
        /// <param name="width">The minimum width in UTF-16 code units, or 0 if no alignment is specified.</param>
        /// <param name="leftJustify">
        ///     <see langword="true" /> to left‑justify (pad right);
        ///     <see langword="false" /> to right‑justify (pad left).
        /// </param>
        /// <typeparam name="T">The type of the argument.</typeparam>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required byte count plus alignment and allocation metadata exceeds the maximum
        ///     native-sized unsigned integer when using the built-in native allocator in the .NET Standard 2.1
        ///     or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="itemFormatSpan1" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        private static void Append<T>(ref UnsafeStringBuilder<char> builderRef, [MustNotSelfAlias] ReadOnlySpan<char> itemFormatSpan1, T? arg, int width, bool leftJustify)
        {
            int charsWritten;
            if (leftJustify)
            {
                while (!FormatHelpers.TryFormat(arg, builderRef.Space, out charsWritten, itemFormatSpan1))
                    builderRef.EnsureCapacity(builderRef.Capacity.WrappingAdd(1));

                builderRef.Advance(charsWritten);
                var padding = width.WrappingSub(charsWritten);
                if (width > 0 && padding > 0)
                    builderRef.Append(' ', padding);
            }
            else
            {
                if (arg != null)
                {
                    ReadOnlySpan<char> obj;
                    if (typeof(T) == typeof(string))
                        obj = Unsafe.As<T?, string>(ref arg).AsSpan();
                    else if (typeof(T) == typeof(ArraySegment<char>))
                        obj = Unsafe.As<T, ArraySegment<char>>(ref arg).AsSpan();
                    else if (typeof(T) == typeof(ReadOnlyMemory<char>))
                        obj = Unsafe.As<T, ReadOnlyMemory<char>>(ref arg).Span;
                    else if (typeof(T) == typeof(Memory<char>))
                        obj = Unsafe.As<T, Memory<char>>(ref arg).Span;
                    else
                        goto label;

                    charsWritten = obj.Length;
                    var padding = width.WrappingSub(charsWritten);
                    if (padding > 0)
                        builderRef.Append(' ', padding);

                    builderRef.Append(obj);
                    return;
                }

                label:
                using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
                {
                    while (!FormatHelpers.TryFormat(arg, temp.Space, out charsWritten, itemFormatSpan1))
                        temp.EnsureCapacity(temp.Capacity.WrappingAdd(1));

                    temp.Advance(charsWritten);
                    var padding2 = width.WrappingSub(charsWritten);
                    if (padding2 > 0)
                        builderRef.Append(' ', padding2);

                    var buffer1 = temp.AsReadOnlySpan();
                    var buffer2 = MemoryMarshal.CreateReadOnlySpan(ref MemoryMarshal.GetReference(buffer1), buffer1.Length);
                    builderRef.Append(buffer2);
                }
            }
        }

        /// <summary>
        ///     Appends the formatted representation of an argument to the builder,
        ///     using the provided format provider and optional custom formatter.
        /// </summary>
        /// <param name="builderRef">Reference to the string builder to append to.</param>
        /// <param name="provider">
        ///     The <see cref="IFormatProvider" /> to use for formatting; may be <see langword="null" />.
        /// </param>
        /// <param name="customFormatter">
        ///     A custom <see cref="ICustomFormatter" />; may be <see langword="null" />.
        /// </param>
        /// <param name="itemFormat">A cached string for the format specifier; may be updated internally.</param>
        /// <param name="itemFormatSpan1">The format specifier for the argument, or empty for default.</param>
        /// <param name="arg">The argument to format and append.</param>
        /// <param name="width">The minimum width in UTF-16 code units, or 0 if no alignment is specified.</param>
        /// <param name="leftJustify">
        ///     <see langword="true" /> to left‑justify (pad right);
        ///     <see langword="false" /> to right‑justify (pad left).
        /// </param>
        /// <typeparam name="T">The type of the argument.</typeparam>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when native memory allocation fails and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when managed memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required byte count plus alignment and allocation metadata exceeds the maximum
        ///     native-sized unsigned integer when using the built-in native allocator in the .NET Standard 2.1
        ///     or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="customFormatter" /> is <see langword="null" /> and
        ///     <paramref name="itemFormatSpan1" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="customFormatter" /> is not <see langword="null" />, the custom formatter
        ///     returns <see langword="null" />, and <paramref name="itemFormatSpan1" /> is invalid for the value being
        ///     formatted during fallback formatting.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <remarks>
        ///     When a custom formatter is present but returns <see langword="null" />, the fallback
        ///     order is <c>ISpanFormattable</c> when targeting .NET 6 or later, then
        ///     <see cref="IFormattable" />, and finally <see cref="object.ToString()" />.
        /// </remarks>
        [SkipLocalsInit]
        private static void Append<T>(ref UnsafeStringBuilder<char> builderRef, IFormatProvider? provider, ICustomFormatter? customFormatter, ref string? itemFormat, [MustNotSelfAlias] ReadOnlySpan<char> itemFormatSpan1, T? arg, int width, bool leftJustify)
        {
            if (customFormatter != null)
            {
                string? format = null;
                if (!itemFormatSpan1.IsEmpty)
                {
                    if (itemFormat == null || !itemFormat.AsSpan().SequenceEqual(itemFormatSpan1))
                        itemFormat = new string(itemFormatSpan1);

                    format = itemFormat;
                }

                var result = customFormatter.Format(format, arg, provider);
                if (result == null)
                {
#if NET6_0_OR_GREATER
                    if (arg is ISpanFormattable spanFormattable)
                    {
                        using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
                        {
                            int spanCharsWritten;
                            while (!spanFormattable.TryFormat(temp.Space, out spanCharsWritten, itemFormatSpan1, provider))
                                temp.EnsureCapacity(temp.Capacity.WrappingAdd(1));

                            temp.Advance(spanCharsWritten);
                            result = new string(temp.AsReadOnlySpan());
                        }
                    }
                    else
#endif
                    {
                        result = arg is IFormattable formattable ? formattable.ToString(format, provider) : arg?.ToString();
                    }
                }

                var obj = (result ?? "").AsSpan();
                if (width <= obj.Length)
                {
                    builderRef.Append(obj);
                }
                else if (leftJustify)
                {
                    builderRef.Append(obj);
                    builderRef.Append(' ', width.WrappingSub(obj.Length));
                }
                else
                {
                    builderRef.Append(' ', width.WrappingSub(obj.Length));
                    builderRef.Append(obj);
                }

                return;
            }

            int charsWritten;
            if (leftJustify)
            {
                while (!FormatHelpers.TryFormat(arg, builderRef.Space, out charsWritten, itemFormatSpan1, provider))
                    builderRef.EnsureCapacity(builderRef.Capacity.WrappingAdd(1));

                builderRef.Advance(charsWritten);
                var padding = width.WrappingSub(charsWritten);
                if (width > 0 && padding > 0)
                    builderRef.Append(' ', padding);
            }
            else
            {
                if (arg != null)
                {
                    ReadOnlySpan<char> obj;
                    if (typeof(T) == typeof(string))
                        obj = Unsafe.As<T?, string>(ref arg).AsSpan();
                    else if (typeof(T) == typeof(ArraySegment<char>))
                        obj = Unsafe.As<T, ArraySegment<char>>(ref arg).AsSpan();
                    else if (typeof(T) == typeof(ReadOnlyMemory<char>))
                        obj = Unsafe.As<T, ReadOnlyMemory<char>>(ref arg).Span;
                    else if (typeof(T) == typeof(Memory<char>))
                        obj = Unsafe.As<T, Memory<char>>(ref arg).Span;
                    else
                        goto label;

                    charsWritten = obj.Length;
                    var padding = width.WrappingSub(charsWritten);
                    if (padding > 0)
                        builderRef.Append(' ', padding);

                    builderRef.Append(obj);
                    return;
                }

                label:
                using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
                {
                    while (!FormatHelpers.TryFormat(arg, temp.Space, out charsWritten, itemFormatSpan1, provider))
                        temp.EnsureCapacity(temp.Capacity.WrappingAdd(1));

                    temp.Advance(charsWritten);
                    var padding2 = width.WrappingSub(charsWritten);
                    if (padding2 > 0)
                        builderRef.Append(' ', padding2);

                    var buffer1 = temp.AsReadOnlySpan();
                    var buffer2 = MemoryMarshal.CreateReadOnlySpan(ref MemoryMarshal.GetReference(buffer1), buffer1.Length);
                    builderRef.Append(buffer2);
                }
            }
        }

        /// <summary>
        ///     Parses the next format item from the format string, appending literal UTF-8 text to the
        ///     builder, and extracts the argument index, alignment, formatting string, and alignment direction.
        /// </summary>
        /// <param name="builderRef">Reference to the UTF-8 string builder to which literal text is appended.</param>
        /// <param name="format">The format string containing placeholders.</param>
        /// <param name="position">The current position in the format string; updated to after the parsed item.</param>
        /// <param name="width">The minimum width in UTF-16 code units, or 0 if no alignment is specified.</param>
        /// <param name="leftJustify"><see langword="true" /> if left‑justified; otherwise, right‑justified.</param>
        /// <param name="itemFormatSpan1">The format specifier for the argument (after ':'), or empty if none.</param>
        /// <param name="index">The zero-based argument index of the placeholder.</param>
        /// <returns>
        ///     <see langword="true" /> if a valid format item was parsed;
        ///     <see langword="false" /> if the end of the string was reached.
        /// </returns>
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
        ///     Thrown when a format specifier in <paramref name="format" /> contains an opening
        ///     brace.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> ends before a brace or format item can be completed.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of a literal segment exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        private static bool ParseFormat(ref UnsafeStringBuilder<byte> builderRef, [MustNotSelfAlias] ReadOnlySpan<char> format, ref int position, out int width, out bool leftJustify, out ReadOnlySpan<char> itemFormatSpan1, out int index)
        {
            index = default;
            leftJustify = default;
            itemFormatSpan1 = default;
            width = default;
            char ch;
            while (true)
            {
                if (U32.FromI32Unchecked(position) >= U32.FromI32Unchecked(format.Length))
                    return false;

                var remainder = format.Slice(position);
                var countUntilNextBrace = remainder.IndexOfAny('{', '}');
                if (countUntilNextBrace < 0)
                {
                    builderRef.Append(remainder);
                    return false;
                }

                builderRef.Append(remainder.Slice(0, countUntilNextBrace));
                position = position.WrappingAdd(countUntilNextBrace);
                var brace = format[position];
                ch = MoveNext(format, ref position);
                if (I32.FromCharUnchecked(brace) == I32.FromCharUnchecked(ch))
                {
                    builderRef.Append(ch);
                    position = position.WrappingAdd(1);
                    continue;
                }

                if (I32.FromCharUnchecked(brace) != I32.FromCharUnchecked('{'))
                    ThrowHelpers.ThrowFormatInvalidString(position, ExceptionResource.Format_UnexpectedClosingBrace);

                break;
            }

            width = 0;
            leftJustify = false;
            itemFormatSpan1 = default;
            index = I32.FromCharUnchecked(ch.WrappingSub('0'));
            if (U32.FromI32Unchecked(index) >= 10U)
                ThrowHelpers.ThrowFormatInvalidString(position, ExceptionResource.Format_ExpectedAsciiDigit);

            ch = MoveNext(format, ref position);
            if (I32.FromCharUnchecked(ch) != I32.FromCharUnchecked('}'))
            {
                while (CharHelpers.IsAsciiDigit(ch) && index < 1_000_000)
                {
                    index = index.WrappingMul(10).WrappingAdd(I32.FromCharUnchecked(ch.WrappingSub('0')));
                    ch = MoveNext(format, ref position);
                }

                while (I32.FromCharUnchecked(ch) == I32.FromCharUnchecked(' '))
                    ch = MoveNext(format, ref position);

                if (I32.FromCharUnchecked(ch) == I32.FromCharUnchecked(','))
                {
                    while (true)
                    {
                        ch = MoveNext(format, ref position);

                        if (I32.FromCharUnchecked(ch) != I32.FromCharUnchecked(' '))
                            break;
                    }

                    if (I32.FromCharUnchecked(ch) == I32.FromCharUnchecked('-'))
                    {
                        leftJustify = true;
                        ch = MoveNext(format, ref position);
                    }

                    width = I32.FromCharUnchecked(ch.WrappingSub('0'));
                    if (U32.FromI32Unchecked(width) >= 10U)
                        ThrowHelpers.ThrowFormatInvalidString(position, ExceptionResource.Format_ExpectedAsciiDigit);

                    ch = MoveNext(format, ref position);
                    while (CharHelpers.IsAsciiDigit(ch) && width < 1_000_000)
                    {
                        width = width.WrappingMul(10).WrappingAdd(I32.FromCharUnchecked(ch.WrappingSub('0')));
                        ch = MoveNext(format, ref position);
                    }

                    while (I32.FromCharUnchecked(ch) == I32.FromCharUnchecked(' '))
                        ch = MoveNext(format, ref position);
                }

                if (I32.FromCharUnchecked(ch) != I32.FromCharUnchecked('}'))
                {
                    if (I32.FromCharUnchecked(ch) != I32.FromCharUnchecked(':'))
                        ThrowHelpers.ThrowFormatInvalidString(position, ExceptionResource.Format_UnclosedFormatItem);

                    var startingPosition = position;
                    while (true)
                    {
                        ch = MoveNext(format, ref position);
                        if (I32.FromCharUnchecked(ch) == I32.FromCharUnchecked('}'))
                            break;

                        if (I32.FromCharUnchecked(ch) == I32.FromCharUnchecked('{'))
                            ThrowHelpers.ThrowFormatInvalidString(position, ExceptionResource.Format_UnclosedFormatItem);
                    }

                    startingPosition = startingPosition.WrappingAdd(1);
                    itemFormatSpan1 = format.Slice(startingPosition, position.WrappingSub(startingPosition));
                }
            }

            position = position.WrappingAdd(1);
            return true;
        }

        /// <summary>
        ///     Appends the UTF-8 formatted representation of an argument
        ///     to the builder, considering alignment and format specifier.
        /// </summary>
        /// <param name="builderRef">Reference to the UTF-8 string builder to append to.</param>
        /// <param name="itemFormatSpan1">The format specifier for the argument, or empty for default.</param>
        /// <param name="arg">The argument to format and append.</param>
        /// <param name="width">The minimum width in UTF-16 code units, or 0 if no alignment is specified.</param>
        /// <param name="leftJustify">
        ///     <see langword="true" /> to left‑justify (pad right);
        ///     <see langword="false" /> to right‑justify (pad left).
        /// </param>
        /// <typeparam name="T">The type of the argument.</typeparam>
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
        ///     Thrown when <paramref name="itemFormatSpan1" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of an argument formatted to UTF-8 instead of being appended directly as
        ///     a character sequence exceeds <see cref="int.MaxValue" /> in builds targeting .NET Standard 2.1
        ///     or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of a non-left-justified argument supplied as a string,
        ///     a character array segment, or character memory exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        private static void Append<T>(ref UnsafeStringBuilder<byte> builderRef, [MustNotSelfAlias] ReadOnlySpan<char> itemFormatSpan1, T? arg, int width, bool leftJustify)
        {
            int bytesWritten;
            int charsWritten;
            if (leftJustify)
            {
                while (!Utf8FormatHelpers.TryFormat(arg, builderRef.Space, out bytesWritten, itemFormatSpan1))
                    builderRef.EnsureCapacity(builderRef.Capacity.WrappingAdd(1));

                charsWritten = Encoding.UTF8.GetCharCount(builderRef.GetSpan(bytesWritten));
                builderRef.Advance(bytesWritten);
                var padding1 = width.WrappingSub(charsWritten);
                if (width > 0 && padding1 > 0)
                    builderRef.Append(' ', padding1);
            }
            else
            {
                if (arg != null)
                {
                    ReadOnlySpan<char> obj;
                    if (typeof(T) == typeof(string))
                        obj = Unsafe.As<T?, string>(ref arg).AsSpan();
                    else if (typeof(T) == typeof(ArraySegment<char>))
                        obj = Unsafe.As<T, ArraySegment<char>>(ref arg).AsSpan();
                    else if (typeof(T) == typeof(ReadOnlyMemory<char>))
                        obj = Unsafe.As<T, ReadOnlyMemory<char>>(ref arg).Span;
                    else if (typeof(T) == typeof(Memory<char>))
                        obj = Unsafe.As<T, Memory<char>>(ref arg).Span;
                    else
                        goto label;

                    charsWritten = obj.Length;
                    var padding = width.WrappingSub(charsWritten);
                    if (padding > 0)
                        builderRef.Append(' ', padding);

                    builderRef.Append(obj);
                    return;
                }

                label:
                using (var temp = UnsafeStringBuilder<byte>.From(stackalloc byte[1024], 0))
                {
                    while (!Utf8FormatHelpers.TryFormat(arg, temp.Space, out bytesWritten, itemFormatSpan1))
                        temp.EnsureCapacity(temp.Capacity.WrappingAdd(1));

                    charsWritten = Encoding.UTF8.GetCharCount(temp.GetSpan(bytesWritten));
                    temp.Advance(bytesWritten);
                    var padding2 = width.WrappingSub(charsWritten);
                    if (padding2 > 0)
                        builderRef.Append(' ', padding2);

                    var buffer1 = temp.AsReadOnlySpan();
                    var buffer2 = MemoryMarshal.CreateReadOnlySpan(ref MemoryMarshal.GetReference(buffer1), buffer1.Length);
                    builderRef.Append(buffer2);
                }
            }
        }

        /// <summary>
        ///     Appends the UTF-8 formatted representation of an argument to the builder,
        ///     using the provided format provider and optional custom formatter.
        /// </summary>
        /// <param name="builderRef">Reference to the UTF-8 string builder to append to.</param>
        /// <param name="provider">
        ///     The <see cref="IFormatProvider" /> to use for formatting; may be <see langword="null" />.
        /// </param>
        /// <param name="customFormatter">
        ///     A custom <see cref="ICustomFormatter" />; may be <see langword="null" />.
        /// </param>
        /// <param name="itemFormat">A cached string for the format specifier; may be updated internally.</param>
        /// <param name="itemFormatSpan1">The format specifier for the argument, or empty for default.</param>
        /// <param name="arg">The argument to format and append.</param>
        /// <param name="width">The minimum width in UTF-16 code units, or 0 if no alignment is specified.</param>
        /// <param name="leftJustify">
        ///     <see langword="true" /> to left‑justify (pad right);
        ///     <see langword="false" /> to right‑justify (pad left).
        /// </param>
        /// <typeparam name="T">The type of the argument.</typeparam>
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
        ///     Thrown when <paramref name="customFormatter" /> is <see langword="null" /> and
        ///     <paramref name="itemFormatSpan1" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="customFormatter" /> is not <see langword="null" />, the custom formatter
        ///     returns <see langword="null" />, and <paramref name="itemFormatSpan1" /> is invalid for the value being
        ///     formatted during fallback formatting.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when <paramref name="customFormatter" /> is <see langword="null" /> and the UTF-8 byte count of
        ///     an argument formatted to UTF-8 instead of being appended directly as a character sequence exceeds
        ///     <see cref="int.MaxValue" /> in builds targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when <paramref name="customFormatter" /> is <see langword="null" /> and the UTF-8 byte count of a
        ///     non-left-justified argument supplied as a string, a character array segment, or character memory exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when <paramref name="customFormatter" /> is not <see langword="null" />, the custom formatter
        ///     returns non-null text, and the UTF-8 byte count of that text exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when <paramref name="customFormatter" /> is not <see langword="null" />, the custom formatter
        ///     returns <see langword="null" />, and the UTF-8 byte count of the text produced by fallback formatting
        ///     exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <remarks>
        ///     When a custom formatter is present but returns <see langword="null" />, the fallback
        ///     order is <c>ISpanFormattable</c> when targeting .NET 6 or later, then
        ///     <see cref="IFormattable" />, and finally <see cref="object.ToString()" />.
        /// </remarks>
        [SkipLocalsInit]
        private static void Append<T>(ref UnsafeStringBuilder<byte> builderRef, IFormatProvider? provider, ICustomFormatter? customFormatter, ref string? itemFormat, [MustNotSelfAlias] ReadOnlySpan<char> itemFormatSpan1, T? arg, int width, bool leftJustify)
        {
            if (customFormatter != null)
            {
                string? format = null;
                if (!itemFormatSpan1.IsEmpty)
                {
                    if (itemFormat == null || !itemFormat.AsSpan().SequenceEqual(itemFormatSpan1))
                        itemFormat = new string(itemFormatSpan1);

                    format = itemFormat;
                }

                var result = customFormatter.Format(format, arg, provider);
                if (result == null)
                {
#if NET6_0_OR_GREATER
                    if (arg is ISpanFormattable)
                    {
                        using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
                        {
                            int spanCharsWritten;
                            while (!FormatHelpers.TryFormat(arg, temp.Space, out spanCharsWritten, itemFormatSpan1, provider))
                                temp.EnsureCapacity(temp.Capacity.WrappingAdd(1));

                            temp.Advance(spanCharsWritten);
                            result = new string(temp.AsReadOnlySpan());
                        }
                    }
                    else
#endif
                    {
                        result = arg is IFormattable formattable ? formattable.ToString(format, provider) : arg?.ToString();
                    }
                }

                var obj = (result ?? "").AsSpan();
                if (width <= obj.Length)
                {
                    builderRef.Append(obj);
                }
                else if (leftJustify)
                {
                    builderRef.Append(obj);
                    builderRef.Append(' ', width.WrappingSub(obj.Length));
                }
                else
                {
                    builderRef.Append(' ', width.WrappingSub(obj.Length));
                    builderRef.Append(obj);
                }

                return;
            }

            int bytesWritten;
            int charsWritten;
            if (leftJustify)
            {
                while (!Utf8FormatHelpers.TryFormat(arg, builderRef.Space, out bytesWritten, itemFormatSpan1, provider))
                    builderRef.EnsureCapacity(builderRef.Capacity.WrappingAdd(1));

                charsWritten = Encoding.UTF8.GetCharCount(builderRef.GetSpan(bytesWritten));
                builderRef.Advance(bytesWritten);
                var padding1 = width.WrappingSub(charsWritten);
                if (width > 0 && padding1 > 0)
                    builderRef.Append(' ', padding1);
            }
            else
            {
                if (arg != null)
                {
                    ReadOnlySpan<char> obj;
                    if (typeof(T) == typeof(string))
                        obj = Unsafe.As<T?, string>(ref arg).AsSpan();
                    else if (typeof(T) == typeof(ArraySegment<char>))
                        obj = Unsafe.As<T, ArraySegment<char>>(ref arg).AsSpan();
                    else if (typeof(T) == typeof(ReadOnlyMemory<char>))
                        obj = Unsafe.As<T, ReadOnlyMemory<char>>(ref arg).Span;
                    else if (typeof(T) == typeof(Memory<char>))
                        obj = Unsafe.As<T, Memory<char>>(ref arg).Span;
                    else
                        goto label;

                    charsWritten = obj.Length;
                    var padding = width.WrappingSub(charsWritten);
                    if (padding > 0)
                        builderRef.Append(' ', padding);

                    builderRef.Append(obj);
                    return;
                }

                label:
                using (var temp = UnsafeStringBuilder<byte>.From(stackalloc byte[1024], 0))
                {
                    while (!Utf8FormatHelpers.TryFormat(arg, temp.Space, out bytesWritten, itemFormatSpan1, provider))
                        temp.EnsureCapacity(temp.Capacity.WrappingAdd(1));

                    charsWritten = Encoding.UTF8.GetCharCount(temp.GetSpan(bytesWritten));
                    temp.Advance(bytesWritten);
                    var padding2 = width.WrappingSub(charsWritten);
                    if (padding2 > 0)
                        builderRef.Append(' ', padding2);

                    var buffer1 = temp.AsReadOnlySpan();
                    var buffer2 = MemoryMarshal.CreateReadOnlySpan(ref MemoryMarshal.GetReference(buffer1), buffer1.Length);
                    builderRef.Append(buffer2);
                }
            }
        }

        /// <summary>
        ///     Advances the position by one character, checks for
        ///     end‑of‑string, and returns the character at the new position.
        /// </summary>
        /// <param name="format">The format string being parsed.</param>
        /// <param name="position">The current position; updated to the next character.</param>
        /// <returns>The character at the new position.</returns>
        /// <exception cref="FormatException">
        ///     Thrown when the end of the string is reached unexpectedly (missing closing brace).
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static char MoveNext(ReadOnlySpan<char> format, ref int position)
        {
            position = position.WrappingAdd(1);
            if (U32.FromI32Unchecked(position) >= U32.FromI32Unchecked(format.Length))
                ThrowHelpers.ThrowFormatInvalidString(position, ExceptionResource.Format_UnclosedFormatItem);

            return format[position];
        }
    }
}