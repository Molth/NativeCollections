using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

#pragma warning disable CS9084 // Struct member returns 'this' or other instance members by reference.

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Represents a lock that uses an atomic sequence number to manage exclusive access to a resource.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    [UnsafeCollection(FromType.None)]
    public unsafe struct UnsafeConcurrentSpinLock : IEquatable<UnsafeConcurrentSpinLock>
    {
        /// <summary>
        ///     The ticket number that the next call to <see cref="Acquire" /> will issue.
        /// </summary>
        private UnsafeAtomicI32 _sequenceNumber;

        /// <summary>
        ///     The ticket number currently being served. The lock is free
        ///     when this equals <see cref="_sequenceNumber" />.
        /// </summary>
        private UnsafeAtomicI32 _nextSequenceNumber;

        /// <summary>
        ///     Gets the ticket number that the next call to <see cref="Acquire" /> will issue.
        /// </summary>
        public readonly int SequenceNumber => Unsafe.AsRef(in _sequenceNumber).Load(Ordering.Acquire);

        /// <summary>
        ///     Gets the ticket number currently being served. Releasing the lock advances this number.
        /// </summary>
        public readonly int NextSequenceNumber => Unsafe.AsRef(in _nextSequenceNumber).Load(Ordering.Acquire);

        /// <summary>
        ///     Resets this to the state of a newly created lock.
        /// </summary>
        public void Reset()
        {
            _sequenceNumber.Store(0, Ordering.Release);
            _nextSequenceNumber.Store(0, Ordering.Release);
        }

        /// <summary>
        ///     Enters the lock and returns a <see cref="NativeConcurrentSpinLockScope" />.
        /// </summary>
        /// <returns>A scope that holds the lock until it is disposed.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [MustBePinned(SR.parameter_this)]
        public NativeConcurrentSpinLockScope EnterScope() => EnterScope(-1);

        /// <summary>
        ///     Enters the lock and returns a <see cref="NativeConcurrentSpinLockScope" />.
        /// </summary>
        /// <param name="sleep1Threshold">
        ///     A minimum spin count after which <code>Thread.Sleep(1)</code> may be
        ///     used. A value of -1 disables the use of <code>Thread.Sleep(1)</code>.
        /// </param>
        /// <returns>A scope that holds the lock until it is disposed.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="sleep1Threshold" /> is less than -1.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [MustBePinned(SR.parameter_this)]
        public NativeConcurrentSpinLockScope EnterScope(int sleep1Threshold)
        {
            Enter(sleep1Threshold);
            return NativeConcurrentSpinLockScope.From(UnsafeHelpers.AsPointer(ref this));
        }

        /// <summary>
        ///     Enters the lock and returns a <see cref="NativeConcurrentSpinLockRefScope" />.
        /// </summary>
        /// <returns>A reference scope that holds the lock until it is disposed.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public NativeConcurrentSpinLockRefScope EnterRefScope() => EnterRefScope(-1);

        /// <summary>
        ///     Enters the lock and returns a <see cref="NativeConcurrentSpinLockRefScope" />.
        /// </summary>
        /// <param name="sleep1Threshold">
        ///     A minimum spin count after which <code>Thread.Sleep(1)</code> may be
        ///     used. A value of -1 disables the use of <code>Thread.Sleep(1)</code>.
        /// </param>
        /// <returns>A reference scope that holds the lock until it is disposed.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="sleep1Threshold" /> is less than -1.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public NativeConcurrentSpinLockRefScope EnterRefScope(int sleep1Threshold)
        {
            Enter(sleep1Threshold);
            return NativeConcurrentSpinLockRefScope.From(NativeRef<UnsafeConcurrentSpinLock>.From(ref this));
        }

        /// <summary>
        ///     Atomically acquires the current sequence number.
        /// </summary>
        /// <returns>The current sequence number at the time of acquisition.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int Acquire() => _sequenceNumber.Add(1).WrappingSub(1);

        /// <summary>
        ///     Spins until the lock's released sequence number reaches the specified value.
        /// </summary>
        /// <param name="sequenceNumber">The sequence number obtained from <see cref="Acquire" />.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly void Wait(int sequenceNumber) => Wait(sequenceNumber, -1);

        /// <summary>
        ///     Spins until the lock's released sequence number reaches
        ///     the specified value, with configurable sleep behavior.
        /// </summary>
        /// <param name="sequenceNumber">The sequence number obtained from <see cref="Acquire" />.</param>
        /// <param name="sleep1Threshold">
        ///     A minimum spin count after which <code>Thread.Sleep(1)</code> may be
        ///     used. A value of -1 disables the use of <code>Thread.Sleep(1)</code>.
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="sleep1Threshold" /> is less than -1.
        /// </exception>
        /// <remarks>
        ///     The threshold is validated before the first spin, so an invalid argument
        ///     never starts spinning. A ticket already obtained from <see cref="Acquire" />
        ///     is not released automatically, however, and must still be exited.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly void Wait(int sequenceNumber, int sleep1Threshold)
        {
            ThrowHelpers.ThrowIfLessThan(sleep1Threshold, -1, ExceptionArgument.sleep1Threshold);
            UnsafeSpinWait spinWait = default;
            while (sequenceNumber != NextSequenceNumber)
                spinWait.SpinOnce(sleep1Threshold);
        }

        /// <summary>
        ///     Enters the lock.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Enter() => Enter(-1);

        /// <summary>
        ///     Enters the lock.
        /// </summary>
        /// <param name="sleep1Threshold">
        ///     A minimum spin count after which <code>Thread.Sleep(1)</code> may be
        ///     used. A value of -1 disables the use of <code>Thread.Sleep(1)</code>.
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="sleep1Threshold" /> is less than -1.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Enter(int sleep1Threshold)
        {
            ThrowHelpers.ThrowIfLessThan(sleep1Threshold, -1, ExceptionArgument.sleep1Threshold);
            Wait(Acquire(), sleep1Threshold);
        }

        /// <summary>
        ///     Exits the lock.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Exit() => _nextSequenceNumber.Add(1);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public readonly bool Equals(UnsafeConcurrentSpinLock other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public readonly override bool Equals(object? obj) => obj is UnsafeConcurrentSpinLock other && other.Equals(this);

        /// <summary>
        ///     Returns the hash code for this instance.
        /// </summary>
        /// <returns>The hash code for this instance.</returns>
        public readonly override int GetHashCode() => NativeHashCode.GetHashCode(this);

        /// <summary>
        ///     Returns the string representation of this instance.
        /// </summary>
        /// <returns>The string representation of this instance.</returns>
        public readonly override string ToString() => "UnsafeConcurrentSpinLock";

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(UnsafeConcurrentSpinLock left, UnsafeConcurrentSpinLock right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(UnsafeConcurrentSpinLock left, UnsafeConcurrentSpinLock right) => !left.Equals(right);
    }
}