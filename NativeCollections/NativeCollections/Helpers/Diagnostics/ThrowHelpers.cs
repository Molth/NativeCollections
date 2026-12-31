using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Runtime.CompilerServices;

#if NET7_0_OR_GREATER
using System.Numerics;
#endif

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Provides helper methods for validating arguments and throwing standard exceptions with consistent messaging.
    /// </summary>
    internal static unsafe class ThrowHelpers
    {
        /// <summary>
        ///     Throws an <see cref="ArgumentOutOfRangeException" /> if <paramref name="value" /> is negative.
        /// </summary>
        /// <param name="value">The argument to validate as non-negative.</param>
        /// <param name="paramName">The name of the parameter with which <paramref name="value" /> corresponds.</param>
        /// <typeparam name="T">The type of the value to validate.</typeparam>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="value" /> is negative.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfNegative<T>(T value, ExceptionArgument paramName) where T : unmanaged,
#if NET7_0_OR_GREATER
            ISignedNumber<T>
#else
            IComparable<T>
#endif
        {
#if NET7_0_OR_GREATER
            if (T.IsNegative(value))
#else
            if (value.CompareTo(default) < 0)
#endif
                throw new ArgumentOutOfRangeException(GetArgumentName(paramName), value, SR.ArgumentOutOfRange_MustBeNonNegative);
        }

        /// <summary>
        ///     Throws an <see cref="ArgumentOutOfRangeException" /> if <paramref name="value" /> is negative or zero.
        /// </summary>
        /// <param name="value">The argument to validate as non-zero and non-negative.</param>
        /// <param name="paramName">The name of the parameter with which <paramref name="value" /> corresponds.</param>
        /// <typeparam name="T">The type of the value to validate.</typeparam>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="value" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="value" /> is zero.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfNegativeOrZero<T>(T value, ExceptionArgument paramName) where T : unmanaged,
#if NET7_0_OR_GREATER
            ISignedNumber<T>
#else
            IComparable<T>
#endif
        {
#if NET7_0_OR_GREATER
            if (T.IsNegative(value) || T.IsZero(value))
#else
            if (value.CompareTo(default) <= 0)
#endif
                throw new ArgumentOutOfRangeException(GetArgumentName(paramName), value, SR.ArgumentOutOfRange_MustBeNonNegativeNonZero);
        }

        /// <summary>
        ///     Throws an <see cref="ArgumentOutOfRangeException" /> if <paramref name="value" /> is zero.
        /// </summary>
        /// <param name="value">The argument to validate as non-zero.</param>
        /// <param name="paramName">The name of the parameter with which <paramref name="value" /> corresponds.</param>
        /// <typeparam name="T">The type of the value to validate.</typeparam>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="value" /> is zero.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfZero<T>(T value, ExceptionArgument paramName) where T : unmanaged,
#if NET7_0_OR_GREATER
            INumber<T>
#else
            IComparable<T>
#endif
        {
#if NET7_0_OR_GREATER
            if (T.IsZero(value))
#else
            if (value.CompareTo(default) == 0)
#endif
                throw new ArgumentOutOfRangeException(GetArgumentName(paramName), value, SR.ArgumentOutOfRange_MustBeNonZero);
        }

        /// <summary>
        ///     Throws an <see cref="ArgumentOutOfRangeException" /> if
        ///     <paramref name="value" /> is greater than or equal to <paramref name="other" />.
        /// </summary>
        /// <param name="value">The argument to validate as less than <paramref name="other" />.</param>
        /// <param name="other">The value to compare with <paramref name="value" />.</param>
        /// <param name="paramName">The name of the parameter with which <paramref name="value" /> corresponds.</param>
        /// <typeparam name="T">The type of the values to compare.</typeparam>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="value" /> is greater than or equal to <paramref name="other" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfGreaterThanOrEqual<T>(T value, T other, ExceptionArgument paramName) where T : unmanaged, IComparable<T>
        {
            if (value.CompareTo(other) >= 0)
                throw new ArgumentOutOfRangeException(GetArgumentName(paramName), value, SR.ArgumentOutOfRange_MustBeLess);
        }

        /// <summary>
        ///     Throws an <see cref="ArgumentOutOfRangeException" /> if
        ///     <paramref name="value" /> is greater than <paramref name="other" />.
        /// </summary>
        /// <param name="value">The argument to validate as less than or equal to <paramref name="other" />.</param>
        /// <param name="other">The value to compare with <paramref name="value" />.</param>
        /// <param name="paramName">The name of the parameter with which <paramref name="value" /> corresponds.</param>
        /// <typeparam name="T">The type of the values to compare.</typeparam>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="value" /> is greater than <paramref name="other" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfGreaterThan<T>(T value, T other, ExceptionArgument paramName) where T : unmanaged, IComparable<T>
        {
            if (value.CompareTo(other) > 0)
                throw new ArgumentOutOfRangeException(GetArgumentName(paramName), value, SR.ArgumentOutOfRange_MustBeLessOrEqual);
        }

        /// <summary>
        ///     Throws an <see cref="ArgumentOutOfRangeException" /> if
        ///     <paramref name="value" /> is less than <paramref name="other" />.
        /// </summary>
        /// <param name="value">
        ///     The argument to validate as greater than or equal to <paramref name="other" />.
        /// </param>
        /// <param name="other">The value to compare with <paramref name="value" />.</param>
        /// <param name="paramName">The name of the parameter with which <paramref name="value" /> corresponds.</param>
        /// <typeparam name="T">The type of the values to compare.</typeparam>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="value" /> is less than <paramref name="other" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfLessThan<T>(T value, T other, ExceptionArgument paramName) where T : unmanaged, IComparable<T>
        {
            if (value.CompareTo(other) < 0)
                throw new ArgumentOutOfRangeException(GetArgumentName(paramName), value, SR.ArgumentOutOfRange_MustBeGreaterOrEqual);
        }

        /// <summary>
        ///     Throws an <see cref="ArgumentOutOfRangeException" /> if
        ///     <paramref name="value" /> is not equal to <paramref name="other" />.
        /// </summary>
        /// <param name="value">The argument to validate as equal to <paramref name="other" />.</param>
        /// <param name="other">The value to compare with <paramref name="value" />.</param>
        /// <param name="paramName">The name of the parameter with which <paramref name="value" /> corresponds.</param>
        /// <typeparam name="T">The type of the values to compare.</typeparam>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="value" /> is not equal to <paramref name="other" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfNotEqual<T>(T value, T other, ExceptionArgument paramName) where T : unmanaged, IEquatable<T>
        {
            if (!value.Equals(other))
                throw new ArgumentOutOfRangeException(GetArgumentName(paramName), value, SR.Format(SR.ArgumentOutOfRange_MustBeEqual, value, other));
        }

        /// <summary>
        ///     Throws an <see cref="ArgumentException" /> if <paramref name="value" /> is not a power of two.
        /// </summary>
        /// <param name="value">The alignment value to validate.</param>
        /// <param name="paramName">The name of the parameter with which <paramref name="value" /> corresponds.</param>
        /// <exception cref="ArgumentException">
        ///     Thrown when <paramref name="value" /> is not a power of two.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfAlignmentNotBePow2(nuint value, ExceptionArgument paramName)
        {
            if (!BitOperationsHelpers.IsPow2(value))
                throw new ArgumentException(SR.Argument_AlignmentMustBePow2, GetArgumentName(paramName));
        }

        /// <summary>
        ///     Throws an <see cref="ArgumentException" /> if the location described by
        ///     <paramref name="bitOffset" /> is not naturally aligned for a value of
        ///     <paramref name="bitWidth" /> bits inside its enclosing 4-byte word.
        /// </summary>
        /// <param name="bitOffset">The bit offset of the value inside the enclosing 4-byte word.</param>
        /// <param name="bitWidth">The width of the value in bits.</param>
        /// <param name="paramName">The name of the parameter with which the location corresponds.</param>
        /// <exception cref="ArgumentException">
        ///     Thrown when <paramref name="bitOffset" /> is not aligned to <paramref name="bitWidth" />.
        /// </exception>
        /// <remarks>
        ///     The width mask wraps, so a <paramref name="bitWidth" /> of zero gives an all-ones mask
        ///     and only a zero <paramref name="bitOffset" /> is accepted.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfNotNaturallyAligned(nuint bitOffset, nuint bitWidth, ExceptionArgument paramName)
        {
            if ((bitOffset & bitWidth.WrappingSub(Usize.FromI32Unchecked(1))) != Usize.FromI32Unchecked(0))
                throw new ArgumentException(SR.Format(SR.Argument_AlignmentMustBeNatural, bitWidth, bitOffset), GetArgumentName(paramName));
        }

        /// <summary>
        ///     Throws an <see cref="ArgumentOutOfRangeException" /> if
        ///     <paramref name="value" /> is not in the range [0.0, 1.0].
        /// </summary>
        /// <param name="value">The argument to validate as a probability in the range [0.0, 1.0] inclusive.</param>
        /// <param name="paramName">The name of the parameter with which <paramref name="value" /> corresponds.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="value" /> is less than zero.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="value" /> is greater than one.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="value" /> is <see cref="double.NaN" />.
        /// </exception>
        /// <remarks>
        ///     <see cref="double.NaN" /> compares false against both bounds, so the test is written
        ///     as a negated in-range check in order to reject it.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfProbabilityOutOfRange(double value, ExceptionArgument paramName)
        {
            if (!(value >= 0.0D && value <= 1.0D))
                throw new ArgumentOutOfRangeException(GetArgumentName(paramName), value, SR.ArgumentOutOfRange_MustBeBetweenZeroAndOne);
        }

        /// <summary>
        ///     Throws an <see cref="ArgumentNullException" /> if <paramref name="argument" /> is null.
        /// </summary>
        /// <param name="argument">The reference type argument to validate as non-null.</param>
        /// <param name="paramName">
        ///     The name of the parameter with which <paramref name="argument" /> corresponds.
        /// </param>
        /// <typeparam name="T">The type of the reference type argument.</typeparam>
        /// <exception cref="ArgumentNullException">
        ///     Thrown when <paramref name="argument" /> is <see langword="null" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfNull<T>(T? argument, ExceptionArgument paramName) where T : class
        {
            if (argument == null)
                throw new ArgumentNullException(GetArgumentName(paramName), SR.ArgumentNull_MustBeNotNull);
        }

        /// <summary>
        ///     Throws an <see cref="ArgumentNullException" /> if <paramref name="argument" /> is null.
        /// </summary>
        /// <param name="argument">The pointer argument to validate as non-null.</param>
        /// <param name="paramName">
        ///     The name of the parameter with which <paramref name="argument" /> corresponds.
        /// </param>
        /// <exception cref="ArgumentNullException">
        ///     Thrown when <paramref name="argument" /> is <see langword="null" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfNull(void* argument, ExceptionArgument paramName)
        {
            if (argument == null)
                throw new ArgumentNullException(GetArgumentName(paramName), SR.ArgumentNull_MustBeNotNull);
        }

        /// <summary>
        ///     Throws an <see cref="ArgumentException" /> if <paramref name="argument" /> is empty.
        /// </summary>
        /// <param name="argument">The buffer to validate.</param>
        /// <param name="paramName">
        ///     The name of the parameter with which <paramref name="argument" /> corresponds.
        /// </param>
        /// <typeparam name="T">The type of the elements in the buffer.</typeparam>
        /// <exception cref="ArgumentException">
        ///     Thrown when <paramref name="argument" /> is empty.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfSpanEmpty<T>(Span<T> argument, ExceptionArgument paramName)
        {
            if (argument.IsEmpty)
                throw new ArgumentException(SR.Argument_Empty, GetArgumentName(paramName));
        }

        /// <summary>
        ///     Throws an <see cref="ArgumentException" /> if <paramref name="argument" /> is empty.
        /// </summary>
        /// <param name="argument">The buffer to validate.</param>
        /// <param name="paramName">
        ///     The name of the parameter with which <paramref name="argument" /> corresponds.
        /// </param>
        /// <typeparam name="T">The type of the elements in the buffer.</typeparam>
        /// <exception cref="ArgumentException">
        ///     Thrown when <paramref name="argument" /> is empty.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfReadOnlySpanEmpty<T>(ReadOnlySpan<T> argument, ExceptionArgument paramName)
        {
            if (argument.IsEmpty)
                throw new ArgumentException(SR.Argument_Empty, GetArgumentName(paramName));
        }

        /// <summary>
        ///     Throws an <see cref="InvalidOperationException" /> if
        ///     <paramref name="value" /> does not equal <paramref name="other" />.
        /// </summary>
        /// <param name="value">The collection version captured by the enumerator.</param>
        /// <param name="other">The current collection version.</param>
        /// <typeparam name="T">The type of the collection version values.</typeparam>
        /// <exception cref="InvalidOperationException">
        ///     Thrown when <paramref name="value" /> is not equal to <paramref name="other" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfEnumFailedVersion<T>(T value, T other) where T : unmanaged, IEquatable<T>
        {
            if (!value.Equals(other))
                throw new InvalidOperationException(SR.InvalidOperation_EnumFailedVersion);
        }

        /// <summary>
        ///     Throws an <see cref="IOException" /> if <paramref name="value" /> is negative (seek before begin).
        /// </summary>
        /// <param name="value">The seek position to validate.</param>
        /// <typeparam name="T">The type of the position value.</typeparam>
        /// <exception cref="IOException">
        ///     Thrown when <paramref name="value" /> is negative.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfSeekBeforeBegin<T>(T value) where T : unmanaged,
#if NET7_0_OR_GREATER
            ISignedNumber<T>
#else
            IComparable<T>
#endif
        {
#if NET7_0_OR_GREATER
            if (T.IsNegative(value))
#else
            if (value.CompareTo(default) < 0)
#endif
                throw new IOException(SR.IO_SeekBeforeBegin);
        }

        /// <summary>
        ///     Throws an <see cref="IOException" /> if <paramref name="value" /> is negative (stream too long).
        /// </summary>
        /// <param name="value">The stream length value to validate.</param>
        /// <typeparam name="T">The type of the length value.</typeparam>
        /// <exception cref="IOException">
        ///     Thrown when <paramref name="value" /> is negative.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfStreamTooLong<T>(T value) where T : unmanaged,
#if NET7_0_OR_GREATER
            ISignedNumber<T>
#else
            IComparable<T>
#endif
        {
#if NET7_0_OR_GREATER
            if (T.IsNegative(value))
#else
            if (value.CompareTo(default) < 0)
#endif
                ThrowStreamTooLongException();
        }

        /// <summary>
        ///     Throws an <see cref="InvalidOperationException" /> if <paramref name="value" /> is zero (empty queue).
        /// </summary>
        /// <param name="value">The queue count to validate.</param>
        /// <typeparam name="T">The type of the count value.</typeparam>
        /// <exception cref="InvalidOperationException">
        ///     Thrown when <paramref name="value" /> is zero.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfEmptyQueue<T>(T value) where T : unmanaged,
#if NET7_0_OR_GREATER
            INumberBase<T>
#else
            IComparable<T>
#endif
        {
#if NET7_0_OR_GREATER
            if (T.IsZero(value))
#else
            if (value.CompareTo(default) == 0)
#endif
                throw new InvalidOperationException(SR.InvalidOperation_EmptyQueue);
        }

        /// <summary>
        ///     Throws an <see cref="InvalidOperationException" /> if <paramref name="value" />
        ///     is greater than or equal to <paramref name="other" /> (empty stack).
        /// </summary>
        /// <param name="value">The current stack index to validate.</param>
        /// <param name="other">The stack capacity to compare against.</param>
        /// <typeparam name="T">The type of the index and capacity values.</typeparam>
        /// <exception cref="InvalidOperationException">
        ///     Thrown when <paramref name="value" /> is greater than or equal to <paramref name="other" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfEmptyStack<T>(T value, T other) where T : unmanaged, IComparable<T>
        {
            if (value.CompareTo(other) >= 0)
                throw new InvalidOperationException(SR.InvalidOperation_EmptyStack);
        }

        /// <summary>
        ///     Throws an <see cref="InvalidOperationException" /> if
        ///     <paramref name="value" /> is negative (hashtable capacity overflow).
        /// </summary>
        /// <param name="value">The hashtable capacity to validate.</param>
        /// <typeparam name="T">The type of the capacity value.</typeparam>
        /// <exception cref="InvalidOperationException">
        ///     Thrown when <paramref name="value" /> is negative.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfHashtableCapacityOverflow<T>(T value) where T : unmanaged,
#if NET7_0_OR_GREATER
            ISignedNumber<T>
#else
            IComparable<T>
#endif
        {
#if NET7_0_OR_GREATER
            if (T.IsNegative(value))
#else
            if (value.CompareTo(default) < 0)
#endif
                throw new InvalidOperationException(SR.InvalidOperation_HashtableCapacityOverflow);
        }

        /// <summary>
        ///     Throws a <see cref="NotSupportedException" /> if the sizes of
        ///     <typeparamref name="TFrom" /> and <typeparamref name="TTo" /> are not the same.
        /// </summary>
        /// <typeparam name="TFrom">The source unmanaged type.</typeparam>
        /// <typeparam name="TTo">The destination unmanaged type.</typeparam>
        /// <exception cref="NotSupportedException">
        ///     Thrown when the sizes of <typeparamref name="TFrom" /> and <typeparamref name="TTo" /> differ.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfNotSameSizes<TFrom, TTo>() where TFrom : unmanaged where TTo : unmanaged
        {
            if (Unsafe.SizeOf<TFrom>() != Unsafe.SizeOf<TTo>())
                ThrowNotSupportedException();
        }

        /// <summary>
        ///     Throws an <see cref="ArgumentNullException" /> if <paramref name="argument" /> has not been initialized.
        /// </summary>
        /// <param name="argument">The value to validate.</param>
        /// <param name="paramName">The name of the parameter with which <paramref name="argument" /> corresponds.</param>
        /// <typeparam name="T">The type of the value to validate.</typeparam>
        /// <exception cref="ArgumentNullException">
        ///     Thrown when <paramref name="argument" /> does not represent a created instance.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfNotCreated<T>(ref T argument, ExceptionArgument paramName) where T : unmanaged, IIsCreated
        {
            if (!argument.IsCreated)
                ThrowArgumentNullException(paramName);
        }

        /// <summary>
        ///     Throws a <see cref="KeyNotFoundException" /> with the specified key value.
        /// </summary>
        /// <param name="value">The key value that was not found.</param>
        /// <typeparam name="T">The type of the key value.</typeparam>
        /// <exception cref="KeyNotFoundException">Thrown for the specified missing key.</exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails while formatting the missing key.</exception>
        [DoesNotReturn]
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ThrowKeyNotFoundException<T>(T? value) => throw new KeyNotFoundException(value?.ToString());

        /// <summary>
        ///     Throws an <see cref="ArgumentException" /> for duplicate key addition.
        /// </summary>
        /// <param name="value">The duplicate key value.</param>
        /// <typeparam name="T">The type of the key value.</typeparam>
        /// <exception cref="ArgumentException">Thrown for the specified duplicate key.</exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails while formatting the duplicate key.</exception>
        [DoesNotReturn]
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ThrowAddingDuplicateWithKeyException<T>(T? value) => throw new ArgumentException(SR.Format(SR.Argument_AddingDuplicateWithKey, value));

        /// <summary>
        ///     Throws an <see cref="ArgumentException" /> for invalid seek origin.
        /// </summary>
        /// <exception cref="ArgumentException">Always thrown.</exception>
        [DoesNotReturn]
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ThrowInvalidSeekOriginException() => throw new ArgumentException(SR.Argument_InvalidSeekOrigin, SR.parameter_loc);

        /// <summary>
        ///     Throws an <see cref="IOException" /> indicating that the
        ///     stream would be longer than <see cref="int.MaxValue" /> bytes.
        /// </summary>
        /// <exception cref="IOException">Always thrown.</exception>
        [DoesNotReturn]
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ThrowStreamTooLongException() => throw new IOException(SR.IO_StreamTooLong);

        /// <summary>
        ///     Throws an <see cref="ArgumentException" /> for differing array lengths.
        /// </summary>
        /// <exception cref="ArgumentException">Always thrown.</exception>
        [DoesNotReturn]
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ThrowArrayLengthsDifferException() => throw new ArgumentException(SR.Argument_ArrayLengthsDiffer);

        /// <summary>
        ///     Throws an <see cref="OutOfMemoryException" />.
        /// </summary>
        /// <exception cref="OutOfMemoryException">Always thrown.</exception>
        [DoesNotReturn]
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ThrowOutOfMemoryException() => throw new OutOfMemoryException();

        /// <summary>
        ///     Throws an <see cref="ArgumentNullException" /> for null arguments.
        /// </summary>
        /// <param name="paramName">The name of the parameter that is null.</param>
        /// <exception cref="ArgumentNullException">Always thrown.</exception>
        [DoesNotReturn]
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ThrowArgumentNullException(ExceptionArgument paramName) => throw new ArgumentNullException(GetArgumentName(paramName));

        /// <summary>
        ///     Throws an <see cref="InvalidOperationException" /> for concurrent operations not supported.
        /// </summary>
        /// <exception cref="InvalidOperationException">Always thrown.</exception>
        [DoesNotReturn]
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ThrowConcurrentOperationsNotSupportedException() => throw new InvalidOperationException(SR.InvalidOperation_ConcurrentOperationsNotSupported);

        /// <summary>
        ///     Throws an <see cref="ArgumentOutOfRangeException" /> for unaligned memory.
        /// </summary>
        /// <param name="value">The required alignment value in bytes.</param>
        /// <param name="paramName">The name of the parameter with unaligned memory.</param>
        /// <typeparam name="T">The type of the alignment value.</typeparam>
        /// <exception cref="ArgumentOutOfRangeException">Thrown for the specified required alignment.</exception>
        [DoesNotReturn]
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ThrowMustBeAlignedToException<T>(T value, ExceptionArgument paramName) where T : unmanaged => throw new ArgumentOutOfRangeException(GetArgumentName(paramName), SR.Format(SR.ArgumentOutOfRange_MustBeAlignedTo, value));

        /// <summary>
        ///     Throws an <see cref="ArgumentException" /> for buffers not from a memory pool.
        /// </summary>
        /// <param name="paramName">The name of the parameter with the invalid buffer.</param>
        /// <exception cref="ArgumentException">Always thrown.</exception>
        [DoesNotReturn]
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ThrowBufferNotFromPoolException(ExceptionArgument paramName) => throw new ArgumentException(SR.Argument_BufferNotFromPool, GetArgumentName(paramName));

        /// <summary>
        ///     Throws a <see cref="NotSupportedException" /> indicating
        ///     that the Equals method cannot be called in this context.
        /// </summary>
        /// <exception cref="NotSupportedException">Always thrown.</exception>
        [DoesNotReturn]
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ThrowCannotCallEqualsException() => throw new NotSupportedException(SR.NotSupported_CannotCallEquals);

        /// <summary>
        ///     Throws a <see cref="NotSupportedException" /> indicating
        ///     that the GetHashCode method cannot be called in this context.
        /// </summary>
        /// <exception cref="NotSupportedException">Always thrown.</exception>
        [DoesNotReturn]
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ThrowCannotCallGetHashCodeException() => throw new NotSupportedException(SR.NotSupported_CannotCallGetHashCode);

        /// <summary>
        ///     Throws a <see cref="NotSupportedException" />.
        /// </summary>
        /// <exception cref="NotSupportedException">Always thrown.</exception>
        [DoesNotReturn]
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ThrowNotSupportedException() => throw new NotSupportedException();

        /// <summary>
        ///     Throws a <see cref="FormatException" /> indicating
        ///     that the string format is invalid at a specific offset.
        /// </summary>
        /// <param name="offset">The offset where the format is invalid.</param>
        /// <param name="reason">The reason why the format is invalid.</param>
        /// <exception cref="FormatException">Thrown for the specified invalid format and offset.</exception>
        [DoesNotReturn]
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ThrowFormatInvalidString(int offset, ExceptionResource reason) => throw new FormatException(SR.Format(SR.Format_InvalidStringWithOffsetAndReason, offset, GetResourceString(reason)));

        /// <summary>
        ///     Throws a <see cref="FormatException" /> indicating that the index is out of range for the format.
        /// </summary>
        /// <exception cref="FormatException">Always thrown.</exception>
        [DoesNotReturn]
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ThrowFormatIndexOutOfRange() => throw new FormatException(SR.Format_IndexOutOfRange);

        /// <summary>
        ///     Throws an <see cref="InvalidOperationException" />.
        /// </summary>
        /// <exception cref="InvalidOperationException">Always thrown.</exception>
        [DoesNotReturn]
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ThrowInvalidOperationException() => throw new InvalidOperationException();

        /// <summary>
        ///     Returns the argument name string associated with the specified <see cref="ExceptionArgument" /> value.
        /// </summary>
        /// <param name="argument">The <see cref="ExceptionArgument" /> value to convert.</param>
        /// <returns>
        ///     The name of the parameter, or <see langword="null" /> if
        ///     <paramref name="argument" /> has no corresponding name.
        /// </returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string? GetArgumentName(ExceptionArgument argument) => argument switch
        {
            ExceptionArgument.addValueFactory => "addValueFactory",
            ExceptionArgument.alignment => "alignment",
            ExceptionArgument.array => "array",
            ExceptionArgument.buffer => "buffer",
            ExceptionArgument.byteCount => "byteCount",
            ExceptionArgument.call => "call",
            ExceptionArgument.capacity => "capacity",
            ExceptionArgument.charCount => "charCount",
            ExceptionArgument.concurrencyLevel => "concurrencyLevel",
            ExceptionArgument.count => "count",
            ExceptionArgument.elementCount => "elementCount",
            ExceptionArgument.elementIndex => "elementIndex",
            ExceptionArgument.format => "format",
            ExceptionArgument.index => "index",
            ExceptionArgument.initialCapacity => "initialCapacity",
            ExceptionArgument.key => "key",
            ExceptionArgument.left => "left",
            ExceptionArgument.length => "length",
            ExceptionArgument.location => "location",
            ExceptionArgument.maxFreeChunks => "maxFreeChunks",
            ExceptionArgument.maxFreeSlabs => "maxFreeSlabs",
            ExceptionArgument.maxLength => "maxLength",
            ExceptionArgument.minimumLength => "minimumLength",
            ExceptionArgument.obj => "obj",
            ExceptionArgument.offset => "offset",
            ExceptionArgument.position => "position",
            ExceptionArgument.repeatCount => "repeatCount",
            ExceptionArgument.right => "right",
            ExceptionArgument.seed => "seed",
            ExceptionArgument.size => "size",
            ExceptionArgument.sleep1Threshold => "sleep1Threshold",
            ExceptionArgument.source => "source",
            ExceptionArgument.stringLength => "stringLength",
            ExceptionArgument.trueProbability => "trueProbability",
            ExceptionArgument.updateValueFactory => "updateValueFactory",
            ExceptionArgument.value => "value",
            ExceptionArgument.valueFactory => "valueFactory",
            ExceptionArgument.x => "x",
            ExceptionArgument.y => "y",
            ExceptionArgument.z => "z",
            _ => null
        };

        /// <summary>
        ///     Returns the resource string associated with the specified <see cref="ExceptionResource" /> value.
        /// </summary>
        /// <param name="resource">The <see cref="ExceptionResource" /> value to convert.</param>
        /// <returns>
        ///     The resource string, or <see langword="null" /> if
        ///     <paramref name="resource" /> has no corresponding string.
        /// </returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string? GetResourceString(ExceptionResource resource) => resource switch
        {
            ExceptionResource.Format_ExpectedAsciiDigit => SR.Format_ExpectedAsciiDigit,
            ExceptionResource.Format_UnclosedFormatItem => SR.Format_UnclosedFormatItem,
            ExceptionResource.Format_UnexpectedClosingBrace => SR.Format_UnexpectedClosingBrace,
            _ => null
        };

#if !NET5_0_OR_GREATER
        /// <summary>
        ///     Throws an <see cref="ArgumentOutOfRangeException" /> if
        ///     <paramref name="value" /> is greater than <paramref name="other" />.
        /// </summary>
        /// <param name="value">The argument to validate as less than or equal to <paramref name="other" />.</param>
        /// <param name="other">The value to compare with <paramref name="value" />.</param>
        /// <param name="paramName">The name of the parameter with which <paramref name="value" /> corresponds.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="value" /> is greater than <paramref name="other" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfGreaterThan(nuint value, nuint other, ExceptionArgument paramName)
        {
            if (value > other)
                throw new ArgumentOutOfRangeException(GetArgumentName(paramName), value, SR.ArgumentOutOfRange_MustBeLessOrEqual);
        }

        /// <summary>
        ///     Throws an <see cref="ArgumentOutOfRangeException" /> if
        ///     <paramref name="value" /> is less than <paramref name="other" />.
        /// </summary>
        /// <param name="value">
        ///     The argument to validate as greater than or equal to <paramref name="other" />.
        /// </param>
        /// <param name="other">The value to compare with <paramref name="value" />.</param>
        /// <param name="paramName">The name of the parameter with which <paramref name="value" /> corresponds.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="value" /> is less than <paramref name="other" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void ThrowIfLessThan(nuint value, nuint other, ExceptionArgument paramName)
        {
            if (value < other)
                throw new ArgumentOutOfRangeException(GetArgumentName(paramName), value, SR.ArgumentOutOfRange_MustBeGreaterOrEqual);
        }
#endif
    }
}