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
    ///     Provides atomic operations on a <see cref="char" /> value.
    /// </summary>
    /// <remarks>
    ///     The underlying value must be naturally aligned to 2 bytes;
    ///     see <see cref="UnsafeAtomicU16" /> for details.
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    [UnsafeCollection(FromType.Standard)]
    [BindingType(typeof(Interlocked))]
    public unsafe struct UnsafeAtomicChar
    {
        /// <summary>
        ///     Gets the underlying value.
        /// </summary>
        private UnsafeAtomicU16 _value;

        /// <summary>
        ///     Initializes a new instance of this class with the specified value.
        /// </summary>
        /// <param name="value">The initial value.</param>
        private UnsafeAtomicChar(UnsafeAtomicU16 value) => _value = value;

        /// <summary>
        ///     Creates a new instance.
        /// </summary>
        /// <param name="value">The initial value.</param>
        /// <returns>A new atomic value initialized to <paramref name="value" />.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UnsafeAtomicChar Create(char value) => new(UnsafeAtomicU16.Create(U16.FromCharUnchecked(value)));

        /// <summary>
        ///     Returns a reference to the underlying atomic value.
        /// </summary>
        /// <returns>A reference to the atomic value.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref char AsRef() => ref Unsafe.As<UnsafeAtomicU16, char>(ref _value);

        /// <summary>
        ///     Bitwise "nands" two 16-bit unsigned integers and replaces
        ///     the first integer with the result, as an atomic operation.
        /// </summary>
        /// <param name="value">The value to combine with the current value.</param>
        /// <returns>The original value.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown on targets earlier than .NET 9 when the underlying value is not naturally aligned to 2 bytes.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public char Nand(char value) => Char.FromU16Unchecked(_value.Nand(U16.FromCharUnchecked(value)));

        /// <summary>
        ///     Bitwise "ands" two 16-bit unsigned integers and replaces
        ///     the first integer with the result, as an atomic operation.
        /// </summary>
        /// <param name="value">The value to combine with the current value.</param>
        /// <returns>The original value.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown on targets earlier than .NET 9 when the underlying value is not naturally aligned to 2 bytes.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public char And(char value) => Char.FromU16Unchecked(_value.And(U16.FromCharUnchecked(value)));

        /// <summary>
        ///     Bitwise "ors" two 16-bit unsigned integers and replaces
        ///     the first integer with the result, as an atomic operation.
        /// </summary>
        /// <param name="value">The value to combine with the current value.</param>
        /// <returns>The original value.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown on targets earlier than .NET 9 when the underlying value is not naturally aligned to 2 bytes.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public char Or(char value) => Char.FromU16Unchecked(_value.Or(U16.FromCharUnchecked(value)));

        /// <summary>
        ///     Bitwise "xors" two 16-bit unsigned integers and replaces
        ///     the first integer with the result, as an atomic operation.
        /// </summary>
        /// <param name="value">The value to combine with the current value.</param>
        /// <returns>The original value.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown on targets earlier than .NET 9 when the underlying value is not naturally aligned to 2 bytes.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public char Xor(char value) => Char.FromU16Unchecked(_value.Xor(U16.FromCharUnchecked(value)));

        /// <summary>
        ///     Adds two values and replaces the first integer with the sum, as an atomic operation.
        /// </summary>
        /// <param name="value">The value to add to the current value.</param>
        /// <returns>The new value stored.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown on targets earlier than .NET 9 when the underlying value is not naturally aligned to 2 bytes.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public char Add(char value) => Char.FromU16Unchecked(_value.Add(U16.FromCharUnchecked(value)));

        /// <summary>
        ///     Subtracts two values and replaces the first integer with the difference, as an atomic operation.
        /// </summary>
        /// <param name="value">The value to subtract from the current value.</param>
        /// <returns>The new value stored.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown on targets earlier than .NET 9 when the underlying value is not naturally aligned to 2 bytes.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public char Sub(char value) => Char.FromU16Unchecked(_value.Sub(U16.FromCharUnchecked(value)));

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
        public char Load(Ordering order) => Char.FromU16Unchecked(_value.Load(order));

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
        public void Store(char value, Ordering order) => _value.Store(U16.FromCharUnchecked(value), order);

        /// <summary>
        ///     Sets a variable to a specified value and returns the original value, as an atomic operation.
        /// </summary>
        /// <param name="value">The value to store.</param>
        /// <returns>The original value.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown on targets earlier than .NET 9 when the underlying value is not naturally aligned to 2 bytes.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public char Exchange(char value) => Char.FromU16Unchecked(_value.Exchange(U16.FromCharUnchecked(value)));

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
        public char CompareExchange(char value, char comparand) => Char.FromU16Unchecked(_value.CompareExchange(U16.FromCharUnchecked(value), U16.FromCharUnchecked(comparand)));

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
        public readonly override string ToString() => "UnsafeAtomicChar";
    }
}