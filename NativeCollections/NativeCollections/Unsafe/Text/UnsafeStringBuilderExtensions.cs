using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Provides extension methods for string builders.
    /// </summary>
    public static partial class UnsafeStringBuilderExtensions
    {
        /// <summary>
        ///     Appends the default line terminator to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the result.</param>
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
        public static void AppendLine(in this UnsafeStringBuilder<char> builder)
        {
            ref var builderRef = ref builder.AsRef();
            var newLine = UnsafeString.NewLine;
            builderRef.EnsureCapacity(builderRef.Length.WrappingAdd(newLine.Length));
            ref var reference = ref MemoryMarshal.GetReference(builderRef.Buffer);
            UnsafeUtilities.Copy(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref reference, Isize.FromI32Unchecked(builderRef.Length))), ref Unsafe.As<char, byte>(ref MemoryMarshal.GetReference(newLine)), Usize.FromI32Unchecked(newLine.Length).WrappingMul(Usize.FromI32Unchecked(Unsafe.SizeOf<char>())));
            builderRef.Advance(newLine.Length);
        }

        /// <summary>
        ///     Appends the specified read-only character span followed by the default line terminator to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the result.</param>
        /// <param name="buffer">The characters to append before the line terminator.</param>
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
        public static void AppendLine(in this UnsafeStringBuilder<char> builder, [MustNotSelfAlias] ReadOnlySpan<char> buffer)
        {
            ref var builderRef = ref builder.AsRef();
            var newLine = UnsafeString.NewLine;
            builderRef.EnsureCapacity(builderRef.Length.WrappingAdd(buffer.Length).WrappingAdd(newLine.Length));
            ref var reference = ref MemoryMarshal.GetReference(builderRef.Buffer);
            UnsafeUtilities.Copy(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref reference, Isize.FromI32Unchecked(builderRef.Length))), ref Unsafe.As<char, byte>(ref MemoryMarshal.GetReference(buffer)), Usize.FromI32Unchecked(buffer.Length).WrappingMul(Usize.FromI32Unchecked(Unsafe.SizeOf<char>())));
            builderRef.Advance(buffer.Length);
            UnsafeUtilities.Copy(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref reference, Isize.FromI32Unchecked(builderRef.Length))), ref Unsafe.As<char, byte>(ref MemoryMarshal.GetReference(newLine)), Usize.FromI32Unchecked(newLine.Length).WrappingMul(Usize.FromI32Unchecked(Unsafe.SizeOf<char>())));
            builderRef.Advance(newLine.Length);
        }

        /// <summary>
        ///     Appends the specified character followed by the default line terminator to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the result.</param>
        /// <param name="value">The character to append before the line terminator.</param>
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
        public static void AppendLine(in this UnsafeStringBuilder<char> builder, char value)
        {
            ref var builderRef = ref builder.AsRef();
            var newLine = UnsafeString.NewLine;
            builderRef.EnsureCapacity(builderRef.Length.WrappingAdd(1).WrappingAdd(newLine.Length));
            builderRef.Buffer[builderRef.Length] = value;
            builderRef.Advance(1);
            ref var reference = ref MemoryMarshal.GetReference(builderRef.Buffer);
            UnsafeUtilities.Copy(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref reference, Isize.FromI32Unchecked(builderRef.Length))), ref Unsafe.As<char, byte>(ref MemoryMarshal.GetReference(newLine)), Usize.FromI32Unchecked(newLine.Length).WrappingMul(Usize.FromI32Unchecked(Unsafe.SizeOf<char>())));
            builderRef.Advance(newLine.Length);
        }

        /// <summary>
        ///     Concatenates the strings of the provided span, using the specified separator between
        ///     each string, then appends the result to the current instance of the string builder.
        /// </summary>
        /// <param name="builder">The string builder to which to append the result.</param>
        /// <param name="separator">The separator to place between values.</param>
        /// <param name="values">The values to join and append.</param>
        /// <typeparam name="T">The type of the values to join.</typeparam>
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendJoin<T>(in this UnsafeStringBuilder<char> builder, char separator, [MustNotSelfAlias] ReadOnlySpan<T> values)
        {
            ref var builderRef = ref builder.AsRef();
            ref var reference = ref MemoryMarshal.GetReference(values);
            for (var i = 0; i < values.Length; i = i.WrappingAdd(1))
            {
                var value = Unsafe.Add(ref reference, Isize.FromI32Unchecked(i));
                if (i != 0)
                    builderRef.Append(separator);

                builderRef.AppendFormat(value);
            }
        }

        /// <summary>
        ///     Concatenates the strings of the provided sequence, using the specified separator between
        ///     each string, then appends the result to the current instance of the string builder.
        /// </summary>
        /// <param name="builder">The string builder to which to append the result.</param>
        /// <param name="separator">The separator to place between values.</param>
        /// <param name="values">The values to join and append.</param>
        /// <typeparam name="T">The type of the values to join.</typeparam>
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
        public static void AppendJoin<T>(in this UnsafeStringBuilder<char> builder, char separator, IEnumerable<T> values)
        {
            ref var builderRef = ref builder.AsRef();
            var first = false;
            foreach (var value in values)
            {
                if (!first)
                    first = true;
                else
                    builderRef.Append(separator);

                builderRef.AppendFormat(value);
            }
        }

        /// <summary>
        ///     Concatenates the strings of the provided span, using the specified separator between
        ///     each string, then appends the result to the current instance of the string builder.
        /// </summary>
        /// <param name="builder">The string builder to which to append the result.</param>
        /// <param name="separator">The separator to place between values.</param>
        /// <param name="values">The values to join and append.</param>
        /// <typeparam name="T">The type of the values to join.</typeparam>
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendJoin<T>(in this UnsafeStringBuilder<char> builder, [MustNotSelfAlias] ReadOnlySpan<char> separator, [MustNotSelfAlias] ReadOnlySpan<T> values)
        {
            ref var builderRef = ref builder.AsRef();
            ref var reference = ref MemoryMarshal.GetReference(values);
            for (var i = 0; i < values.Length; i = i.WrappingAdd(1))
            {
                var value = Unsafe.Add(ref reference, Isize.FromI32Unchecked(i));
                if (i != 0)
                    builderRef.Append(separator);

                builderRef.AppendFormat(value);
            }
        }

        /// <summary>
        ///     Concatenates the strings of the provided sequence, using the specified separator between
        ///     each string, then appends the result to the current instance of the string builder.
        /// </summary>
        /// <param name="builder">The string builder to which to append the result.</param>
        /// <param name="separator">The separator to place between values.</param>
        /// <param name="values">The values to join and append.</param>
        /// <typeparam name="T">The type of the values to join.</typeparam>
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
        public static void AppendJoin<T>(in this UnsafeStringBuilder<char> builder, [MustNotSelfAlias] ReadOnlySpan<char> separator, IEnumerable<T> values)
        {
            ref var builderRef = ref builder.AsRef();
            var first = false;
            foreach (var value in values)
            {
                if (!first)
                    first = true;
                else
                    builderRef.Append(separator);

                builderRef.AppendFormat(value);
            }
        }

        /// <summary>
        ///     Removes all leading white-space characters from this instance.
        /// </summary>
        /// <param name="builder">The string builder to modify.</param>
        public static void TrimStart(in this UnsafeStringBuilder<char> builder)
        {
            ref var builderRef = ref builder.AsRef();
            if (builderRef.IsEmpty)
                return;

            ref var reference = ref MemoryMarshal.GetReference(builderRef.Buffer);
            var start = 0;
            while (start < builderRef.Length && char.IsWhiteSpace(Unsafe.Add(ref reference, Isize.FromI32Unchecked(start))))
                start = start.WrappingAdd(1);

            if (start > 0 && start < builderRef.Length)
            {
                var count = builderRef.Length.WrappingSub(start);
                UnsafeUtilities.Move(ref Unsafe.As<char, byte>(ref reference), ref Unsafe.As<char, byte>(ref Unsafe.Add(ref reference, Isize.FromI32Unchecked(start))), Usize.FromI32Unchecked(count).WrappingMul(Usize.FromI32Unchecked(Unsafe.SizeOf<char>())));
                builderRef.SetLength(count);
            }
            else if (start >= builderRef.Length)
            {
                builderRef.SetLength(0);
            }
        }

        /// <summary>
        ///     Removes all trailing white-space characters from this instance.
        /// </summary>
        /// <param name="builder">The string builder to modify.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void TrimEnd(in this UnsafeStringBuilder<char> builder)
        {
            ref var builderRef = ref builder.AsRef();
            if (builderRef.IsEmpty)
                return;

            ref var reference = ref MemoryMarshal.GetReference(builderRef.Buffer);
            var end = builderRef.Length.WrappingSub(1);
            while (end >= 0 && char.IsWhiteSpace(Unsafe.Add(ref reference, Isize.FromI32Unchecked(end))))
                end = end.WrappingSub(1);

            builderRef.SetLength(end.WrappingAdd(1));
        }

        /// <summary>
        ///     Removes all leading and trailing white-space characters from this instance.
        /// </summary>
        /// <param name="builder">The string builder to modify.</param>
        public static void Trim(in this UnsafeStringBuilder<char> builder)
        {
            ref var builderRef = ref builder.AsRef();
            if (builderRef.IsEmpty)
                return;

            ref var reference = ref MemoryMarshal.GetReference(builderRef.Buffer);
            var start = 0;
            var end = builderRef.Length.WrappingSub(1);
            while (start <= end && char.IsWhiteSpace(Unsafe.Add(ref reference, Isize.FromI32Unchecked(start))))
                start = start.WrappingAdd(1);

            while (end >= start && char.IsWhiteSpace(Unsafe.Add(ref reference, Isize.FromI32Unchecked(end))))
                end = end.WrappingSub(1);

            var newLength = end.WrappingSub(start).WrappingAdd(1);
            if (newLength <= 0)
            {
                builderRef.SetLength(0);
                return;
            }

            if (start > 0)
                UnsafeUtilities.Move(ref Unsafe.As<char, byte>(ref reference), ref Unsafe.As<char, byte>(ref Unsafe.Add(ref reference, Isize.FromI32Unchecked(start))), Usize.FromI32Unchecked(newLength).WrappingMul(Usize.FromI32Unchecked(Unsafe.SizeOf<char>())));

            builderRef.SetLength(newLength);
        }

        /// <summary>
        ///     Pads this instance on the left with spaces to reach the specified total length.
        /// </summary>
        /// <param name="builder">The string builder to modify.</param>
        /// <param name="totalWidth">The total length of the padded sequence.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="totalWidth" /> is negative.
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void PadLeft(in this UnsafeStringBuilder<char> builder, int totalWidth)
        {
            ref var builderRef = ref builder.AsRef();
            builderRef.PadLeft(totalWidth, ' ');
        }

        /// <summary>
        ///     Pads this instance on the right with spaces to reach the specified total length.
        /// </summary>
        /// <param name="builder">The string builder to modify.</param>
        /// <param name="totalWidth">The total length of the padded sequence.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="totalWidth" /> is negative.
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void PadRight(in this UnsafeStringBuilder<char> builder, int totalWidth)
        {
            ref var builderRef = ref builder.AsRef();
            builderRef.PadRight(totalWidth, ' ');
        }

        /// <summary>
        ///     Indicates whether this is uninitialized, empty, or consists only of white-space characters.
        /// </summary>
        /// <param name="builder">The string builder to inspect.</param>
        /// <returns>
        ///     <see langword="true" /> if this is uninitialized, empty, or consists
        ///     only of white-space characters; otherwise, <see langword="false" />.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsNullOrWhiteSpace(in this UnsafeStringBuilder<char> builder)
        {
            ref var builderRef = ref builder.AsRef();
            return UnsafeString.From(builderRef.Text).IsNullOrWhiteSpace();
        }

        /// <summary>
        ///     Appends the string representation of <paramref name="obj" /> using the specified format and provider.
        ///     If <paramref name="obj" /> has no value, nothing is appended.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format specifier for the value.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <typeparam name="T">The type of the value to format.</typeparam>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormat<T>(in this UnsafeStringBuilder<char> builder, T? obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null) where T : struct
        {
            if (!obj.HasValue)
                return;

            builder.AppendFormat(obj.GetValueOrDefault(), format, provider);
        }

        /// <summary>
        ///     Appends the string representation of <paramref name="obj" /> using the specified format and provider.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format specifier for the value.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <typeparam name="T">The type of the value to format.</typeparam>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormat<T>(in this UnsafeStringBuilder<char> builder, T? obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            int charsWritten;
            while (!FormatHelpers.TryFormat(obj, builderRef.Space, out charsWritten, format, provider))
                builderRef.EnsureCapacity(builderRef.Capacity.WrappingAdd(1));

            builderRef.Advance(charsWritten);
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="_">The format string, which is ignored by this overload.</param>
        /// <param name="__">The format provider, which is ignored by this overload.</param>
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormattable(in this UnsafeStringBuilder<char> builder, bool obj, [MustNotSelfAlias] ReadOnlySpan<char> _ = default, IFormatProvider? __ = null)
        {
            ref var builderRef = ref builder.AsRef();
            int charsWritten;
            while (!obj.TryFormat(builderRef.Space, out charsWritten))
                builderRef.EnsureCapacity(builderRef.Capacity.WrappingAdd(1));

            builderRef.Advance(charsWritten);
        }

#if NET6_0_OR_GREATER
        /// <summary>
        ///     Appends the interpolated string produced by the specified handler to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="handler">The interpolated string handler to append.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendInterpolated([MustBePinned] in this UnsafeStringBuilder<char> builder, [InterpolatedStringHandlerArgument("builder")] ref UnsafeStringBuilderUtf16InterpolatedStringHandler handler)
        {
        }

        /// <summary>
        ///     Appends the interpolated string produced by the specified handler to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <param name="handler">The interpolated string handler to append.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendInterpolated([MustBePinned] in this UnsafeStringBuilder<char> builder, IFormatProvider? provider, [InterpolatedStringHandlerArgument("builder", "provider")] ref UnsafeStringBuilderUtf16InterpolatedStringHandler handler)
        {
        }

        /// <summary>
        ///     Appends the formatted string produced by the specified handler to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="handler">The interpolated string handler to append.</param>
        /// <param name="clear">
        ///     <see langword="true" /> to clear the handler; otherwise, <see langword="false" />.
        /// </param>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormatted(in this UnsafeStringBuilder<char> builder, [MustNotSelfAlias] ref DefaultInterpolatedStringHandler handler, bool clear = true)
        {
            ref var builderRef = ref builder.AsRef();

#if NET10_0_OR_GREATER
            builderRef.Append(handler.Text);
            if (clear)
                handler.Clear();
#else
            ReadOnlySpan<char> buffer = clear ? handler.ToStringAndClear() : handler.ToString();
            builderRef.Append(buffer);
#endif
        }

        /// <summary>
        ///     Appends the formatted string produced by the specified handler to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <param name="handler">The interpolated string handler to append.</param>
        /// <param name="clear">
        ///     <see langword="true" /> to clear the handler; otherwise, <see langword="false" />.
        /// </param>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormatted(in this UnsafeStringBuilder<char> builder, IFormatProvider? provider, [MustNotSelfAlias] [InterpolatedStringHandlerArgument("provider")] ref DefaultInterpolatedStringHandler handler, bool clear = true)
        {
            ref var builderRef = ref builder.AsRef();

#if NET10_0_OR_GREATER
            builderRef.Append(handler.Text);
            if (clear)
                handler.Clear();
#else
            ReadOnlySpan<char> buffer = clear ? handler.ToStringAndClear() : handler.ToString();
            builderRef.Append(buffer);
#endif
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <typeparam name="T">The type of the value to format.</typeparam>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormattable<T>(in this UnsafeStringBuilder<char> builder, T obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null) where T : ISpanFormattable
        {
            ref var builderRef = ref builder.AsRef();
            int charsWritten;
            while (!obj.TryFormat(builderRef.Space, out charsWritten, format, provider))
                builderRef.EnsureCapacity(builderRef.Capacity.WrappingAdd(1));

            builderRef.Advance(charsWritten);
        }
#else
        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormattable(in this UnsafeStringBuilder<char> builder, decimal obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            int charsWritten;
            while (!obj.TryFormat(builderRef.Space, out charsWritten, format, provider))
                builderRef.EnsureCapacity(builderRef.Capacity.WrappingAdd(1));

            builderRef.Advance(charsWritten);
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormattable(in this UnsafeStringBuilder<char> builder, DateTime obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            int charsWritten;
            while (!obj.TryFormat(builderRef.Space, out charsWritten, format, provider))
                builderRef.EnsureCapacity(builderRef.Capacity.WrappingAdd(1));

            builderRef.Advance(charsWritten);
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormattable(in this UnsafeStringBuilder<char> builder, byte obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            int charsWritten;
            while (!obj.TryFormat(builderRef.Space, out charsWritten, format, provider))
                builderRef.EnsureCapacity(builderRef.Capacity.WrappingAdd(1));

            builderRef.Advance(charsWritten);
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormattable(in this UnsafeStringBuilder<char> builder, DateTimeOffset obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            int charsWritten;
            while (!obj.TryFormat(builderRef.Space, out charsWritten, format, provider))
                builderRef.EnsureCapacity(builderRef.Capacity.WrappingAdd(1));

            builderRef.Advance(charsWritten);
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormattable(in this UnsafeStringBuilder<char> builder, double obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            int charsWritten;
            while (!obj.TryFormat(builderRef.Space, out charsWritten, format, provider))
                builderRef.EnsureCapacity(builderRef.Capacity.WrappingAdd(1));

            builderRef.Advance(charsWritten);
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="_">The format provider, which is ignored by this overload.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormattable(in this UnsafeStringBuilder<char> builder, Guid obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? _ = null)
        {
            ref var builderRef = ref builder.AsRef();
            int charsWritten;
            while (!obj.TryFormat(builderRef.Space, out charsWritten, format))
                builderRef.EnsureCapacity(builderRef.Capacity.WrappingAdd(1));

            builderRef.Advance(charsWritten);
        }

#if NET5_0_OR_GREATER
        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormattable(in this UnsafeStringBuilder<char> builder, Half obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            int charsWritten;
            while (!obj.TryFormat(builderRef.Space, out charsWritten, format, provider))
                builderRef.EnsureCapacity(builderRef.Capacity.WrappingAdd(1));

            builderRef.Advance(charsWritten);
        }
#endif

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormattable(in this UnsafeStringBuilder<char> builder, short obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            int charsWritten;
            while (!obj.TryFormat(builderRef.Space, out charsWritten, format, provider))
                builderRef.EnsureCapacity(builderRef.Capacity.WrappingAdd(1));

            builderRef.Advance(charsWritten);
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormattable(in this UnsafeStringBuilder<char> builder, int obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            int charsWritten;
            while (!obj.TryFormat(builderRef.Space, out charsWritten, format, provider))
                builderRef.EnsureCapacity(builderRef.Capacity.WrappingAdd(1));

            builderRef.Advance(charsWritten);
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormattable(in this UnsafeStringBuilder<char> builder, long obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            int charsWritten;
            while (!obj.TryFormat(builderRef.Space, out charsWritten, format, provider))
                builderRef.EnsureCapacity(builderRef.Capacity.WrappingAdd(1));

            builderRef.Advance(charsWritten);
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormattable(in this UnsafeStringBuilder<char> builder, sbyte obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            int charsWritten;
            while (!obj.TryFormat(builderRef.Space, out charsWritten, format, provider))
                builderRef.EnsureCapacity(builderRef.Capacity.WrappingAdd(1));

            builderRef.Advance(charsWritten);
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormattable(in this UnsafeStringBuilder<char> builder, float obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            int charsWritten;
            while (!obj.TryFormat(builderRef.Space, out charsWritten, format, provider))
                builderRef.EnsureCapacity(builderRef.Capacity.WrappingAdd(1));

            builderRef.Advance(charsWritten);
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormattable(in this UnsafeStringBuilder<char> builder, TimeSpan obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            int charsWritten;
            while (!obj.TryFormat(builderRef.Space, out charsWritten, format, provider))
                builderRef.EnsureCapacity(builderRef.Capacity.WrappingAdd(1));

            builderRef.Advance(charsWritten);
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormattable(in this UnsafeStringBuilder<char> builder, ushort obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            int charsWritten;
            while (!obj.TryFormat(builderRef.Space, out charsWritten, format, provider))
                builderRef.EnsureCapacity(builderRef.Capacity.WrappingAdd(1));

            builderRef.Advance(charsWritten);
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormattable(in this UnsafeStringBuilder<char> builder, uint obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            int charsWritten;
            while (!obj.TryFormat(builderRef.Space, out charsWritten, format, provider))
                builderRef.EnsureCapacity(builderRef.Capacity.WrappingAdd(1));

            builderRef.Advance(charsWritten);
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormattable(in this UnsafeStringBuilder<char> builder, ulong obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            int charsWritten;
            while (!obj.TryFormat(builderRef.Space, out charsWritten, format, provider))
                builderRef.EnsureCapacity(builderRef.Capacity.WrappingAdd(1));

            builderRef.Advance(charsWritten);
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormattable(in this UnsafeStringBuilder<char> builder, nint obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            if (Environment.Is64BitProcess)
                builder.AppendFormattable(I64.FromIsizeUnchecked(obj), format, provider);
            else
                builder.AppendFormattable(I32.FromIsizeUnchecked(obj), format, provider);
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormattable(in this UnsafeStringBuilder<char> builder, nuint obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            if (Environment.Is64BitProcess)
                builder.AppendFormattable(U64.FromUsizeUnchecked(obj), format, provider);
            else
                builder.AppendFormattable(U32.FromUsizeUnchecked(obj), format, provider);
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="_">The format string, which is ignored by this overload.</param>
        /// <param name="__">The format provider, which is ignored by this overload.</param>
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
        /// <exception cref="NullReferenceException">Thrown if <paramref name="obj" /> is null.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormattable(in this UnsafeStringBuilder<char> builder, Version obj, [MustNotSelfAlias] ReadOnlySpan<char> _ = default, IFormatProvider? __ = null)
        {
            ref var builderRef = ref builder.AsRef();
            int charsWritten;
            while (!obj.TryFormat(builderRef.Space, out charsWritten))
                builderRef.EnsureCapacity(builderRef.Capacity.WrappingAdd(1));

            builderRef.Advance(charsWritten);
        }
#endif

        /// <summary>
        ///     Searches the stored bytes for the first occurrence of the UTF-8 encoding of
        ///     <paramref name="buffer" />.
        /// </summary>
        /// <param name="builder">The string builder to search.</param>
        /// <param name="buffer">The sequence to search for.</param>
        /// <returns>
        ///     The zero-based UTF-16 code unit index of the first occurrence of the specified sequence; otherwise, -1.
        /// </returns>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of <paramref name="buffer" /> exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <remarks>
        ///     The returned index is a UTF-16 code unit index in the decoded UTF-8 text, not a byte offset.
        /// </remarks>
        [SkipLocalsInit]
        public static int IndexOf(in this UnsafeStringBuilder<byte> builder, ReadOnlySpan<char> buffer)
        {
            ref var builderRef = ref builder.AsRef();
            var byteCount = Encoding.UTF8.GetByteCount(buffer);
            using (var bytes = byteCount <= 1024 ? UnsafeListBuilder<byte>.From(stackalloc byte[byteCount], byteCount) : UnsafeListBuilder<byte>.Create(byteCount, byteCount))
            {
                Encoding.UTF8.GetBytes(buffer, bytes.AsSpan());
                var byteIndex = builderRef.IndexOf(bytes.AsReadOnlySpan());
                return byteIndex < 0 ? -1 : Encoding.UTF8.GetCharCount(builderRef.Text.Slice(0, byteIndex));
            }
        }

        /// <summary>
        ///     Searches the stored bytes for the last occurrence of the UTF-8 encoding of
        ///     <paramref name="buffer" />.
        /// </summary>
        /// <param name="builder">The string builder to search.</param>
        /// <param name="buffer">The sequence to search for.</param>
        /// <returns>
        ///     The zero-based UTF-16 code unit index of the last occurrence of the specified sequence; otherwise, -1.
        /// </returns>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of <paramref name="buffer" /> exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <remarks>
        ///     The returned index is a UTF-16 code unit index in the decoded UTF-8 text, not a byte offset.
        /// </remarks>
        [SkipLocalsInit]
        public static int LastIndexOf(in this UnsafeStringBuilder<byte> builder, ReadOnlySpan<char> buffer)
        {
            ref var builderRef = ref builder.AsRef();
            var byteCount = Encoding.UTF8.GetByteCount(buffer);
            using (var bytes = byteCount <= 1024 ? UnsafeListBuilder<byte>.From(stackalloc byte[byteCount], byteCount) : UnsafeListBuilder<byte>.Create(byteCount, byteCount))
            {
                Encoding.UTF8.GetBytes(buffer, bytes.AsSpan());
                var byteIndex = builderRef.LastIndexOf(bytes.AsReadOnlySpan());
                return byteIndex < 0 ? -1 : Encoding.UTF8.GetCharCount(builderRef.Text.Slice(0, byteIndex));
            }
        }

        /// <summary>
        ///     Searches the decoded text for the first occurrence of any UTF-16 code unit in
        ///     <paramref name="buffer" />.
        /// </summary>
        /// <param name="builder">The string builder to search.</param>
        /// <param name="buffer">The values to search for.</param>
        /// <returns>
        ///     The zero-based UTF-16 code unit index of the first occurrence of any of the specified values; otherwise,
        ///     -1.
        /// </returns>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <remarks>
        ///     The search uses the UTF-16 code units obtained by decoding the stored UTF-8 bytes, so a search
        ///     value can match an individual surrogate code unit.
        /// </remarks>
        [SkipLocalsInit]
        public static int IndexOfAny(in this UnsafeStringBuilder<byte> builder, ReadOnlySpan<char> buffer)
        {
            ref var builderRef = ref builder.AsRef();
            var text = builderRef.Text;
            var charCount = Encoding.UTF8.GetCharCount(text);
            using (var chars = charCount <= 512 ? UnsafeListBuilder<char>.From(stackalloc char[charCount], charCount) : UnsafeListBuilder<char>.Create(charCount, charCount))
            {
                Encoding.UTF8.GetChars(text, chars.AsSpan());
                return chars.AsReadOnlySpan().IndexOfAny(buffer);
            }
        }

        /// <summary>
        ///     Searches the decoded text for the last occurrence of any UTF-16 code unit in
        ///     <paramref name="buffer" />.
        /// </summary>
        /// <param name="builder">The string builder to search.</param>
        /// <param name="buffer">The values to search for.</param>
        /// <returns>
        ///     The zero-based UTF-16 code unit index of the last occurrence of any of the specified values; otherwise,
        ///     -1.
        /// </returns>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <remarks>
        ///     The search uses the UTF-16 code units obtained by decoding the stored UTF-8 bytes, so a search
        ///     value can match an individual surrogate code unit.
        /// </remarks>
        [SkipLocalsInit]
        public static int LastIndexOfAny(in this UnsafeStringBuilder<byte> builder, ReadOnlySpan<char> buffer)
        {
            ref var builderRef = ref builder.AsRef();
            var text = builderRef.Text;
            var charCount = Encoding.UTF8.GetCharCount(text);
            using (var chars = charCount <= 512 ? UnsafeListBuilder<char>.From(stackalloc char[charCount], charCount) : UnsafeListBuilder<char>.Create(charCount, charCount))
            {
                Encoding.UTF8.GetChars(text, chars.AsSpan());
                return chars.AsReadOnlySpan().LastIndexOfAny(buffer);
            }
        }

        /// <summary>
        ///     Determines whether the stored byte sequence contains the UTF-8 encoding of
        ///     <paramref name="buffer" />.
        /// </summary>
        /// <param name="builder">The string builder to search.</param>
        /// <param name="buffer">The sequence to search for.</param>
        /// <returns>
        ///     <see langword="true" /> if the builder contains the
        ///     specified sequence; otherwise, <see langword="false" />.
        /// </returns>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of <paramref name="buffer" /> exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        public static bool Contains(in this UnsafeStringBuilder<byte> builder, ReadOnlySpan<char> buffer)
        {
            ref var builderRef = ref builder.AsRef();
            var byteCount = Encoding.UTF8.GetByteCount(buffer);
            using (var bytes = byteCount <= 1024 ? UnsafeListBuilder<byte>.From(stackalloc byte[byteCount], byteCount) : UnsafeListBuilder<byte>.Create(byteCount, byteCount))
            {
                Encoding.UTF8.GetBytes(buffer, bytes.AsSpan());
                return builderRef.Contains(bytes.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Removes all occurrences of the UTF-8 encoding of <paramref name="buffer" /> from the stored
        ///     byte sequence.
        /// </summary>
        /// <param name="builder">The string builder to modify.</param>
        /// <param name="buffer">The character sequence to remove.</param>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of <paramref name="buffer" /> exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        public static void Remove(in this UnsafeStringBuilder<byte> builder, [MustNotSelfAlias] ReadOnlySpan<char> buffer)
        {
            ref var builderRef = ref builder.AsRef();
            var byteCount = Encoding.UTF8.GetByteCount(buffer);
            using (var bytes = byteCount <= 1024 ? UnsafeListBuilder<byte>.From(stackalloc byte[byteCount], byteCount) : UnsafeListBuilder<byte>.Create(byteCount, byteCount))
            {
                Encoding.UTF8.GetBytes(buffer, bytes.AsSpan());
                builderRef.Remove(bytes.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Inserts the sequence of characters into this instance at the specified character position.
        /// </summary>
        /// <param name="builder">The string builder to modify.</param>
        /// <param name="startIndex">The zero-based UTF-16 code unit index at which to start the operation.</param>
        /// <param name="buffer">The sequence to insert.</param>
        /// <returns><see langword="true" /> if the operation succeeded; otherwise, <see langword="false" />.</returns>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of <paramref name="buffer" /> exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="startIndex" /> specifies a valid insertion position and the resulting length
        ///     exceeds <see cref="int.MaxValue" /> bytes.
        /// </exception>
        /// <remarks>
        ///     <paramref name="startIndex" /> is a character position, not a byte offset. It is
        ///     validated against the decoded character count and mapped to the corresponding
        ///     UTF-8 byte offset before the bytes are inserted. The index counts UTF-16 code units.
        ///     An index inside a surrogate pair returns <see langword="false" /> without changing the buffer.
        /// </remarks>
        [SkipLocalsInit]
        public static bool Insert(in this UnsafeStringBuilder<byte> builder, int startIndex, [MustNotSelfAlias] ReadOnlySpan<char> buffer)
        {
            ref var builderRef = ref builder.AsRef();
            var byteCount = Encoding.UTF8.GetByteCount(buffer);
            var text = builderRef.Text;
            var charCount = Encoding.UTF8.GetCharCount(text);
            if (U32.FromI32Unchecked(startIndex) > U32.FromI32Unchecked(charCount))
                return false;

            int byteIndex;
            using (var chars = charCount <= 512 ? UnsafeListBuilder<char>.From(stackalloc char[charCount], charCount) : UnsafeListBuilder<char>.Create(charCount, charCount))
            {
                var decoded = chars.AsSpan();
                Encoding.UTF8.GetChars(text, decoded);
                if (startIndex < charCount && char.IsLowSurrogate(decoded[startIndex]))
                    return false;

                var prefix = decoded.Slice(0, startIndex);
                if (prefix.IndexOf('\uFFFD') >= 0)
                    Encoding.UTF8.GetDecoder().Convert(text, prefix, true, out byteIndex, out _, out _);
                else
                    byteIndex = Encoding.UTF8.GetByteCount(prefix);
            }

            using (var bytes = byteCount <= 1024 ? UnsafeListBuilder<byte>.From(stackalloc byte[byteCount], byteCount) : UnsafeListBuilder<byte>.Create(byteCount, byteCount))
            {
                Encoding.UTF8.GetBytes(buffer, bytes.AsSpan());
                return builderRef.Insert(byteIndex, bytes.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Replaces all occurrences of the UTF-8 encoding of <paramref name="oldValue" /> in the stored
        ///     byte sequence with the UTF-8 encoding of <paramref name="newValue" />.
        /// </summary>
        /// <param name="builder">The string builder to modify.</param>
        /// <param name="oldValue">The sequence to replace.</param>
        /// <param name="newValue">The replacement sequence.</param>
        /// <returns>
        ///     <see langword="true" /> if the replacement operation succeeded; otherwise, <see langword="false" />.
        /// </returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the result of the replacement would exceed <see cref="int.MaxValue" /> bytes.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the combined UTF-8 byte count of the old and new values exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of <paramref name="oldValue" /> exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of <paramref name="newValue" /> exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        public static bool Replace(in this UnsafeStringBuilder<byte> builder, [MustNotSelfAlias] ReadOnlySpan<char> oldValue, [MustNotSelfAlias] ReadOnlySpan<char> newValue)
        {
            ref var builderRef = ref builder.AsRef();
            var oldByteCount = Encoding.UTF8.GetByteCount(oldValue);
            var newByteCount = Encoding.UTF8.GetByteCount(newValue);
            var byteCount = oldByteCount + newByteCount;
            using (var bytes = byteCount <= 1024 ? UnsafeListBuilder<byte>.From(stackalloc byte[byteCount], byteCount) : UnsafeListBuilder<byte>.Create(byteCount, byteCount))
            {
                var oldBytes = bytes.AsSpan().Slice(0, oldByteCount);
                var newBytes = bytes.AsSpan().Slice(oldByteCount);
                Encoding.UTF8.GetBytes(oldValue, oldBytes);
                Encoding.UTF8.GetBytes(newValue, newBytes);
                return builderRef.Replace(oldBytes, newBytes);
            }
        }

        /// <summary>
        ///     Determines whether the stored byte sequence starts with the UTF-8 encoding of
        ///     <paramref name="buffer" />.
        /// </summary>
        /// <param name="builder">The string builder to search.</param>
        /// <param name="buffer">The sequence to search for.</param>
        /// <returns>
        ///     <see langword="true" /> if this starts with the specified sequence; otherwise, <see langword="false" />.
        /// </returns>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of <paramref name="buffer" /> exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        public static bool StartsWith(in this UnsafeStringBuilder<byte> builder, ReadOnlySpan<char> buffer)
        {
            ref var builderRef = ref builder.AsRef();
            var byteCount = Encoding.UTF8.GetByteCount(buffer);
            using (var bytes = byteCount <= 1024 ? UnsafeListBuilder<byte>.From(stackalloc byte[byteCount], byteCount) : UnsafeListBuilder<byte>.Create(byteCount, byteCount))
            {
                Encoding.UTF8.GetBytes(buffer, bytes.AsSpan());
                return builderRef.StartsWith(bytes.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Determines whether the stored byte sequence ends with the UTF-8 encoding of
        ///     <paramref name="buffer" />.
        /// </summary>
        /// <param name="builder">The string builder to search.</param>
        /// <param name="buffer">The sequence to search for.</param>
        /// <returns>
        ///     <see langword="true" /> if this ends with the specified sequence; otherwise, <see langword="false" />.
        /// </returns>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of <paramref name="buffer" /> exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        public static bool EndsWith(in this UnsafeStringBuilder<byte> builder, ReadOnlySpan<char> buffer)
        {
            ref var builderRef = ref builder.AsRef();
            var byteCount = Encoding.UTF8.GetByteCount(buffer);
            using (var bytes = byteCount <= 1024 ? UnsafeListBuilder<byte>.From(stackalloc byte[byteCount], byteCount) : UnsafeListBuilder<byte>.Create(byteCount, byteCount))
            {
                Encoding.UTF8.GetBytes(buffer, bytes.AsSpan());
                return builderRef.EndsWith(bytes.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Determines the relative order of the byte sequences by comparing the contents of this instance
        ///     with the UTF-8 encoding of <paramref name="buffer" />.
        /// </summary>
        /// <param name="builder">The string builder to inspect.</param>
        /// <param name="buffer">The sequence to compare with this.</param>
        /// <returns>A value that indicates the relative order of the sequences.</returns>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of <paramref name="buffer" /> exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        public static int Compare(in this UnsafeStringBuilder<byte> builder, ReadOnlySpan<char> buffer)
        {
            ref var builderRef = ref builder.AsRef();
            var byteCount = Encoding.UTF8.GetByteCount(buffer);
            using (var bytes = byteCount <= 1024 ? UnsafeListBuilder<byte>.From(stackalloc byte[byteCount], byteCount) : UnsafeListBuilder<byte>.Create(byteCount, byteCount))
            {
                Encoding.UTF8.GetBytes(buffer, bytes.AsSpan());
                return builderRef.Compare(bytes.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Appends a specified number of copies of the specified character to this instance, encoded as
        ///     UTF-8.
        /// </summary>
        /// <param name="builder">The string builder to which to append the result.</param>
        /// <param name="value">The character to append.</param>
        /// <param name="repeatCount">The number of times to append the character.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="repeatCount" /> is negative.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the byte count required for <paramref name="repeatCount" /> copies exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [SkipLocalsInit]
        public static void Append(in this UnsafeStringBuilder<byte> builder, char value, int repeatCount)
        {
            ThrowHelpers.ThrowIfNegative(repeatCount, ExceptionArgument.repeatCount);
            ref var builderRef = ref builder.AsRef();
            ReadOnlySpan<char> buffer = stackalloc char[1] { value };
            var byteCount = Encoding.UTF8.GetByteCount(buffer);
            builderRef.EnsureCapacity(builderRef.Length.WrappingAdd(byteCount * repeatCount));
            Span<byte> bytes = stackalloc byte[byteCount];
            Encoding.UTF8.GetBytes(buffer, bytes);
            ref var destination = ref MemoryMarshal.GetReference(builderRef.Space);
            ref var source = ref MemoryMarshal.GetReference(bytes);
            switch (byteCount)
            {
                case 1:
                    UnsafeUtilities.Fill(ref destination, source, Usize.FromI32Unchecked(repeatCount));
                    break;

                case 2:
                    UnsafeUtilities.Fill(ref destination, Unsafe.ReadUnaligned<Utf8FormatHelpers.DummyBytes2>(ref source), Usize.FromI32Unchecked(repeatCount));
                    break;

                case 3:
                    UnsafeUtilities.Fill(ref destination, Unsafe.ReadUnaligned<Utf8FormatHelpers.DummyBytes3>(ref source), Usize.FromI32Unchecked(repeatCount));
                    break;
            }

            builderRef.Advance(byteCount.WrappingMul(repeatCount));
        }

        /// <summary>
        ///     Appends the specified read-only character span to this instance, encoded as UTF-8.
        /// </summary>
        /// <param name="builder">The string builder to which to append the result.</param>
        /// <param name="buffer">The characters to append.</param>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of <paramref name="buffer" /> exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the UTF-8 byte count of <paramref name="buffer" /> does not exceed <see cref="int.MaxValue" /> and the
        ///     resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void Append(in this UnsafeStringBuilder<byte> builder, [MustNotSelfAlias] ReadOnlySpan<char> buffer)
        {
            ref var builderRef = ref builder.AsRef();
            var byteCount = Encoding.UTF8.GetByteCount(buffer);
            builderRef.EnsureCapacity(builderRef.Length.WrappingAdd(byteCount));
            var bytes = builderRef.GetSpan(byteCount);
            Encoding.UTF8.GetBytes(buffer, bytes);
            builderRef.Advance(bytes.Length);
        }

        /// <summary>
        ///     Appends the specified character to this instance, encoded as UTF-8.
        /// </summary>
        /// <param name="builder">The string builder to which to append the result.</param>
        /// <param name="value">The character to append.</param>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [SkipLocalsInit]
        public static void Append(in this UnsafeStringBuilder<byte> builder, char value)
        {
            ReadOnlySpan<char> buffer = stackalloc char[1] { value };
            builder.Append(buffer);
        }

        /// <summary>
        ///     Appends the default line terminator to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the result.</param>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendLine(in this UnsafeStringBuilder<byte> builder)
        {
            ref var builderRef = ref builder.AsRef();
            var newLine = UnsafeString.NewLineUtf8;
            builderRef.Append(newLine);
        }

        /// <summary>
        ///     Appends the specified read-only character span followed by the default line terminator to this
        ///     instance, encoded as UTF-8.
        /// </summary>
        /// <param name="builder">The string builder to which to append the result.</param>
        /// <param name="buffer">The characters to append before the line terminator.</param>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of <paramref name="buffer" /> exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the UTF-8 byte count of <paramref name="buffer" /> does not exceed <see cref="int.MaxValue" /> and the
        ///     resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public static void AppendLine(in this UnsafeStringBuilder<byte> builder, [MustNotSelfAlias] ReadOnlySpan<char> buffer)
        {
            ref var builderRef = ref builder.AsRef();
            var newLine = UnsafeString.NewLineUtf8;
            var byteCount = Encoding.UTF8.GetByteCount(buffer);
            builderRef.EnsureCapacity(builderRef.Length.WrappingAdd(byteCount).WrappingAdd(newLine.Length));
            var bytes = builderRef.GetSpan(byteCount);
            Encoding.UTF8.GetBytes(buffer, bytes);
            builderRef.Advance(bytes.Length);
            UnsafeUtilities.Copy(ref Unsafe.AddByteOffset(ref MemoryMarshal.GetReference(builderRef.Buffer), Isize.FromI32Unchecked(builderRef.Length)), ref MemoryMarshal.GetReference(newLine), Usize.FromI32Unchecked(newLine.Length));
            builderRef.Advance(newLine.Length);
        }

        /// <summary>
        ///     Appends the specified character followed by the default line terminator to this instance,
        ///     encoded as UTF-8.
        /// </summary>
        /// <param name="builder">The string builder to which to append the result.</param>
        /// <param name="value">The character to append before the line terminator.</param>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [SkipLocalsInit]
        public static void AppendLine(in this UnsafeStringBuilder<byte> builder, char value)
        {
            ReadOnlySpan<char> buffer = stackalloc char[1] { value };
            builder.AppendLine(buffer);
        }

        /// <summary>
        ///     Appends the specified read-only byte span followed by the default line terminator to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the result.</param>
        /// <param name="buffer">The bytes to append before the line terminator.</param>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public static void AppendLine(in this UnsafeStringBuilder<byte> builder, [MustNotSelfAlias] ReadOnlySpan<byte> buffer)
        {
            ref var builderRef = ref builder.AsRef();
            var newLine = UnsafeString.NewLineUtf8;
            builderRef.EnsureCapacity(builderRef.Length.WrappingAdd(buffer.Length).WrappingAdd(newLine.Length));
            ref var reference = ref MemoryMarshal.GetReference(builderRef.Buffer);
            UnsafeUtilities.Copy(ref Unsafe.AddByteOffset(ref reference, Isize.FromI32Unchecked(builderRef.Length)), ref MemoryMarshal.GetReference(buffer), Usize.FromI32Unchecked(buffer.Length));
            builderRef.Advance(buffer.Length);
            UnsafeUtilities.Copy(ref Unsafe.AddByteOffset(ref reference, Isize.FromI32Unchecked(builderRef.Length)), ref MemoryMarshal.GetReference(newLine), Usize.FromI32Unchecked(newLine.Length));
            builderRef.Advance(newLine.Length);
        }

        /// <summary>
        ///     Appends the specified byte followed by the default line terminator to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the result.</param>
        /// <param name="value">The byte to append before the line terminator.</param>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public static void AppendLine(in this UnsafeStringBuilder<byte> builder, byte value)
        {
            ref var builderRef = ref builder.AsRef();
            var newLine = UnsafeString.NewLineUtf8;
            builderRef.EnsureCapacity(builderRef.Length.WrappingAdd(1).WrappingAdd(newLine.Length));
            builderRef.Buffer[builderRef.Length] = value;
            builderRef.Advance(1);
            ref var reference = ref MemoryMarshal.GetReference(builderRef.Buffer);
            UnsafeUtilities.Copy(ref Unsafe.AddByteOffset(ref reference, Isize.FromI32Unchecked(builderRef.Length)), ref MemoryMarshal.GetReference(newLine), Usize.FromI32Unchecked(newLine.Length));
            builderRef.Advance(newLine.Length);
        }

        /// <summary>
        ///     Concatenates the strings of the provided span, using the specified separator between
        ///     each string, then appends the result to the current instance of the string builder.
        /// </summary>
        /// <param name="builder">The string builder to which to append the result.</param>
        /// <param name="separator">The separator to place between values.</param>
        /// <param name="values">The values to join and append.</param>
        /// <typeparam name="T">The type of the values to join.</typeparam>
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
        ///     Thrown when the joined UTF-16 text exceeds <see cref="int.MaxValue" /> characters.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the UTF-8 byte count of the joined text does not exceed <see cref="int.MaxValue" /> and the resulting
        ///     length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the joined text exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        public static void AppendJoin<T>(in this UnsafeStringBuilder<byte> builder, char separator, [MustNotSelfAlias] ReadOnlySpan<T> values)
        {
            ref var builderRef = ref builder.AsRef();
            using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
            {
                temp.AppendJoin(separator, values);
                builderRef.Append(temp.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Concatenates the strings of the provided sequence, using the specified separator between
        ///     each string, then appends the result to the current instance of the string builder.
        /// </summary>
        /// <param name="builder">The string builder to which to append the result.</param>
        /// <param name="separator">The separator to place between values.</param>
        /// <param name="values">The values to join and append.</param>
        /// <typeparam name="T">The type of the values to join.</typeparam>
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
        ///     Thrown when the joined UTF-16 text exceeds <see cref="int.MaxValue" /> characters.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the UTF-8 byte count of the joined text does not exceed <see cref="int.MaxValue" /> and the resulting
        ///     length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the joined text exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        public static void AppendJoin<T>(in this UnsafeStringBuilder<byte> builder, char separator, IEnumerable<T> values)
        {
            ref var builderRef = ref builder.AsRef();
            using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
            {
                temp.AppendJoin(separator, values);
                builderRef.Append(temp.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Concatenates the strings of the provided span, using the specified separator between
        ///     each string, then appends the result to the current instance of the string builder.
        /// </summary>
        /// <param name="builder">The string builder to which to append the result.</param>
        /// <param name="separator">The separator to place between values.</param>
        /// <param name="values">The values to join and append.</param>
        /// <typeparam name="T">The type of the values to join.</typeparam>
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
        ///     Thrown when the joined UTF-16 text exceeds <see cref="int.MaxValue" /> characters.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the UTF-8 byte count of the joined text does not exceed <see cref="int.MaxValue" /> and the resulting
        ///     length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the joined text exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        public static void AppendJoin<T>(in this UnsafeStringBuilder<byte> builder, [MustNotSelfAlias] ReadOnlySpan<char> separator, [MustNotSelfAlias] ReadOnlySpan<T> values)
        {
            ref var builderRef = ref builder.AsRef();
            using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
            {
                temp.AppendJoin(separator, values);
                builderRef.Append(temp.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Concatenates the strings of the provided sequence, using the specified separator between
        ///     each string, then appends the result to the current instance of the string builder.
        /// </summary>
        /// <param name="builder">The string builder to which to append the result.</param>
        /// <param name="separator">The separator to place between values.</param>
        /// <param name="values">The values to join and append.</param>
        /// <typeparam name="T">The type of the values to join.</typeparam>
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
        ///     Thrown when the joined UTF-16 text exceeds <see cref="int.MaxValue" /> characters.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the UTF-8 byte count of the joined text does not exceed <see cref="int.MaxValue" /> and the resulting
        ///     length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the joined text exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        public static void AppendJoin<T>(in this UnsafeStringBuilder<byte> builder, [MustNotSelfAlias] ReadOnlySpan<char> separator, IEnumerable<T> values)
        {
            ref var builderRef = ref builder.AsRef();
            using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
            {
                temp.AppendJoin(separator, values);
                builderRef.Append(temp.AsReadOnlySpan());
            }
        }

#if NET6_0_OR_GREATER
        /// <summary>
        ///     Appends the interpolated string produced by the specified handler to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="handler">The interpolated string handler to append.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendInterpolated([MustBePinned] in this UnsafeStringBuilder<byte> builder, [InterpolatedStringHandlerArgument("builder")] ref UnsafeStringBuilderUtf8InterpolatedStringHandler handler)
        {
        }

        /// <summary>
        ///     Appends the interpolated string produced by the specified handler to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <param name="handler">The interpolated string handler to append.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendInterpolated([MustBePinned] in this UnsafeStringBuilder<byte> builder, IFormatProvider? provider, [InterpolatedStringHandlerArgument("builder", "provider")] ref UnsafeStringBuilderUtf8InterpolatedStringHandler handler)
        {
        }

        /// <summary>
        ///     Appends the formatted string produced by the specified handler to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="handler">The interpolated string handler to append.</param>
        /// <param name="clear">
        ///     <see langword="true" /> to clear the handler; otherwise, <see langword="false" />.
        /// </param>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the UTF-8 byte count of the formatted string does not exceed <see cref="int.MaxValue" /> and the
        ///     resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the formatted string exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormatted(in this UnsafeStringBuilder<byte> builder, [MustNotSelfAlias] ref DefaultInterpolatedStringHandler handler, bool clear = true)
        {
            ref var builderRef = ref builder.AsRef();

#if NET10_0_OR_GREATER
            builderRef.Append(handler.Text);
            if (clear)
                handler.Clear();
#else
            ReadOnlySpan<char> buffer = clear ? handler.ToStringAndClear() : handler.ToString();
            builderRef.Append(buffer);
#endif
        }

        /// <summary>
        ///     Appends the formatted string produced by the specified handler to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <param name="handler">The interpolated string handler to append.</param>
        /// <param name="clear">
        ///     <see langword="true" /> to clear the handler; otherwise, <see langword="false" />.
        /// </param>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the UTF-8 byte count of the formatted string does not exceed <see cref="int.MaxValue" /> and the
        ///     resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the formatted string exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormatted(in this UnsafeStringBuilder<byte> builder, IFormatProvider? provider, [MustNotSelfAlias] [InterpolatedStringHandlerArgument("provider")] ref DefaultInterpolatedStringHandler handler, bool clear = true)
        {
            ref var builderRef = ref builder.AsRef();

#if NET10_0_OR_GREATER
            builderRef.Append(handler.Text);
            if (clear)
                handler.Clear();
#else
            ReadOnlySpan<char> buffer = clear ? handler.ToStringAndClear() : handler.ToString();
            builderRef.Append(buffer);
#endif
        }
#endif

        /// <summary>
        ///     Appends the string representation of <paramref name="obj" /> using the specified format and provider.
        ///     If <paramref name="obj" /> has no value, nothing is appended.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format specifier for the value.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <typeparam name="T">The type of the value to format.</typeparam>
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
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormat<T>(in this UnsafeStringBuilder<byte> builder, T? obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null) where T : struct
        {
            if (!obj.HasValue)
                return;

            builder.AppendFormat(obj.GetValueOrDefault(), format, provider);
        }

        /// <summary>
        ///     Appends the string representation of <paramref name="obj" /> using the specified format and provider.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format specifier for the value.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <typeparam name="T">The type of the value to format.</typeparam>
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
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormat<T>(in this UnsafeStringBuilder<byte> builder, T? obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            int bytesWritten;
            while (!Utf8FormatHelpers.TryFormat(obj, builderRef.Space, out bytesWritten, format, provider))
                builderRef.EnsureCapacity(builderRef.Capacity.WrappingAdd(1));

            builderRef.Advance(bytesWritten);
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="_">The format string, which is ignored by this overload.</param>
        /// <param name="__">The format provider, which is ignored by this overload.</param>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [SkipLocalsInit]
        public static void AppendFormattable(in this UnsafeStringBuilder<byte> builder, bool obj, [MustNotSelfAlias] ReadOnlySpan<char> _ = default, IFormatProvider? __ = null)
        {
            ref var builderRef = ref builder.AsRef();
            Span<char> destination = stackalloc char[8];
            obj.TryFormat(destination, out var charsWritten);
            builderRef.Append(destination.Slice(0, charsWritten));
        }

#if NET8_0_OR_GREATER
        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <typeparam name="T">The type of the value to format.</typeparam>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormattable<T>(in this UnsafeStringBuilder<byte> builder, T obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null) where T : IUtf8SpanFormattable
        {
            ref var builderRef = ref builder.AsRef();
            int bytesWritten;
            while (!obj.TryFormat(builderRef.Space, out bytesWritten, format, provider))
                builderRef.EnsureCapacity(builderRef.Capacity.WrappingAdd(1));

            builderRef.Advance(bytesWritten);
        }
#elif NET6_0_OR_GREATER
        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <typeparam name="T">The type of the value to format.</typeparam>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when UTF-16 span formatting requires more than <see cref="int.MaxValue" /> characters.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the UTF-8 byte count of the formatted value does not exceed <see cref="int.MaxValue" /> and the
        ///     resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the formatted value exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public static void AppendFormattable<T>(in this UnsafeStringBuilder<byte> builder, T obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null) where T : ISpanFormattable
        {
            ref var builderRef = ref builder.AsRef();
            using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
            {
                temp.AppendFormattable(obj, format, provider);
                builderRef.Append(temp.AsReadOnlySpan());
            }
        }
#else
        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the formatted value exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        public static void AppendFormattable(in this UnsafeStringBuilder<byte> builder, decimal obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
            {
                temp.AppendFormattable(obj, format, provider);
                builderRef.Append(temp.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the formatted value exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        public static void AppendFormattable(in this UnsafeStringBuilder<byte> builder, DateTime obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
            {
                temp.AppendFormattable(obj, format, provider);
                builderRef.Append(temp.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the formatted value exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        public static void AppendFormattable(in this UnsafeStringBuilder<byte> builder, byte obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
            {
                temp.AppendFormattable(obj, format, provider);
                builderRef.Append(temp.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the formatted value exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        public static void AppendFormattable(in this UnsafeStringBuilder<byte> builder, DateTimeOffset obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
            {
                temp.AppendFormattable(obj, format, provider);
                builderRef.Append(temp.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the formatted value exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        public static void AppendFormattable(in this UnsafeStringBuilder<byte> builder, double obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
            {
                temp.AppendFormattable(obj, format, provider);
                builderRef.Append(temp.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="_">The format provider, which is ignored by this overload.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        public static void AppendFormattable(in this UnsafeStringBuilder<byte> builder, Guid obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? _ = null)
        {
            ref var builderRef = ref builder.AsRef();
            using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
            {
                temp.AppendFormattable(obj, format, _);
                builderRef.Append(temp.AsReadOnlySpan());
            }
        }

#if NET5_0_OR_GREATER
        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the formatted value exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public static void AppendFormattable(in this UnsafeStringBuilder<byte> builder, Half obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
            {
                temp.AppendFormattable(obj, format, provider);
                builderRef.Append(temp.AsReadOnlySpan());
            }
        }
#endif

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the formatted value exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        public static void AppendFormattable(in this UnsafeStringBuilder<byte> builder, short obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
            {
                temp.AppendFormattable(obj, format, provider);
                builderRef.Append(temp.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the formatted value exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        public static void AppendFormattable(in this UnsafeStringBuilder<byte> builder, int obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
            {
                temp.AppendFormattable(obj, format, provider);
                builderRef.Append(temp.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the formatted value exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        public static void AppendFormattable(in this UnsafeStringBuilder<byte> builder, long obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
            {
                temp.AppendFormattable(obj, format, provider);
                builderRef.Append(temp.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the formatted value exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        public static void AppendFormattable(in this UnsafeStringBuilder<byte> builder, sbyte obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
            {
                temp.AppendFormattable(obj, format, provider);
                builderRef.Append(temp.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the formatted value exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        public static void AppendFormattable(in this UnsafeStringBuilder<byte> builder, float obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
            {
                temp.AppendFormattable(obj, format, provider);
                builderRef.Append(temp.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the formatted value exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        public static void AppendFormattable(in this UnsafeStringBuilder<byte> builder, TimeSpan obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
            {
                temp.AppendFormattable(obj, format, provider);
                builderRef.Append(temp.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the formatted value exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        public static void AppendFormattable(in this UnsafeStringBuilder<byte> builder, ushort obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
            {
                temp.AppendFormattable(obj, format, provider);
                builderRef.Append(temp.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the formatted value exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        public static void AppendFormattable(in this UnsafeStringBuilder<byte> builder, uint obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
            {
                temp.AppendFormattable(obj, format, provider);
                builderRef.Append(temp.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the formatted value exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [SkipLocalsInit]
        public static void AppendFormattable(in this UnsafeStringBuilder<byte> builder, ulong obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            ref var builderRef = ref builder.AsRef();
            using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
            {
                temp.AppendFormattable(obj, format, provider);
                builderRef.Append(temp.AsReadOnlySpan());
            }
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the formatted value exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormattable(in this UnsafeStringBuilder<byte> builder, nint obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            if (Environment.Is64BitProcess)
                builder.AppendFormattable(I64.FromIsizeUnchecked(obj), format, provider);
            else
                builder.AppendFormattable(I32.FromIsizeUnchecked(obj), format, provider);
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="format">The format string.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the formatted value exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AppendFormattable(in this UnsafeStringBuilder<byte> builder, nuint obj, [MustNotSelfAlias] ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
        {
            if (Environment.Is64BitProcess)
                builder.AppendFormattable(U64.FromUsizeUnchecked(obj), format, provider);
            else
                builder.AppendFormattable(U32.FromUsizeUnchecked(obj), format, provider);
        }

        /// <summary>
        ///     Appends the string representation of the specified value to this instance.
        /// </summary>
        /// <param name="builder">The string builder to which to append the formatted value.</param>
        /// <param name="obj">The value to format.</param>
        /// <param name="_">The format string, which is ignored by this overload.</param>
        /// <param name="__">The format provider, which is ignored by this overload.</param>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="NullReferenceException">Thrown if <paramref name="obj" /> is null.</exception>
        [SkipLocalsInit]
        public static void AppendFormattable(in this UnsafeStringBuilder<byte> builder, Version obj, [MustNotSelfAlias] ReadOnlySpan<char> _ = default, IFormatProvider? __ = null)
        {
            ref var builderRef = ref builder.AsRef();
            using (var temp = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
            {
                temp.AppendFormattable(obj, _, __);
                builderRef.Append(temp.AsReadOnlySpan());
            }
        }
#endif
    }
}