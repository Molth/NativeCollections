using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

#pragma warning disable CS0809 // Obsolete member overrides non-obsolete member.

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Provides a handler used by the language compiler to append
    ///     interpolated strings into <see cref="UnsafeString" /> instances.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
#if NET6_0_OR_GREATER
    [InterpolatedStringHandler]
#endif
    [IsReferenceOrContainsReferences]
    [IsAssignableTo(typeof(IIsCreated))]
    public unsafe ref struct UnsafeStringInterpolatedStringHandler
#if NET9_0_OR_GREATER
        : IIsCreated
#endif
    {
        /// <summary>
        ///     Gets the handle to the underlying object.
        /// </summary>
        private readonly UnsafeString* _handle;

        /// <summary>
        ///     The associated <see cref="UnsafeString" /> to which the resulting text is copied.
        /// </summary>
        private readonly UnsafeString _stringBuilder;

        /// <summary>
        ///     Optional provider to pass to IFormattable.ToString or ISpanFormattable.TryFormat calls.
        /// </summary>
        private readonly IFormatProvider? _provider;

        /// <summary>
        ///     Whether <see cref="_provider" /> provides an ICustomFormatter.
        /// </summary>
        /// <remarks>
        ///     Custom formatters are very rare. We want to support them, but it's ok if we make them more expensive
        ///     in order to make them as pay-for-play as possible. So, we avoid adding another reference type field
        ///     to reduce the size of the handler and to reduce required zero'ing, by only storing whether the
        ///     provider provides a formatter, rather than actually storing the formatter. This in turn means, if
        ///     there is a formatter, we pay for the extra interface call on each AppendFormatted that needs it.
        /// </remarks>
        private readonly bool _hasCustomFormatter;

        /// <summary>
        ///     Tracks the cumulative success state of all append operations.
        /// </summary>
        private bool _result;

        /// <summary>
        ///     Creates a handler used to append an interpolated string into an <see cref="UnsafeString" />.
        /// </summary>
        /// <param name="literalLength">
        ///     The number of constant characters outside of interpolation expressions in the interpolated string.
        /// </param>
        /// <param name="formattedCount">The number of interpolation expressions in the interpolated string.</param>
        /// <param name="stringBuilder">The associated <see cref="UnsafeString" /> to which the resulting text is copied.</param>
        /// <remarks>
        ///     This is intended to be called only by compiler-generated code. Arguments are
        ///     not validated as they'd otherwise be for members intended to be used directly.
        /// </remarks>
        public UnsafeStringInterpolatedStringHandler(int literalLength, int formattedCount, [MustBePinned] in UnsafeString stringBuilder)
        {
            _handle = UnsafeHelpers.AsPointer(ref stringBuilder.AsRef());
            _stringBuilder = stringBuilder;
            _provider = null;
            _hasCustomFormatter = false;
            _result = true;
        }

        /// <summary>
        ///     Creates a handler used to append an interpolated string into an <see cref="UnsafeString" />.
        /// </summary>
        /// <param name="literalLength">
        ///     The number of constant characters outside of interpolation expressions in the interpolated string.
        /// </param>
        /// <param name="formattedCount">The number of interpolation expressions in the interpolated string.</param>
        /// <param name="stringBuilder">The associated <see cref="UnsafeString" /> to which the resulting text is copied.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <remarks>
        ///     This is intended to be called only by compiler-generated code. Arguments are
        ///     not validated as they'd otherwise be for members intended to be used directly.
        /// </remarks>
        public UnsafeStringInterpolatedStringHandler(int literalLength, int formattedCount, [MustBePinned] in UnsafeString stringBuilder, IFormatProvider? provider)
        {
            _handle = UnsafeHelpers.AsPointer(ref stringBuilder.AsRef());
            _stringBuilder = stringBuilder;
            _provider = provider;
            _hasCustomFormatter = provider != null && FormatHelpers.HasCustomFormatter(provider);
            _result = true;
        }

#if NET6_0_OR_GREATER
        /// <summary>
        ///     Creates a handler used to append an interpolated string into an <see cref="UnsafeString" />.
        /// </summary>
        /// <param name="literalLength">
        ///     The number of constant characters outside of interpolation expressions in the interpolated string.
        /// </param>
        /// <param name="formattedCount">The number of interpolation expressions in the interpolated string.</param>
        /// <param name="stringBuilder">The associated <see cref="UnsafeString" /> to which the resulting text is copied.</param>
        /// <param name="shouldAppend">Always <see langword="true" /> to evaluate all interpolation expressions.</param>
        /// <remarks>
        ///     This is intended to be called only by compiler-generated code. Arguments are
        ///     not validated as they'd otherwise be for members intended to be used directly.
        /// </remarks>
        public UnsafeStringInterpolatedStringHandler(int literalLength, int formattedCount, [MustBePinned] ref UnsafeString stringBuilder, out bool shouldAppend) : this(literalLength, formattedCount, in stringBuilder) => shouldAppend = true;

        /// <summary>
        ///     Creates a handler used to append an interpolated string into an <see cref="UnsafeString" />.
        /// </summary>
        /// <param name="literalLength">
        ///     The number of constant characters outside of interpolation expressions in the interpolated string.
        /// </param>
        /// <param name="formattedCount">The number of interpolation expressions in the interpolated string.</param>
        /// <param name="stringBuilder">The associated <see cref="UnsafeString" /> to which the resulting text is copied.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <param name="shouldAppend">Always <see langword="true" /> to evaluate all interpolation expressions.</param>
        /// <remarks>
        ///     This is intended to be called only by compiler-generated code. Arguments are
        ///     not validated as they'd otherwise be for members intended to be used directly.
        /// </remarks>
        public UnsafeStringInterpolatedStringHandler(int literalLength, int formattedCount, [MustBePinned] ref UnsafeString stringBuilder, IFormatProvider? provider, out bool shouldAppend) : this(literalLength, formattedCount, in stringBuilder, provider) => shouldAppend = true;
#endif

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        /// <exception cref="NotSupportedException">Always thrown by this method.</exception>
        [Obsolete(SR.parameter_obsolete)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public readonly override bool Equals(object? obj)
        {
            ThrowHelpers.ThrowCannotCallEqualsException();
            return default;
        }

        /// <summary>
        ///     Returns the hash code for this instance.
        /// </summary>
        /// <returns>The hash code for this instance.</returns>
        /// <exception cref="NotSupportedException">Always thrown by this method.</exception>
        [Obsolete(SR.parameter_obsolete)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public readonly override int GetHashCode()
        {
            ThrowHelpers.ThrowCannotCallGetHashCodeException();
            return default;
        }

        /// <summary>
        ///     Returns the string representation of this instance.
        /// </summary>
        /// <returns>The string representation of this instance.</returns>
        public readonly override string ToString() => "UnsafeStringInterpolatedStringHandler";

        /// <summary>
        ///     Gets a value that indicates whether this has been allocated or initialized.
        /// </summary>
        public readonly bool IsCreated => _handle != null;

        /// <summary>
        ///     Copies the formatted result into the specified string builder. If this handler did not produce
        ///     a result successfully, the builder is left unchanged and <see langword="false" /> is returned.
        /// </summary>
        /// <param name="builder">The builder that receives the formatted result.</param>
        /// <returns>
        ///     <see langword="true" /> if this handler produced a result and it was
        ///     copied to <paramref name="builder" />; otherwise, <see langword="false" />.
        /// </returns>
        /// <exception cref="NotSupportedException">
        ///     Thrown when <paramref name="builder" /> is not the string builder this handler was created for.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal readonly bool TryCopyTo([MustBePinned] ref UnsafeString builder)
        {
            if (UnsafeHelpers.AsPointer(ref builder) != _handle)
                ThrowHelpers.ThrowNotSupportedException();

            var result = _result;
            if (result)
                builder = _stringBuilder;

            return result;
        }

        /// <summary>
        ///     Writes the specified string to the handler.
        /// </summary>
        /// <param name="value">The string to write.</param>
        public void AppendLiteral(string value)
        {
            ref var sbRef = ref _stringBuilder.AsRef();
            _result &= sbRef.Append(value);
        }

        /// <summary>
        ///     Writes the specified value to the handler.
        /// </summary>
        /// <param name="value">The value to write.</param>
        /// <typeparam name="T">The type of the value to write.</typeparam>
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
        public void AppendFormatted<T>(T? value) where T : struct
        {
            if (!value.HasValue)
            {
                if (_hasCustomFormatter)
                    AppendFormatted<T?>(value);

                return;
            }

            AppendFormatted(value.GetValueOrDefault());
        }

        /// <summary>
        ///     Writes the specified value to the handler.
        /// </summary>
        /// <param name="value">The value to write.</param>
        /// <typeparam name="T">The type of the value to write.</typeparam>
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
        public void AppendFormatted<T>(T value)
        {
            ref var sbRef = ref _stringBuilder.AsRef();
            if (_hasCustomFormatter)
            {
                var formatter = (ICustomFormatter?)_provider!.GetFormat(typeof(ICustomFormatter));
                if (formatter?.Format(null, value, _provider) is string formatted)
                {
                    _result &= sbRef.Append(formatted);
                    return;
                }
            }

            _result &= sbRef.AppendFormat(value, default, _provider);
        }

        /// <summary>
        ///     Writes the specified value to the handler.
        /// </summary>
        /// <param name="value">The value to write.</param>
        /// <param name="format">The format string.</param>
        /// <typeparam name="T">The type of the value to write.</typeparam>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="value" /> has a value, no custom formatter is obtained and
        ///     <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="value" /> has a value, the custom formatter returns <see langword="null" />
        ///     and <paramref name="format" /> is invalid for the value being formatted during fallback formatting.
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
        public void AppendFormatted<T>(T? value, string? format) where T : struct
        {
            if (!value.HasValue)
            {
                if (_hasCustomFormatter)
                    AppendFormatted<T?>(value, format);

                return;
            }

            AppendFormatted(value.GetValueOrDefault(), format);
        }

        /// <summary>
        ///     Writes the specified value to the handler.
        /// </summary>
        /// <param name="value">The value to write.</param>
        /// <param name="format">The format string.</param>
        /// <typeparam name="T">The type of the value to write.</typeparam>
        /// <exception cref="FormatException">
        ///     Thrown when no custom formatter is obtained and <paramref name="format" /> is invalid for the value being
        ///     formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and <paramref name="format" /> is invalid for the value being formatted during fallback formatting.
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
        public void AppendFormatted<T>(T value, string? format)
        {
            ref var sbRef = ref _stringBuilder.AsRef();
            if (_hasCustomFormatter)
            {
                var formatter = (ICustomFormatter?)_provider!.GetFormat(typeof(ICustomFormatter));
                if (formatter?.Format(format, value, _provider) is string formatted)
                {
                    _result &= sbRef.Append(formatted);
                    return;
                }
            }

            _result &= sbRef.AppendFormat(value, format, _provider);
        }

        /// <summary>
        ///     Writes the specified value to the handler.
        /// </summary>
        /// <param name="value">The value to write.</param>
        /// <param name="alignment">
        ///     The minimum width in UTF-16 code units, given by the absolute alignment value.
        ///     A negative alignment left-aligns the formatted value; a positive alignment right-aligns it.
        /// </param>
        /// <typeparam name="T">The type of the value to write.</typeparam>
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
        public void AppendFormatted<T>(T? value, int alignment) where T : struct
        {
            if (!value.HasValue)
            {
                if (_hasCustomFormatter)
                    AppendFormatted<T?>(value, alignment);
                else
                    AppendFormatted(ReadOnlySpan<char>.Empty, alignment);

                return;
            }

            AppendFormatted(value.GetValueOrDefault(), alignment);
        }

        /// <summary>
        ///     Writes the specified value to the handler.
        /// </summary>
        /// <param name="value">The value to write.</param>
        /// <param name="alignment">
        ///     The minimum width in UTF-16 code units, given by the absolute alignment value.
        ///     A negative alignment left-aligns the formatted value; a positive alignment right-aligns it.
        /// </param>
        /// <typeparam name="T">The type of the value to write.</typeparam>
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
        public void AppendFormatted<T>(T value, int alignment) => AppendFormatted(value, alignment, null);

        /// <summary>
        ///     Writes the specified value to the handler.
        /// </summary>
        /// <param name="value">The value to write.</param>
        /// <param name="alignment">
        ///     The minimum width in UTF-16 code units, given by the absolute alignment value.
        ///     A negative alignment left-aligns the formatted value; a positive alignment right-aligns it.
        /// </param>
        /// <param name="format">The format string.</param>
        /// <typeparam name="T">The type of the value to write.</typeparam>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="value" /> has a value, no custom formatter is obtained and
        ///     <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="value" /> has a value, the custom formatter returns <see langword="null" />
        ///     and <paramref name="format" /> is invalid for the value being formatted during fallback formatting.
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
        public void AppendFormatted<T>(T? value, int alignment, string? format) where T : struct
        {
            if (!value.HasValue)
            {
                if (_hasCustomFormatter)
                    AppendFormatted<T?>(value, alignment, format);
                else
                    AppendFormatted(ReadOnlySpan<char>.Empty, alignment);

                return;
            }

            AppendFormatted(value.GetValueOrDefault(), alignment, format);
        }

        /// <summary>
        ///     Writes the specified value to the handler.
        /// </summary>
        /// <param name="value">The value to write.</param>
        /// <param name="alignment">
        ///     The minimum width in UTF-16 code units, given by the absolute alignment value.
        ///     A negative alignment left-aligns the formatted value; a positive alignment right-aligns it.
        /// </param>
        /// <param name="format">The format string.</param>
        /// <typeparam name="T">The type of the value to write.</typeparam>
        /// <exception cref="FormatException">
        ///     Thrown when no custom formatter is obtained and <paramref name="format" /> is invalid for the value being
        ///     formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and <paramref name="format" /> is invalid for the value being formatted during fallback formatting.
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
        public void AppendFormatted<T>(T value, int alignment, string? format)
        {
            if (alignment == 0)
            {
                AppendFormatted(value, format);
            }
            else if (alignment < 0)
            {
                ref var sbRef = ref _stringBuilder.AsRef();
                var start = sbRef.Length;
                AppendFormatted(value, format);
                var paddingRequired = alignment.WrappingNeg().WrappingSub(sbRef.Length.WrappingSub(start));
                if (paddingRequired == int.MinValue)
                    _result = false;
                else if (paddingRequired > 0)
                    _result &= sbRef.Append(' ', paddingRequired);
            }
            else
            {
                AppendFormattedWithTempSpace(value, alignment, format);
            }
        }

        /// <summary>
        ///     Formats into temporary space and then appends the result into the <see cref="UnsafeString" />.
        /// </summary>
        /// <param name="value">The value to format.</param>
        /// <param name="alignment">
        ///     The minimum width in UTF-16 code units, given by the absolute alignment value.
        ///     A negative alignment left-aligns the formatted value; a positive alignment right-aligns it.
        /// </param>
        /// <param name="format">The format string.</param>
        /// <typeparam name="T">The type of the value to format.</typeparam>
        /// <exception cref="FormatException">
        ///     Thrown when no custom formatter is obtained and <paramref name="format" /> is invalid for the value being
        ///     formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and <paramref name="format" /> is invalid for the value being formatted during fallback formatting.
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
        [SkipLocalsInit]
        private void AppendFormattedWithTempSpace<T>(T value, int alignment, string? format)
        {
            if (_hasCustomFormatter)
            {
                var formatter = (ICustomFormatter?)_provider!.GetFormat(typeof(ICustomFormatter));
                if (formatter?.Format(format, value, _provider) is string formatted)
                {
                    AppendFormatted(formatted.AsSpan(), alignment);
                    return;
                }
            }

            using (var handler = UnsafeStringBuilder<char>.From(stackalloc char[512], 0))
            {
                handler.AppendFormat(value, format, _provider);
                var buffer = handler.Text;
                AppendFormatted(MemoryMarshal.CreateReadOnlySpan(ref MemoryMarshal.GetReference(buffer), buffer.Length), alignment);
            }
        }

        /// <summary>
        ///     Writes the specified character span to the handler.
        /// </summary>
        /// <param name="value">The span to write.</param>
        public void AppendFormatted([MustNotSelfAlias] ReadOnlySpan<char> value)
        {
            ref var sbRef = ref _stringBuilder.AsRef();
            _result &= sbRef.Append(value);
        }

        /// <summary>
        ///     Writes the specified string of chars to the handler.
        /// </summary>
        /// <param name="value">The span to write.</param>
        /// <param name="alignment">
        ///     The minimum width in UTF-16 code units, given by the absolute alignment value.
        ///     A negative alignment left-aligns the formatted value; a positive alignment right-aligns it.
        /// </param>
        /// <param name="format">The format string.</param>
        public void AppendFormatted([MustNotSelfAlias] ReadOnlySpan<char> value, int alignment, string? format = null)
        {
            ref var sbRef = ref _stringBuilder.AsRef();
            if (alignment == 0)
            {
                _result &= sbRef.Append(value);
            }
            else
            {
                var leftAlign = false;
                if (alignment < 0)
                {
                    leftAlign = true;
                    alignment = alignment.WrappingNeg();
                }

                var paddingRequired = alignment.WrappingSub(value.Length);
                if (paddingRequired == int.MinValue)
                {
                    _result = false;
                }
                else if (paddingRequired <= 0)
                {
                    _result &= sbRef.Append(value);
                }
                else if (leftAlign)
                {
                    _result &= sbRef.Append(value);
                    _result &= sbRef.Append(' ', paddingRequired);
                }
                else
                {
                    _result &= sbRef.Append(' ', paddingRequired);
                    _result &= sbRef.Append(value);
                }
            }
        }

        /// <summary>
        ///     Writes the specified value to the handler.
        /// </summary>
        /// <param name="value">The value to write.</param>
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
        public void AppendFormatted(string? value)
        {
            if (!_hasCustomFormatter)
            {
                ref var sbRef = ref _stringBuilder.AsRef();
                _result &= sbRef.Append(value);
            }
            else
            {
                AppendFormatted<string?>(value);
            }
        }

        /// <summary>
        ///     Writes the specified value to the handler.
        /// </summary>
        /// <param name="value">The value to write.</param>
        /// <param name="alignment">
        ///     The minimum width in UTF-16 code units, given by the absolute alignment value.
        ///     A negative alignment left-aligns the formatted value; a positive alignment right-aligns it.
        /// </param>
        /// <param name="format">The format string.</param>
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
        public void AppendFormatted(string? value, int alignment, string? format = null) => AppendFormatted<string?>(value, alignment, format);

        /// <summary>
        ///     Writes the specified value to the handler.
        /// </summary>
        /// <param name="value">The value to write.</param>
        /// <param name="alignment">
        ///     The minimum width in UTF-16 code units, given by the absolute alignment value.
        ///     A negative alignment left-aligns the formatted value; a positive alignment right-aligns it.
        /// </param>
        /// <param name="format">The format string.</param>
        /// <exception cref="FormatException">
        ///     Thrown when no custom formatter is obtained and <paramref name="format" /> is invalid for the value being
        ///     formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and <paramref name="format" /> is invalid for the value being formatted during fallback formatting.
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
        public void AppendFormatted(object? value, int alignment = 0, string? format = null) => AppendFormatted<object?>(value, alignment, format);
    }
}