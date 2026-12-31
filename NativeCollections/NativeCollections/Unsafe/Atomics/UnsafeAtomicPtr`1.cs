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
    ///     Provides atomic operations on a pointer to type <typeparamref name="T" />.
    /// </summary>
    /// <typeparam name="T">The unmanaged type pointed to.</typeparam>
    [StructLayout(LayoutKind.Sequential)]
    [UnsafeCollection(FromType.Standard | FromType.Rust)]
    [BindingType(typeof(Interlocked))]
    public unsafe struct UnsafeAtomicPtr<T> where T : unmanaged
    {
        /// <summary>
        ///     Gets the underlying value.
        /// </summary>
        private UnsafeAtomicUsize _value;

        /// <summary>
        ///     Initializes a new instance of this class.
        /// </summary>
        /// <param name="handle">The initial value.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private UnsafeAtomicPtr(UnsafeAtomicUsize handle) => _value = handle;

        /// <summary>
        ///     Wraps an external pointer in an atomic pointer.
        /// </summary>
        /// <param name="handle">The pointer to wrap.</param>
        /// <returns>An atomic pointer initialized with <paramref name="handle" />.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UnsafeAtomicPtr<T> From(T* handle) => From(Usize.FromPtrUnchecked(handle));

        /// <summary>
        ///     Wraps a native integer pointer value in an atomic pointer.
        /// </summary>
        /// <param name="handle">The native integer representation of the pointer to wrap.</param>
        /// <returns>An atomic pointer initialized with <paramref name="handle" />.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UnsafeAtomicPtr<T> From(nuint handle) => new(UnsafeAtomicUsize.Create(handle));

        /// <summary>
        ///     Wraps an external reference in an atomic pointer.
        /// </summary>
        /// <param name="reference">The reference to wrap.</param>
        /// <returns>A new instance initialized with the address of <paramref name="reference" />.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UnsafeAtomicPtr<T> From([MustBePinned] ref T reference) => From(UnsafeHelpers.AsPointer(ref reference));

        /// <summary>
        ///     Wraps the first element of an external span in an atomic pointer.
        /// </summary>
        /// <param name="buffer">A nonempty span whose first element supplies the initial address.</param>
        /// <returns>A new instance initialized with the address of the first element of <paramref name="buffer" />.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UnsafeAtomicPtr<T> From([MustBePinned] Span<T> buffer) => From(UnsafeHelpers.AsPointer(ref MemoryMarshal.GetReference(buffer)));

        /// <summary>
        ///     Returns a reference to the underlying atomic pointer.
        /// </summary>
        /// <returns>A reference to the atomic pointer.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref T* AsRef() => ref Unsafe.As<UnsafeAtomicUsize, RawPtr<T>>(ref _value).Handle;

        /// <summary>
        ///     Returns a value, loaded as an atomic operation.
        /// </summary>
        /// <param name="order">The memory ordering constraint applied to the load operation.</param>
        /// <returns>The loaded value.</returns>
        /// <exception cref="NotSupportedException">Thrown when <paramref name="order" /> is not supported.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T* Load(Ordering order) => (T*)_value.Load(order);

        /// <summary>
        ///     Sets a variable to a specified value, as an atomic operation.
        /// </summary>
        /// <param name="value">The value to store.</param>
        /// <param name="order">The memory ordering constraint applied to the store operation.</param>
        /// <exception cref="NotSupportedException">Thrown when <paramref name="order" /> is not supported.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Store(T* value, Ordering order) => _value.Store(Usize.FromPtrUnchecked(value), order);

        /// <summary>
        ///     Sets a variable to a specified value and returns the original value, as an atomic operation.
        /// </summary>
        /// <param name="value">The value to store.</param>
        /// <returns>The original value.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T* Exchange(T* value) => (T*)_value.Exchange(Usize.FromPtrUnchecked(value));

        /// <summary>
        ///     Compares two values for equality and, if they are equal, replaces the first value, as an atomic operation.
        /// </summary>
        /// <param name="value">
        ///     The value that replaces the destination value if the comparison results in equality.
        /// </param>
        /// <param name="comparand">The value that is compared to the value at the destination.</param>
        /// <returns>The original value.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T* CompareExchange(T* value, T* comparand) => (T*)_value.CompareExchange(Usize.FromPtrUnchecked(value), Usize.FromPtrUnchecked(comparand));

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
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        public readonly override string ToString() => SR.Format("UnsafeAtomicPtr<{0}>", SR.GetTypeName(typeof(T)));
    }
}