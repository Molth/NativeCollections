using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;

#pragma warning disable CA2231 // Overload operator equals on overriding ValueType.Equals.
#pragma warning disable CS0809 // Obsolete member overrides non-obsolete member.
#pragma warning disable CS9084 // Struct member returns 'this' or other instance members by reference.

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Provides atomic operations on a <see cref="short" /> value.
    /// </summary>
    /// <remarks>
    ///     The underlying value must be naturally aligned to 2 bytes;
    ///     see <see cref="UnsafeAtomicU16" /> for details.
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    [UnsafeCollection(FromType.Standard | FromType.Rust)]
    [BindingType(typeof(Interlocked))]
    public unsafe struct UnsafeAtomicI16
    {
        /// <summary>
        ///     Gets the underlying value.
        /// </summary>
        private UnsafeAtomicU16 _value;

        /// <summary>
        ///     Initializes a new instance of this class with the specified value.
        /// </summary>
        /// <param name="value">The initial value.</param>
        private UnsafeAtomicI16(UnsafeAtomicU16 value) => _value = value;

        /// <summary>
        ///     Creates a new instance.
        /// </summary>
        /// <param name="value">The initial value.</param>
        /// <returns>A new atomic value initialized to <paramref name="value" />.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UnsafeAtomicI16 Create(short value) => new(UnsafeAtomicU16.Create(U16.FromI16Unchecked(value)));

        /// <summary>
        ///     Returns a reference to the underlying atomic value.
        /// </summary>
        /// <returns>A reference to the atomic value.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref short AsRef() => ref Unsafe.As<UnsafeAtomicU16, short>(ref _value);

        /// <summary>
        ///     Bitwise "nands" two 16-bit signed integers and replaces
        ///     the first integer with the result, as an atomic operation.
        /// </summary>
        /// <param name="value">The value to combine with the current value.</param>
        /// <returns>The original value.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown on targets earlier than .NET 9 when the underlying value is not naturally aligned to 2 bytes.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public short Nand(short value) => I16.FromU16Unchecked(_value.Nand(U16.FromI16Unchecked(value)));

        /// <summary>
        ///     Bitwise "ands" two 16-bit signed integers and replaces
        ///     the first integer with the result, as an atomic operation.
        /// </summary>
        /// <param name="value">The value to combine with the current value.</param>
        /// <returns>The original value.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown on targets earlier than .NET 9 when the underlying value is not naturally aligned to 2 bytes.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public short And(short value) => I16.FromU16Unchecked(_value.And(U16.FromI16Unchecked(value)));

        /// <summary>
        ///     Bitwise "ors" two 16-bit signed integers and replaces the
        ///     first integer with the result, as an atomic operation.
        /// </summary>
        /// <param name="value">The value to combine with the current value.</param>
        /// <returns>The original value.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown on targets earlier than .NET 9 when the underlying value is not naturally aligned to 2 bytes.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public short Or(short value) => I16.FromU16Unchecked(_value.Or(U16.FromI16Unchecked(value)));

        /// <summary>
        ///     Bitwise "xors" two 16-bit signed integers and replaces
        ///     the first integer with the result, as an atomic operation.
        /// </summary>
        /// <param name="value">The value to combine with the current value.</param>
        /// <returns>The original value.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown on targets earlier than .NET 9 when the underlying value is not naturally aligned to 2 bytes.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public short Xor(short value) => I16.FromU16Unchecked(_value.Xor(U16.FromI16Unchecked(value)));

        /// <summary>
        ///     Adds two values and replaces the first integer with the sum, as an atomic operation.
        /// </summary>
        /// <param name="value">The value to add to the current value.</param>
        /// <returns>The new value stored.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown on targets earlier than .NET 9 when the underlying value is not naturally aligned to 2 bytes.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public short Add(short value) => I16.FromU16Unchecked(_value.Add(U16.FromI16Unchecked(value)));

        /// <summary>
        ///     Subtracts two values and replaces the first integer with the difference, as an atomic operation.
        /// </summary>
        /// <param name="value">The value to subtract from the current value.</param>
        /// <returns>The new value stored.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown on targets earlier than .NET 9 when the underlying value is not naturally aligned to 2 bytes.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public short Sub(short value) => I16.FromU16Unchecked(_value.Sub(U16.FromI16Unchecked(value)));

        /// <summary>
        ///     Finds the maximum of the current value and the argument, and sets the new value to the result.
        /// </summary>
        /// <param name="value">The value to compare with the current value.</param>
        /// <returns>The original value.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown on targets earlier than .NET 9 when the underlying value is not naturally aligned to 2 bytes.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public short Max(short value) => I16.FromU16Unchecked(AtomicHelpers.Update(ref _value.AsRef(), value, &Math.Max));

        /// <summary>
        ///     Finds the minimum of the current value and the argument, and sets the new value to the result.
        /// </summary>
        /// <param name="value">The value to compare with the current value.</param>
        /// <returns>The original value.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown on targets earlier than .NET 9 when the underlying value is not naturally aligned to 2 bytes.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public short Min(short value) => I16.FromU16Unchecked(AtomicHelpers.Update(ref _value.AsRef(), value, &Math.Min));

        /// <summary>
        ///     Returns a value, loaded as an atomic operation.
        /// </summary>
        /// <param name="order">The memory ordering constraint applied to the load operation.</param>
        /// <returns>The loaded value.</returns>
        /// <exception cref="NotSupportedException">Thrown when <paramref name="order" /> is not supported.</exception>
        /// <exception cref="ArgumentException">
        ///     Thrown on targets earlier than .NET 9 when <paramref name="order" /> is <see cref="Ordering.SeqCst" />
        ///     and the underlying value is not naturally aligned to 2 bytes.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public short Load(Ordering order) => I16.FromU16Unchecked(_value.Load(order));

        /// <summary>
        ///     Sets a variable to a specified value, as an atomic operation.
        /// </summary>
        /// <param name="value">The value to store.</param>
        /// <param name="order">The memory ordering constraint applied to the store operation.</param>
        /// <exception cref="NotSupportedException">Thrown when <paramref name="order" /> is not supported.</exception>
        /// <exception cref="ArgumentException">
        ///     Thrown on targets earlier than .NET 9 when <paramref name="order" /> is <see cref="Ordering.SeqCst" />
        ///     and the underlying value is not naturally aligned to 2 bytes.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Store(short value, Ordering order) => _value.Store(U16.FromI16Unchecked(value), order);

        /// <summary>
        ///     Sets a variable to a specified value and returns the original value, as an atomic operation.
        /// </summary>
        /// <param name="value">The value to store.</param>
        /// <returns>The original value.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown on targets earlier than .NET 9 when the underlying value is not naturally aligned to 2 bytes.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public short Exchange(short value) => I16.FromU16Unchecked(_value.Exchange(U16.FromI16Unchecked(value)));

        /// <summary>
        ///     Compares two values for equality and, if they are equal, replaces the first value, as an atomic operation.
        /// </summary>
        /// <param name="value">
        ///     The value that replaces the destination value if the comparison results in equality.
        /// </param>
        /// <param name="comparand">The value that is compared to the value at the destination.</param>
        /// <returns>The original value.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown on targets earlier than .NET 9 when the underlying value is not naturally aligned to 2 bytes.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public short CompareExchange(short value, short comparand) => I16.FromU16Unchecked(_value.CompareExchange(U16.FromI16Unchecked(value), U16.FromI16Unchecked(comparand)));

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
        public readonly override string ToString() => "UnsafeAtomicI16";
    }
}