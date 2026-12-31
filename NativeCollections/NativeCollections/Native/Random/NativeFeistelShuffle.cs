using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Represents a shuffled permutation of a contiguous range of ids.
    /// </summary>
    /// <remarks>
    ///     A six-round keyed Feistel permutation with cycle walking computes each id on demand.
    ///     Each index maps to a distinct id. The same count and seed reproduce the same permutation.
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    [NativeCollection(FromType.Community)]
    public readonly struct NativeFeistelShuffle : IIsCreated, IEquatable<NativeFeistelShuffle>
    {
        /// <summary>
        ///     The number of ids in the permutation.
        /// </summary>
        private readonly int _count;

        /// <summary>
        ///     The bit width of the Feistel domain.
        /// </summary>
        private readonly int _bits;

        /// <summary>
        ///     The permutation key.
        /// </summary>
        private readonly ulong _key;

        /// <summary>
        ///     Initializes a new instance of this class with the specified permutation state.
        /// </summary>
        /// <param name="count">The number of ids in the permutation.</param>
        /// <param name="bits">The bit width of the Feistel domain.</param>
        /// <param name="seed">The seed for the permutation.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private NativeFeistelShuffle(int count, int bits, ulong seed)
        {
            _count = count;
            _bits = bits;
            _key = seed;
        }

        /// <summary>
        ///     Creates a reproducible shuffle with the specified seed.
        /// </summary>
        /// <param name="count">The number of ids in the range [0..<paramref name="count" /> - 1].</param>
        /// <param name="seed">The seed for the permutation.</param>
        /// <returns>The initialized shuffle.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="count" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="count" /> is zero.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static NativeFeistelShuffle Create(int count, ulong seed)
        {
            ThrowHelpers.ThrowIfNegativeOrZero(count, ExceptionArgument.count);
            var bits = 32.WrappingSub(BitOperationsHelpers.LeadingZeroCount(U32.FromI32Unchecked(count.WrappingSub(1))));
            return new NativeFeistelShuffle(count, bits, seed);
        }

        /// <summary>
        ///     Gets a value that indicates whether this has been allocated or initialized.
        /// </summary>
        public bool IsCreated => _count != 0;

        /// <summary>
        ///     Gets the number of elements contained in this.
        /// </summary>
        public int Count => _count;

        /// <summary>
        ///     Gets the seed used as the permutation key.
        /// </summary>
        public ulong Key => _key;

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public bool Equals(NativeFeistelShuffle other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public override bool Equals(object? obj) => obj is NativeFeistelShuffle other && other.Equals(this);

        /// <summary>
        ///     Returns the hash code for this instance.
        /// </summary>
        /// <returns>The hash code for this instance.</returns>
        public override int GetHashCode() => NativeHashCode.GetHashCode(this);

        /// <summary>
        ///     Returns the string representation of this instance.
        /// </summary>
        /// <returns>The string representation of this instance.</returns>
        public override string ToString() => "NativeFeistelShuffle";

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(NativeFeistelShuffle left, NativeFeistelShuffle right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(NativeFeistelShuffle left, NativeFeistelShuffle right) => !left.Equals(right);

        /// <summary>
        ///     Gets the id at the specified index in the shuffled order.
        /// </summary>
        /// <param name="index">The zero-based index of the id to access.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is greater than or equal to <see cref="Count" />.
        /// </exception>
        public int this[int index]
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            get
            {
                var count = U32.FromI32Unchecked(_count);
                var value = U32.FromI32Unchecked(index);
                ThrowHelpers.ThrowIfGreaterThanOrEqual(value, count, ExceptionArgument.index);
                if (_count == 1)
                    return 0;

                var leftBits = _bits >> 1;
                var rightBits = _bits.WrappingSub(leftBits);
                var leftMask = (1U << leftBits).WrappingSub(1U);
                var rightMask = (1U << rightBits).WrappingSub(1U);
                while (true)
                {
                    var left = value >> rightBits;
                    var right = value & rightMask;
                    left ^= Round(right, 0) & leftMask;
                    right ^= Round(left, 1) & rightMask;
                    left ^= Round(right, 2) & leftMask;
                    right ^= Round(left, 3) & rightMask;
                    left ^= Round(right, 4) & leftMask;
                    right ^= Round(left, 5) & rightMask;
                    value = (left << rightBits) | right;

                    if (value < count)
                        return I32.FromU32Unchecked(value);
                }
            }
        }

        /// <summary>
        ///     Mixes a Feistel half with the permutation key and round number.
        /// </summary>
        /// <param name="value">The input half.</param>
        /// <param name="round">The round number.</param>
        /// <returns>The mixed bits used to update the other half.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private uint Round(uint value, int round)
        {
            var input = (U64.FromI32Unchecked(round) << 32) | U64.FromU32Unchecked(value);
            var random = UnsafeSplitMix64.Create(_key ^ input);
            return random.NextU32();
        }
    }
}