using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

#pragma warning disable CS0809 // Obsolete member overrides non-obsolete member.

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Provides a handler used by the language compiler to append interpolated
    ///     strings into <see cref="UnsafeStringBuilder{T}" /> instances.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
#if NET6_0_OR_GREATER
    [InterpolatedStringHandler]
#endif
    [IsReferenceOrContainsReferences]
    [IsAssignableTo(typeof(IIsCreated))]
    public readonly unsafe ref struct UnsafeStringBuilderUtf8InterpolatedStringHandler
#if NET9_0_OR_GREATER
        : IIsCreated
#endif
    {
        /// <summary>
        ///     Wraps a pointer to the string builder that the enclosing handler appends to.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private readonly struct StringBuilderHandle : IIsCreated
        {
            /// <summary>
            ///     Gets the handle to the underlying object.
            /// </summary>
            private readonly UnsafeStringBuilder<byte>* _handle;

            /// <summary>
            ///     Initializes a new instance of this class.
            /// </summary>
            /// <param name="builder">The string builder to wrap.</param>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private StringBuilderHandle(UnsafeStringBuilder<byte>* builder) => _handle = builder;

            /// <summary>
            ///     Creates a new instance of this class that wraps the specified string builder.
            /// </summary>
            /// <param name="builder">The string builder to wrap.</param>
            /// <returns>A new instance of this class.</returns>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static StringBuilderHandle From([MustBePinned] in UnsafeStringBuilder<byte> builder) => new(UnsafeHelpers.AsPointer(ref builder.AsRef()));

            /// <summary>
            ///     Gets a value that indicates whether this has been allocated or initialized.
            /// </summary>
            public bool IsCreated => _handle != null;

            /// <summary>
            ///     Returns a reference to the string builder this wraps.
            /// </summary>
            /// <returns>A reference to the string builder this wraps.</returns>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public ref UnsafeStringBuilder<byte> AsRef() => ref Unsafe.AsRef<UnsafeStringBuilder<byte>>(_handle);
        }

        /// <summary>
        ///     The associated <see cref="UnsafeStringBuilder{T}" /> to which to append.
        /// </summary>
        private readonly StringBuilderHandle _stringBuilder;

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
        ///     Creates a handler used to append an interpolated string into an <see cref="UnsafeStringBuilder{T}" />.
        /// </summary>
        /// <param name="literalLength">
        ///     The number of constant characters outside of interpolation expressions in the interpolated string.
        /// </param>
        /// <param name="formattedCount">The number of interpolation expressions in the interpolated string.</param>
        /// <param name="stringBuilder">The associated <see cref="UnsafeStringBuilder{T}" /> to which to append.</param>
        /// <remarks>
        ///     This is intended to be called only by compiler-generated code. Arguments are
        ///     not validated as they'd otherwise be for members intended to be used directly.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public UnsafeStringBuilderUtf8InterpolatedStringHandler(int literalLength, int formattedCount, [MustBePinned] in UnsafeStringBuilder<byte> stringBuilder)
        {
            _stringBuilder = StringBuilderHandle.From(stringBuilder);
            _provider = null;
            _hasCustomFormatter = false;
        }

        /// <summary>
        ///     Creates a handler used to append an interpolated string into an <see cref="UnsafeStringBuilder{T}" />.
        /// </summary>
        /// <param name="literalLength">
        ///     The number of constant characters outside of interpolation expressions in the interpolated string.
        /// </param>
        /// <param name="formattedCount">The number of interpolation expressions in the interpolated string.</param>
        /// <param name="stringBuilder">The associated <see cref="UnsafeStringBuilder{T}" /> to which to append.</param>
        /// <param name="provider">An object that supplies culture-specific formatting information.</param>
        /// <remarks>
        ///     This is intended to be called only by compiler-generated code. Arguments are
        ///     not validated as they'd otherwise be for members intended to be used directly.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public UnsafeStringBuilderUtf8InterpolatedStringHandler(int literalLength, int formattedCount, [MustBePinned] in UnsafeStringBuilder<byte> stringBuilder, IFormatProvider? provider)
        {
            _stringBuilder = StringBuilderHandle.From(stringBuilder);
            _provider = provider;
            _hasCustomFormatter = provider != null && FormatHelpers.HasCustomFormatter(provider);
        }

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
        public override bool Equals(object? obj)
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
        public override int GetHashCode()
        {
            ThrowHelpers.ThrowCannotCallGetHashCodeException();
            return default;
        }

        /// <summary>
        ///     Returns the string representation of this instance.
        /// </summary>
        /// <returns>The string representation of this instance.</returns>
        public override string ToString() => "UnsafeStringBuilderUtf8InterpolatedStringHandler";

        /// <summary>
        ///     Gets a value that indicates whether this has been allocated or initialized.
        /// </summary>
        public bool IsCreated => _stringBuilder.IsCreated;

        /// <summary>
        ///     Writes the specified string to the handler.
        /// </summary>
        /// <param name="value">The string to write.</param>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of <paramref name="value" /> exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void AppendLiteral(string value)
        {
            ref var sbRef = ref _stringBuilder.AsRef();
            sbRef.Append(value);
        }

        /// <summary>
        ///     Writes the specified value to the handler.
        /// </summary>
        /// <param name="value">The value to write.</param>
        /// <typeparam name="T">The type of the value to write.</typeparam>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of the formatted value exceeds
        ///     <see cref="int.MaxValue" /> in builds targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and the UTF-8 byte count of the fallback-formatted value exceeds <see cref="int.MaxValue" /> in builds
        ///     targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the string returned by the custom formatter exceeds <see cref="int.MaxValue" />
        ///     .
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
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
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of the formatted value exceeds
        ///     <see cref="int.MaxValue" /> in builds targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and the UTF-8 byte count of the fallback-formatted value exceeds <see cref="int.MaxValue" /> in builds
        ///     targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the string returned by the custom formatter exceeds <see cref="int.MaxValue" />
        ///     .
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public void AppendFormatted<T>(T value)
        {
            ref var sbRef = ref _stringBuilder.AsRef();
            if (_hasCustomFormatter)
            {
                var formatter = (ICustomFormatter?)_provider!.GetFormat(typeof(ICustomFormatter));
                if (formatter?.Format(null, value, _provider) is string formatted)
                {
                    sbRef.Append(formatted);
                    return;
                }
            }

            sbRef.AppendFormat(value, default, _provider);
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
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of the formatted value exceeds
        ///     <see cref="int.MaxValue" /> in builds targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and the UTF-8 byte count of the fallback-formatted value exceeds <see cref="int.MaxValue" /> in builds
        ///     targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the string returned by the custom formatter exceeds <see cref="int.MaxValue" />
        ///     .
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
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
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of the formatted value exceeds
        ///     <see cref="int.MaxValue" /> in builds targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and the UTF-8 byte count of the fallback-formatted value exceeds <see cref="int.MaxValue" /> in builds
        ///     targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the string returned by the custom formatter exceeds <see cref="int.MaxValue" />
        ///     .
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public void AppendFormatted<T>(T value, string? format)
        {
            ref var sbRef = ref _stringBuilder.AsRef();
            if (_hasCustomFormatter)
            {
                var formatter = (ICustomFormatter?)_provider!.GetFormat(typeof(ICustomFormatter));
                if (formatter?.Format(format, value, _provider) is string formatted)
                {
                    sbRef.Append(formatted);
                    return;
                }
            }

            sbRef.AppendFormat(value, format, _provider);
        }

        /// <summary>
        ///     Writes the specified value to the handler.
        /// </summary>
        /// <param name="value">The value to write.</param>
        /// <param name="alignment">
        ///     Minimum number of characters that should be written for this value. If the value is
        ///     negative, it indicates left-aligned and the required minimum is the absolute value.
        /// </param>
        /// <typeparam name="T">The type of the value to write.</typeparam>
        /// <exception cref="OverflowException">
        ///     Thrown when <paramref name="alignment" /> is <see cref="int.MinValue" /> and the formatted value contains no
        ///     characters.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of the non-positively aligned
        ///     formatted value exceeds <see cref="int.MaxValue" /> in builds targeting .NET Standard 2.1
        ///     or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and the UTF-8 byte count of the non-positively aligned fallback-formatted value exceeds
        ///     <see cref="int.MaxValue" /> in builds targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the string returned by the custom formatter exceeds <see cref="int.MaxValue" />
        ///     .
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of a positively aligned formatted
        ///     value exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and the UTF-8 byte count of a positively aligned fallback-formatted value exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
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
        ///     Minimum number of characters that should be written for this value. If the value is
        ///     negative, it indicates left-aligned and the required minimum is the absolute value.
        /// </param>
        /// <typeparam name="T">The type of the value to write.</typeparam>
        /// <exception cref="OverflowException">
        ///     Thrown when <paramref name="alignment" /> is <see cref="int.MinValue" /> and the formatted value contains no
        ///     characters.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of the non-positively aligned
        ///     formatted value exceeds <see cref="int.MaxValue" /> in builds targeting .NET Standard 2.1
        ///     or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and the UTF-8 byte count of the non-positively aligned fallback-formatted value exceeds
        ///     <see cref="int.MaxValue" /> in builds targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the string returned by the custom formatter exceeds <see cref="int.MaxValue" />
        ///     .
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of a positively aligned formatted
        ///     value exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and the UTF-8 byte count of a positively aligned fallback-formatted value exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public void AppendFormatted<T>(T value, int alignment) => AppendFormatted(value, alignment, null);

        /// <summary>
        ///     Writes the specified value to the handler.
        /// </summary>
        /// <param name="value">The value to write.</param>
        /// <param name="alignment">
        ///     Minimum number of characters that should be written for this value. If the value is
        ///     negative, it indicates left-aligned and the required minimum is the absolute value.
        /// </param>
        /// <param name="format">The format string.</param>
        /// <typeparam name="T">The type of the value to write.</typeparam>
        /// <exception cref="OverflowException">
        ///     Thrown when <paramref name="alignment" /> is <see cref="int.MinValue" /> and the formatted value contains no
        ///     characters.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="value" /> has a value, no custom formatter is obtained and
        ///     <paramref name="format" /> is invalid for the value being formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when <paramref name="value" /> has a value, the custom formatter returns <see langword="null" />
        ///     and <paramref name="format" /> is invalid for the value being formatted during fallback formatting.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of the non-positively aligned
        ///     formatted value exceeds <see cref="int.MaxValue" /> in builds targeting .NET Standard 2.1
        ///     or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and the UTF-8 byte count of the non-positively aligned fallback-formatted value exceeds
        ///     <see cref="int.MaxValue" /> in builds targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the string returned by the custom formatter exceeds <see cref="int.MaxValue" />
        ///     .
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of a positively aligned formatted
        ///     value exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and the UTF-8 byte count of a positively aligned fallback-formatted value exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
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
        ///     Minimum number of characters that should be written for this value. If the value is
        ///     negative, it indicates left-aligned and the required minimum is the absolute value.
        /// </param>
        /// <param name="format">The format string.</param>
        /// <typeparam name="T">The type of the value to write.</typeparam>
        /// <exception cref="OverflowException">
        ///     Thrown when <paramref name="alignment" /> is <see cref="int.MinValue" /> and the formatted value contains no
        ///     characters.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when no custom formatter is obtained and <paramref name="format" /> is invalid for the value being
        ///     formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and <paramref name="format" /> is invalid for the value being formatted during fallback formatting.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of the non-positively aligned
        ///     formatted value exceeds <see cref="int.MaxValue" /> in builds targeting .NET Standard 2.1
        ///     or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and the UTF-8 byte count of the non-positively aligned fallback-formatted value exceeds
        ///     <see cref="int.MaxValue" /> in builds targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the string returned by the custom formatter exceeds <see cref="int.MaxValue" />
        ///     .
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of a positively aligned formatted
        ///     value exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and the UTF-8 byte count of a positively aligned fallback-formatted value exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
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
                var bytesWritten = sbRef.Length.WrappingSub(start);
                var charsWritten = Encoding.UTF8.GetCharCount(sbRef.Text.Slice(sbRef.Text.Length.WrappingSub(bytesWritten), bytesWritten));
                var paddingRequired = charsWritten.WrappingNeg() - alignment;
                if (paddingRequired > 0)
                    sbRef.Append(' ', paddingRequired);
            }
            else
            {
                AppendFormattedWithTempSpace(value, alignment, format);
            }
        }

        /// <summary>
        ///     Formats into temporary space and then appends the result into the <see cref="UnsafeStringBuilder{T}" />.
        /// </summary>
        /// <param name="value">The value to format.</param>
        /// <param name="alignment">
        ///     Minimum number of characters that should be written for this value. If the value is
        ///     negative, it indicates left-aligned and the required minimum is the absolute value.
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
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns non-null text, and the UTF-8 byte count
        ///     of that text exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of the formatted value exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and the UTF-8 byte count of the fallback-formatted value exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed integer when using the built-in native allocator in the .NET Standard
        ///     2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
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
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of <paramref name="value" /> exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public void AppendFormatted([MustNotSelfAlias] ReadOnlySpan<char> value)
        {
            ref var sbRef = ref _stringBuilder.AsRef();
            sbRef.Append(value);
        }

        /// <summary>
        ///     Writes the specified string of chars to the handler.
        /// </summary>
        /// <param name="value">The span to write.</param>
        /// <param name="alignment">
        ///     Minimum number of characters that should be written for this value. If the value is
        ///     negative, it indicates left-aligned and the required minimum is the absolute value.
        /// </param>
        /// <param name="format">The format string.</param>
        /// <exception cref="OverflowException">
        ///     Thrown when <paramref name="alignment" /> is <see cref="int.MinValue" /> and the formatted value contains no
        ///     characters.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of <paramref name="value" /> exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public void AppendFormatted([MustNotSelfAlias] ReadOnlySpan<char> value, int alignment, string? format = null)
        {
            ref var sbRef = ref _stringBuilder.AsRef();
            if (alignment == 0)
            {
                sbRef.Append(value);
            }
            else
            {
                var leftAlign = alignment < 0;
                var paddingRequired = leftAlign ? -value.Length - alignment : alignment - value.Length;
                if (paddingRequired <= 0)
                {
                    sbRef.Append(value);
                }
                else if (leftAlign)
                {
                    sbRef.Append(value);
                    sbRef.Append(' ', paddingRequired);
                }
                else
                {
                    sbRef.Append(' ', paddingRequired);
                    sbRef.Append(value);
                }
            }
        }

        /// <summary>
        ///     Writes the specified value to the handler.
        /// </summary>
        /// <param name="value">The value to write.</param>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the handler was initialized without a custom formatter and the UTF-8 byte count of
        ///     <paramref name="value" /> exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the handler was initialized with a custom formatter but none is obtained during formatting,
        ///     and the UTF-8 byte count of <paramref name="value" /> exceeds <see cref="int.MaxValue" /> in builds
        ///     targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and the UTF-8 byte count of <paramref name="value" /> exceeds <see cref="int.MaxValue" /> in builds
        ///     targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the string returned by the custom formatter exceeds <see cref="int.MaxValue" />
        ///     .
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public void AppendFormatted(string? value)
        {
            if (!_hasCustomFormatter)
            {
                ref var sbRef = ref _stringBuilder.AsRef();
                sbRef.Append(value);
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
        ///     Minimum number of characters that should be written for this value. If the value is
        ///     negative, it indicates left-aligned and the required minimum is the absolute value.
        /// </param>
        /// <param name="format">The format string.</param>
        /// <exception cref="OverflowException">
        ///     Thrown when <paramref name="alignment" /> is <see cref="int.MinValue" /> and the formatted value contains no
        ///     characters.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of the non-positively aligned
        ///     formatted value exceeds <see cref="int.MaxValue" /> in builds targeting .NET Standard 2.1
        ///     or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and the UTF-8 byte count of the non-positively aligned fallback-formatted value exceeds
        ///     <see cref="int.MaxValue" /> in builds targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the string returned by the custom formatter exceeds <see cref="int.MaxValue" />
        ///     .
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of a positively aligned formatted
        ///     value exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and the UTF-8 byte count of a positively aligned fallback-formatted value exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public void AppendFormatted(string? value, int alignment, string? format = null) => AppendFormatted<string?>(value, alignment, format);

        /// <summary>
        ///     Writes the specified value to the handler.
        /// </summary>
        /// <param name="value">The value to write.</param>
        /// <param name="alignment">
        ///     Minimum number of characters that should be written for this value. If the value is
        ///     negative, it indicates left-aligned and the required minimum is the absolute value.
        /// </param>
        /// <param name="format">The format string.</param>
        /// <exception cref="OverflowException">
        ///     Thrown when <paramref name="alignment" /> is <see cref="int.MinValue" /> and the formatted value contains no
        ///     characters.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when no custom formatter is obtained and <paramref name="format" /> is invalid for the value being
        ///     formatted.
        /// </exception>
        /// <exception cref="FormatException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and <paramref name="format" /> is invalid for the value being formatted during fallback formatting.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of the non-positively aligned
        ///     formatted value exceeds <see cref="int.MaxValue" /> in builds targeting .NET Standard 2.1
        ///     or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and the UTF-8 byte count of the non-positively aligned fallback-formatted value exceeds
        ///     <see cref="int.MaxValue" /> in builds targeting .NET Standard 2.1 or .NET 5 through .NET 7.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when the UTF-8 byte count of the string returned by the custom formatter exceeds <see cref="int.MaxValue" />
        ///     .
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when no custom formatter is obtained and the UTF-8 byte count of a positively aligned formatted
        ///     value exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentException">
        ///     Thrown when a custom formatter is obtained, the custom formatter returns <see langword="null" />
        ///     and the UTF-8 byte count of a positively aligned fallback-formatted value exceeds
        ///     <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when the resulting length exceeds <see cref="int.MaxValue" />.
        /// </exception>
        public void AppendFormatted(object? value, int alignment = 0, string? format = null) => AppendFormatted<object?>(value, alignment, format);
    }
}