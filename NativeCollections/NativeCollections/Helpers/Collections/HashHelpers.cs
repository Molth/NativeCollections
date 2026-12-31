using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Provides helper methods for prime number calculations and hash table capacity management.
    /// </summary>
    internal static class HashHelpers
    {
        /// <summary>
        ///     This is the maximum prime smaller than Array.MaxLength.
        /// </summary>
        private const int MAX_PRIME_ARRAY_LENGTH = 2147483587;

        /// <summary>
        ///     A prime constant used to ensure hash table sizes are prime and relatively prime to the hash function.
        /// </summary>
        private const int HASH_PRIME = 101;

        /// <summary>
        ///     A lookup table containing 24 index offsets followed by 72 prime numbers.
        /// </summary>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when memory allocation fails in the .NET Standard 2.1, .NET 5, or .NET 6 builds.
        /// </exception>
        /// <remarks>
        ///     The first 24 values are offsets into the following precomputed prime list, which contains 72 values used
        ///     for hash table sizing.
        /// </remarks>
        private static ReadOnlySpan<int> LookupTable => new int[96]
        {
            0, 0, 1, 2, 3, 6, 9, 12, 16, 19, 23, 27, 31, 34, 38, 42, 46, 50, 53, 57, 61, 65, 69, 0,
            3, 7, 11, 17, 23, 29, 37, 47, 59, 71, 89, 107, 131, 163, 197, 239, 293, 353, 431, 521, 631, 761, 919,
            1103, 1327, 1597, 1931, 2333, 2801, 3371, 4049, 4861, 5839, 7013, 8419, 10103, 12143, 14591,
            17519, 21023, 25229, 30293, 36353, 43627, 52361, 62851, 75431, 90523, 108631, 130363, 156437,
            187751, 225307, 270371, 324449, 389357, 467237, 560689, 672827, 807403, 968897, 1162687, 1395263,
            1674319, 2009191, 2411033, 2893249, 3471899, 4166287, 4999559, 5999471, 7199369
        };

        /// <summary>
        ///     Gets the precomputed prime numbers used for hash table sizes.
        /// </summary>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when memory allocation fails in the .NET Standard 2.1, .NET 5, or .NET 6 builds.
        /// </exception>
        /// <remarks>
        ///     Returns the 72 precomputed prime capacities, excluding the lookup offsets.
        /// </remarks>
        public static ReadOnlySpan<int> Primes => LookupTable.Slice(24);

        /// <summary>
        ///     Determines whether the specified integer is a prime number.
        /// </summary>
        /// <param name="candidate">The integer to test for primality.</param>
        /// <returns>
        ///     <see langword="true" /> if <paramref name="candidate" /> is prime; otherwise, <see langword="false" />.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsPrime(int candidate)
        {
            if ((candidate & 1) != 0)
            {
                var limit = I32.FromF64Unchecked(Math.Sqrt(F64.FromI32Unchecked(candidate)));
                for (var divisor = 3; divisor <= limit; divisor = divisor.WrappingAdd(2))
                {
                    if (candidate % divisor == 0)
                        return false;
                }

                return true;
            }

            return candidate == 2;
        }

        /// <summary>
        ///     Selects a hash table capacity at least as large as the specified minimum.
        /// </summary>
        /// <param name="min">The minimum value that the returned prime must be at least.</param>
        /// <returns>
        ///     A prime at least as large as <paramref name="min" />, or <paramref name="min" />
        ///     itself if the search reaches <see cref="int.MaxValue" /> without finding a suitable prime.
        /// </returns>
        /// <exception cref="InvalidOperationException">Thrown when <paramref name="min" /> is negative.</exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when <paramref name="min" /> is between zero and 7,199,369, inclusive, and memory allocation
        ///     fails in the .NET Standard 2.1, .NET 5, or .NET 6 builds.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetPrime(int min)
        {
            ThrowHelpers.ThrowIfHashtableCapacityOverflow(min);
            if (min <= 7199369)
            {
                ref var local1 = ref MemoryMarshal.GetReference(LookupTable);
                var num = Unsafe.Add(ref local1, Isize.FromI32Unchecked(BitOperationsHelpers.Log2(U32.FromI32Unchecked(min))));
                ref var local2 = ref Unsafe.Add(ref local1, Isize.FromI32Unchecked(24));
                for (var elementOffset = num; elementOffset < 72; elementOffset = elementOffset.WrappingAdd(1))
                {
                    var prime = Unsafe.Add(ref local2, Isize.FromI32Unchecked(elementOffset));
                    if (prime >= min)
                        return prime;
                }
            }

            for (var i = min | 1; i < int.MaxValue; i = i.WrappingAdd(2))
            {
                if (IsPrime(i) && i.WrappingSub(1) % HASH_PRIME != 0)
                    return i;
            }

            return min;
        }

        /// <summary>
        ///     Returns size of hashtable to grow to.
        /// </summary>
        /// <param name="oldSize">The current hash table size.</param>
        /// <returns>The hash table size to use after expansion.</returns>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when <paramref name="oldSize" /> is between zero and 3,599,684, inclusive, and memory allocation
        ///     fails in the .NET Standard 2.1, .NET 5, or .NET 6 builds.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        ///     Thrown when <paramref name="oldSize" /> is greater than or equal to <see cref="MAX_PRIME_ARRAY_LENGTH" />.
        /// </exception>
        /// <remarks>
        ///     Doubles the current size and returns a prime at least as large as the result. When the
        ///     doubled size exceeds <see cref="MAX_PRIME_ARRAY_LENGTH" /> and the old size is still below that
        ///     limit, <see cref="MAX_PRIME_ARRAY_LENGTH" /> is returned instead. The doubled size is compared
        ///     as an unsigned value so that a wrapped negative size is also detected as exceeding the
        ///     limit.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int ExpandPrime(int oldSize)
        {
            var newSize = 2.WrappingMul(oldSize);
            return U32.FromI32Unchecked(newSize) > U32.FromI32Unchecked(MAX_PRIME_ARRAY_LENGTH) && MAX_PRIME_ARRAY_LENGTH > oldSize ? MAX_PRIME_ARRAY_LENGTH : GetPrime(newSize);
        }

        /// <summary>
        ///     Provides a mod operation.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public readonly struct FastModImpl
        {
            /// <summary>
            ///     Pre-computed multiplier for use on 64-bit performing faster modulo operations.
            /// </summary>
            private readonly ulong _fastModMultiplier;

            /// <summary>
            ///     Initializes a new instance of this class with the specified multiplier.
            /// </summary>
            /// <param name="fastModMultiplier">The pre-computed multiplier used for fast modulo operations.</param>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private FastModImpl(ulong fastModMultiplier) => _fastModMultiplier = fastModMultiplier;

            /// <summary>
            ///     Creates a fast modulo helper for the specified divisor.
            /// </summary>
            /// <param name="divisor">The divisor for which to precompute a fast-modulo multiplier.</param>
            /// <returns>A helper initialized for <paramref name="divisor" />.</returns>
            /// <exception cref="DivideByZeroException">
            ///     Thrown on 64-bit processes when <paramref name="divisor" /> is zero.
            /// </exception>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static FastModImpl Create(uint divisor) => new(Environment.Is64BitProcess ? GetFastModMultiplier(divisor) : 0UL);

            /// <summary>
            ///     Performs a mod operation.
            /// </summary>
            /// <param name="value">The value for which to calculate the remainder.</param>
            /// <param name="divisor">The divisor used to calculate the remainder.</param>
            /// <returns>The remainder of <paramref name="value" /> divided by <paramref name="divisor" />.</returns>
            /// <exception cref="DivideByZeroException">
            ///     Thrown on 32-bit processes when <paramref name="divisor" /> is zero.
            /// </exception>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public uint GetRemainder(uint value, uint divisor) => Environment.Is64BitProcess ? FastMod(value, divisor, _fastModMultiplier) : value % divisor;

            /// <summary>
            ///     Returns approximate reciprocal of the divisor: ceil(2**64 / divisor).
            /// </summary>
            /// <param name="divisor">The divisor for which to compute the reciprocal.</param>
            /// <returns>The approximate reciprocal of <paramref name="divisor" />.</returns>
            /// <exception cref="DivideByZeroException">
            ///     Thrown when <paramref name="divisor" /> is zero.
            /// </exception>
            /// <remarks>This should only be used on 64-bit.</remarks>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static ulong GetFastModMultiplier(uint divisor) => (ulong.MaxValue / U64.FromU32Unchecked(divisor)).WrappingAdd(1UL);

            /// <summary>
            ///     Performs a mod operation using the multiplier pre-computed with <see cref="GetFastModMultiplier" />.
            /// </summary>
            /// <param name="value">The value to reduce.</param>
            /// <param name="divisor">The divisor used for the mod operation.</param>
            /// <param name="multiplier">The multiplier pre-computed by <see cref="GetFastModMultiplier" />.</param>
            /// <returns>The remainder of <paramref name="value" /> divided by <paramref name="divisor" />.</returns>
            /// <remarks>This should only be used on 64-bit.</remarks>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static uint FastMod(uint value, uint divisor, ulong multiplier) => U32.FromU64Unchecked((multiplier.WrappingMul(U64.FromU32Unchecked(value)) >> 32).WrappingAdd(1UL).WrappingMul(U64.FromU32Unchecked(divisor)) >> 32);
        }
    }
}