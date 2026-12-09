using System;
using System.Runtime.CompilerServices;

// ReSharper disable ALL

namespace NativeCollections
{
    internal static partial class XxHash32
    {
        /// <summary>
        ///     Processes the remaining bytes and applies the final xxHash32 avalanche mix.
        /// </summary>
        /// <param name="input">The current hash accumulator.</param>
        /// <param name="data">The input bytes being hashed.</param>
        /// <param name="cursor">The zero-based position of the first remaining byte.</param>
        /// <returns>The finalized hash value.</returns>
        private static uint Finalize(uint input, ReadOnlySpan<byte> data, int cursor)
        {
            var len = data.Length.WrappingSub(cursor);

            while (len >= 4)
            {
                input = input.WrappingAdd(BinaryPrimitivesHelpers.ReadU32LittleEndian(data, cursor).WrappingMul(PRIME_3));
                cursor = cursor.WrappingAdd(Unsafe.SizeOf<uint>());
                len = len.WrappingSub(Unsafe.SizeOf<uint>());
                input = BitOperationsHelpers.RotateLeft(input, 17).WrappingMul(PRIME_4);
            }

            while (len > 0)
            {
                input = input.WrappingAdd(U32.FromU8Unchecked(data[cursor]).WrappingMul(PRIME_5));
                cursor = cursor.WrappingAdd(Unsafe.SizeOf<byte>());
                len = len.WrappingSub(Unsafe.SizeOf<byte>());
                input = BitOperationsHelpers.RotateLeft(input, 11).WrappingMul(PRIME_1);
            }

            return Avalanche(input);
        }

        /// <summary>
        ///     Computes the xxHash32 value for the specified input and seed.
        /// </summary>
        /// <param name="input">The input bytes to hash.</param>
        /// <param name="seed">The seed used to initialize the hash.</param>
        /// <returns>The computed 32-bit hash value.</returns>
        public static uint HashToU32(ReadOnlySpan<byte> input, uint seed)
        {
            var result = U32.FromI32Unchecked(input.Length);
            var cursor = 0;

            if (input.Length >= CHUNK_SIZE)
            {
                var v1 = seed.WrappingAdd(PRIME_1).WrappingAdd(PRIME_2);
                var v2 = seed.WrappingAdd(PRIME_2);
                var v3 = seed;
                var v4 = seed.WrappingSub(PRIME_1);

                while (true)
                {
                    v1 = Round(v1, BinaryPrimitivesHelpers.ReadU32LittleEndian(input, cursor));
                    cursor = cursor.WrappingAdd(Unsafe.SizeOf<uint>());
                    v2 = Round(v2, BinaryPrimitivesHelpers.ReadU32LittleEndian(input, cursor));
                    cursor = cursor.WrappingAdd(Unsafe.SizeOf<uint>());
                    v3 = Round(v3, BinaryPrimitivesHelpers.ReadU32LittleEndian(input, cursor));
                    cursor = cursor.WrappingAdd(Unsafe.SizeOf<uint>());
                    v4 = Round(v4, BinaryPrimitivesHelpers.ReadU32LittleEndian(input, cursor));
                    cursor = cursor.WrappingAdd(Unsafe.SizeOf<uint>());

                    if (input.Length.WrappingSub(cursor) < CHUNK_SIZE)
                        break;
                }

                result = result.WrappingAdd(BitOperationsHelpers.RotateLeft(v1, 1).WrappingAdd(BitOperationsHelpers.RotateLeft(v2, 7).WrappingAdd(BitOperationsHelpers.RotateLeft(v3, 12).WrappingAdd(BitOperationsHelpers.RotateLeft(v4, 18)))));
            }
            else
            {
                result = result.WrappingAdd(seed.WrappingAdd(PRIME_5));
            }

            return Finalize(result, input, cursor);
        }
    }
}