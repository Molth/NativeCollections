using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

#pragma warning disable CS9084 // Struct member returns 'this' or other instance members by reference.

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Represents a lock that is used to manage access to a resource,
    ///     allowing multiple threads for reading or exclusive access for writing.
    /// </summary>
    /// <remarks>
    ///     This lock does not verify thread ownership, and write acquisition is not
    ///     reentrant: calling <see cref="EnterWrite(int)" /> while the same thread already
    ///     holds a read or write lock waits forever, because the ticket it already holds
    ///     is not released.
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    [UnsafeCollection(FromType.None)]
    public unsafe struct UnsafeConcurrentReaderWriterLock : IEquatable<UnsafeConcurrentReaderWriterLock>
    {
        /// <summary>
        ///     Internal spin lock used to synchronize updates to the shared state.
        /// </summary>
        private UnsafeConcurrentSpinLock _spinLock;

        /// <summary>
        ///     Indicates whether the current holder has exclusive access.
        /// </summary>
        private bool _isWriter;

        /// <summary>
        ///     Number of completed writes. Readers wait for all writes issued before their ticket.
        /// </summary>
        private UnsafeAtomicU32 _readSequenceNumber;

        /// <summary>
        ///     Number of writes issued under the ticket lock.
        /// </summary>
        private uint _sequenceNumber;

        /// <summary>
        ///     Number of completed read and write tickets. A writer waits for its ticket number.
        /// </summary>
        private UnsafeAtomicU32 _nextSequenceNumber;

        /// <summary>
        ///     Resets this to the state of a newly created lock.
        /// </summary>
        public void Reset()
        {
            _spinLock.Reset();
            _isWriter = false;
            _readSequenceNumber = UnsafeAtomicU32.Create(0U);
            _sequenceNumber = 0U;
            _nextSequenceNumber = UnsafeAtomicU32.Create(0U);
        }

        /// <summary>
        ///     Enters the lock in read mode and returns a <see cref="NativeConcurrentReaderWriterLockScope" />.
        /// </summary>
        /// <returns>A scope that releases the lock when disposed.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [MustBePinned(SR.parameter_this)]
        public NativeConcurrentReaderWriterLockScope EnterReadScope() => EnterReadScope(-1);

        /// <summary>
        ///     Enters the lock in read mode and returns a <see cref="NativeConcurrentReaderWriterLockScope" />.
        /// </summary>
        /// <param name="sleep1Threshold">
        ///     A minimum spin count after which <code>Thread.Sleep(1)</code> may be
        ///     used. A value of -1 disables the use of <code>Thread.Sleep(1)</code>.
        /// </param>
        /// <returns>A scope that releases the lock when disposed.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="sleep1Threshold" /> is less than -1.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [MustBePinned(SR.parameter_this)]
        public NativeConcurrentReaderWriterLockScope EnterReadScope(int sleep1Threshold)
        {
            EnterRead(sleep1Threshold);
            return NativeConcurrentReaderWriterLockScope.From(UnsafeHelpers.AsPointer(ref this));
        }

        /// <summary>
        ///     Enters the lock in write mode and returns a <see cref="NativeConcurrentReaderWriterLockScope" />.
        /// </summary>
        /// <returns>A scope that releases the lock when disposed.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [MustBePinned(SR.parameter_this)]
        public NativeConcurrentReaderWriterLockScope EnterWriteScope() => EnterWriteScope(-1);

        /// <summary>
        ///     Enters the lock in write mode and returns a <see cref="NativeConcurrentReaderWriterLockScope" />.
        /// </summary>
        /// <param name="sleep1Threshold">
        ///     A minimum spin count after which <code>Thread.Sleep(1)</code> may be
        ///     used. A value of -1 disables the use of <code>Thread.Sleep(1)</code>.
        /// </param>
        /// <returns>A scope that releases the lock when disposed.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="sleep1Threshold" /> is less than -1.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [MustBePinned(SR.parameter_this)]
        public NativeConcurrentReaderWriterLockScope EnterWriteScope(int sleep1Threshold)
        {
            EnterWrite(sleep1Threshold);
            return NativeConcurrentReaderWriterLockScope.From(UnsafeHelpers.AsPointer(ref this));
        }

        /// <summary>
        ///     Enters the lock in read mode and returns a <see cref="NativeConcurrentReaderWriterLockRefScope" />.
        /// </summary>
        /// <returns>A scope that releases the lock when disposed.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public NativeConcurrentReaderWriterLockRefScope EnterReadRefScope() => EnterReadRefScope(-1);

        /// <summary>
        ///     Enters the lock in read mode and returns a <see cref="NativeConcurrentReaderWriterLockRefScope" />.
        /// </summary>
        /// <param name="sleep1Threshold">
        ///     A minimum spin count after which <code>Thread.Sleep(1)</code> may be
        ///     used. A value of -1 disables the use of <code>Thread.Sleep(1)</code>.
        /// </param>
        /// <returns>A scope that releases the lock when disposed.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="sleep1Threshold" /> is less than -1.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public NativeConcurrentReaderWriterLockRefScope EnterReadRefScope(int sleep1Threshold)
        {
            EnterRead(sleep1Threshold);
            return NativeConcurrentReaderWriterLockRefScope.From(NativeRef<UnsafeConcurrentReaderWriterLock>.From(ref this));
        }

        /// <summary>
        ///     Enters the lock in write mode and returns a <see cref="NativeConcurrentReaderWriterLockRefScope" />.
        /// </summary>
        /// <returns>A scope that releases the lock when disposed.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public NativeConcurrentReaderWriterLockRefScope EnterWriteRefScope() => EnterWriteRefScope(-1);

        /// <summary>
        ///     Enters the lock in write mode and returns a <see cref="NativeConcurrentReaderWriterLockRefScope" />.
        /// </summary>
        /// <param name="sleep1Threshold">
        ///     A minimum spin count after which <code>Thread.Sleep(1)</code> may be
        ///     used. A value of -1 disables the use of <code>Thread.Sleep(1)</code>.
        /// </param>
        /// <returns>A scope that releases the lock when disposed.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="sleep1Threshold" /> is less than -1.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public NativeConcurrentReaderWriterLockRefScope EnterWriteRefScope(int sleep1Threshold)
        {
            EnterWrite(sleep1Threshold);
            return NativeConcurrentReaderWriterLockRefScope.From(NativeRef<UnsafeConcurrentReaderWriterLock>.From(ref this));
        }

        /// <summary>
        ///     Enters the lock in read mode.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void EnterRead() => EnterRead(-1);

        /// <summary>
        ///     Enters the lock in read mode.
        /// </summary>
        /// <param name="sleep1Threshold">
        ///     A minimum spin count after which <code>Thread.Sleep(1)</code> may be
        ///     used. A value of -1 disables the use of <code>Thread.Sleep(1)</code>.
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="sleep1Threshold" /> is less than -1.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void EnterRead(int sleep1Threshold)
        {
            ThrowHelpers.ThrowIfLessThan(sleep1Threshold, -1, ExceptionArgument.sleep1Threshold);
            _spinLock.Enter();
            var writes = _sequenceNumber;
            _spinLock.Exit();
            UnsafeSpinWait spinWait = default;
            while (_readSequenceNumber.Load(Ordering.Acquire) != writes)
                spinWait.SpinOnce(sleep1Threshold);
        }

        /// <summary>
        ///     Enters the lock in write mode.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void EnterWrite() => EnterWrite(-1);

        /// <summary>
        ///     Enters the lock in write mode.
        /// </summary>
        /// <param name="sleep1Threshold">
        ///     A minimum spin count after which <code>Thread.Sleep(1)</code> may be
        ///     used. A value of -1 disables the use of <code>Thread.Sleep(1)</code>.
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="sleep1Threshold" /> is less than -1.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void EnterWrite(int sleep1Threshold)
        {
            ThrowHelpers.ThrowIfLessThan(sleep1Threshold, -1, ExceptionArgument.sleep1Threshold);
            var sequenceNumber = _spinLock.Acquire();
            _spinLock.Wait(sequenceNumber);
            _sequenceNumber = _sequenceNumber.WrappingAdd(1U);
            _spinLock.Exit();
            UnsafeSpinWait spinWait = default;
            while (U32.FromI32Unchecked(sequenceNumber) != _nextSequenceNumber.Load(Ordering.Acquire))
                spinWait.SpinOnce(sleep1Threshold);

            _isWriter = true;
        }

        /// <summary>
        ///     Exits the lock.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Exit()
        {
            if (_isWriter)
            {
                _isWriter = false;
                _readSequenceNumber.Store(_readSequenceNumber.Load(Ordering.Relaxed).WrappingAdd(1U), Ordering.Release);
            }

            _nextSequenceNumber.Add(1U);
        }

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public readonly bool Equals(UnsafeConcurrentReaderWriterLock other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public readonly override bool Equals(object? obj) => obj is UnsafeConcurrentReaderWriterLock other && other.Equals(this);

        /// <summary>
        ///     Returns the hash code for this instance.
        /// </summary>
        /// <returns>The hash code for this instance.</returns>
        public readonly override int GetHashCode() => NativeHashCode.GetHashCode(this);

        /// <summary>
        ///     Returns the string representation of this instance.
        /// </summary>
        /// <returns>The string representation of this instance.</returns>
        public readonly override string ToString() => "UnsafeConcurrentReaderWriterLock";

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(UnsafeConcurrentReaderWriterLock left, UnsafeConcurrentReaderWriterLock right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(UnsafeConcurrentReaderWriterLock left, UnsafeConcurrentReaderWriterLock right) => !left.Equals(right);
    }
}