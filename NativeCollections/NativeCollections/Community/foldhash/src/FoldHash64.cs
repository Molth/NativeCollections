#if NET5_0_OR_GREATER
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
#if NET6_0_OR_GREATER
using System.Runtime.Intrinsics.Arm;
#endif

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Hashes byte sequences using the fixed shared seeds of foldhash's quality variant.
    /// </summary>
    /// <remarks>
    ///     Adapted from <see href="https://github.com/orlp/foldhash">foldhash</see> by Orson Peters.
    ///     This C# adaptation uses reference-based loads and the project's wide multiplication helper.
    /// </remarks>
    internal static class FoldHash64
    {
        /// <summary>
        ///     The final quality-mixing seed used by foldhash's quality variant.
        /// </summary>
        private const ulong ARBITRARY0 = 0x243F6A8885A308D3UL;

        /// <summary>
        ///     The shared seed applied to the second word of each long-input pair.
        /// </summary>
        private const ulong ARBITRARY6 = 0xC0AC29B7C97C50DDUL;

        /// <summary>
        ///     The shared seed for short inputs and the second long accumulator.
        /// </summary>
        private const ulong ARBITRARY7 = 0x3F84D5B5B5470917UL;

        /// <summary>
        ///     The shared seed for the third accumulator.
        /// </summary>
        private const ulong ARBITRARY8 = 0x9216D5D98979FB1BUL;

        /// <summary>
        ///     The shared seed for the fourth accumulator.
        /// </summary>
        private const ulong ARBITRARY9 = 0xD1310BA698DFB5ACUL;

        /// <summary>
        ///     The shared seed for the fifth accumulator.
        /// </summary>
        private const ulong ARBITRARY10 = 0x2FFD72DBD01ADFB7UL;

        /// <summary>
        ///     The shared seed for the sixth accumulator.
        /// </summary>
        private const ulong ARBITRARY11 = 0xB8E1AFED6A267E96UL;

        /// <summary>
        ///     Gets whether the runtime can compute a full-width product with hardware intrinsics.
        /// </summary>
        public static bool IsHardwareAccelerated
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Bmi2.X64.IsSupported
#if NET6_0_OR_GREATER
                   || ArmBase.Arm64.IsSupported
#if NET11_0_OR_GREATER
                   || X86Base.X64.IsSupported
#endif
#endif
            ;
        }

        /// <summary>
        ///     Computes a seeded 64-bit hash over at most sixteen input bytes.
        /// </summary>
        /// <param name="bytes">The input bytes.</param>
        /// <param name="accumulator">The rotated caller-provided seed.</param>
        /// <returns>The folded short-input state.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ulong HashBytesShort(ReadOnlySpan<byte> bytes, ulong accumulator)
        {
            var length = bytes.Length;
            ref var input = ref MemoryMarshal.GetReference(bytes);

            var second = 0UL;
            if (length >= 8)
            {
                accumulator ^= Unsafe.ReadUnaligned<ulong>(ref input);
                second = Load(ref input, length.WrappingSub(8));
            }
            else if (length >= 4)
            {
                accumulator ^= U64.FromU32Unchecked(Unsafe.ReadUnaligned<uint>(ref input));
                ref var tail = ref Unsafe.AddByteOffset(ref input, Isize.FromI32Unchecked(length.WrappingSub(4)));
                second = U64.FromU32Unchecked(Unsafe.ReadUnaligned<uint>(ref tail));
            }
            else if (length != 0)
            {
                accumulator ^= U64.FromU8Unchecked(input);
                var middle = Unsafe.AddByteOffset(ref input, Isize.FromI32Unchecked(length >> 1));
                var last = Unsafe.AddByteOffset(ref input, Isize.FromI32Unchecked(length.WrappingSub(1)));
                second = (U64.FromU8Unchecked(last) << 8) | U64.FromU8Unchecked(middle);
            }

            return FoldedMultiply(accumulator, ARBITRARY7 ^ second);
        }

        /// <summary>
        ///     XOR-folds the high and low halves of an unsigned full-width product.
        /// </summary>
        /// <param name="left">The left operand.</param>
        /// <param name="right">The right operand.</param>
        /// <returns>The folded product.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ulong FoldedMultiply(ulong left, ulong right) => MathHelpers.BigMul(left, right, out var lower) ^ lower;

        /// <summary>
        ///     Reads a full native-endian word at the specified offset.
        /// </summary>
        /// <param name="input">The first byte of a readable range.</param>
        /// <param name="offset">The byte offset of a readable eight-byte word.</param>
        /// <returns>The decoded word.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ulong Load(ref byte input, int offset)
        {
            ref var word = ref Unsafe.AddByteOffset(ref input, Isize.FromI32Unchecked(offset));
            return Unsafe.ReadUnaligned<ulong>(ref word);
        }

        /// <summary>
        ///     Mixes two native-endian words into a long-input accumulator.
        /// </summary>
        /// <param name="input">The first byte of the input range.</param>
        /// <param name="leftOffset">The offset of the first readable word.</param>
        /// <param name="right">The base reference for the second readable word.</param>
        /// <param name="rightOffset">The offset of the second readable word.</param>
        /// <param name="accumulator">The current accumulator.</param>
        /// <returns>The updated accumulator.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ulong MixWords(ref byte input, int leftOffset, ref byte right, int rightOffset, ulong accumulator) => FoldedMultiply(Load(ref input, leftOffset) ^ accumulator, Load(ref right, rightOffset) ^ ARBITRARY6);

        /// <summary>
        ///     Hashes an input longer than sixteen bytes through independent accumulators.
        /// </summary>
        /// <param name="bytes">The input bytes.</param>
        /// <param name="accumulator">The rotated caller-provided seed.</param>
        /// <returns>The folded long-input state.</returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static ulong HashBytesLong(ReadOnlySpan<byte> bytes, ulong accumulator)
        {
            var length = bytes.Length;
            ref var input = ref MemoryMarshal.GetReference(bytes);

            var first = accumulator;
            var second = accumulator.WrappingAdd(ARBITRARY7);

            if (length > 128)
            {
                var third = accumulator.WrappingAdd(ARBITRARY8);
                var fourth = accumulator.WrappingAdd(ARBITRARY9);

                if (length > 256)
                {
                    var fifth = accumulator.WrappingAdd(ARBITRARY10);
                    var sixth = accumulator.WrappingAdd(ARBITRARY11);
                    while (length > 256)
                    {
                        first = MixWords(ref input, 0, ref input, 48, first);
                        second = MixWords(ref input, 8, ref input, 56, second);
                        third = MixWords(ref input, 16, ref input, 64, third);
                        fourth = MixWords(ref input, 24, ref input, 72, fourth);
                        fifth = MixWords(ref input, 32, ref input, 80, fifth);
                        sixth = MixWords(ref input, 40, ref input, 88, sixth);
                        input = ref Unsafe.AddByteOffset(ref input, Isize.FromI32Unchecked(96));
                        length = length.WrappingSub(96);
                    }

                    first ^= fifth;
                    second ^= sixth;
                }

                while (length > 128)
                {
                    first = MixWords(ref input, 0, ref input, 32, first);
                    second = MixWords(ref input, 8, ref input, 40, second);
                    third = MixWords(ref input, 16, ref input, 48, third);
                    fourth = MixWords(ref input, 24, ref input, 56, fourth);
                    input = ref Unsafe.AddByteOffset(ref input, Isize.FromI32Unchecked(64));
                    length = length.WrappingSub(64);
                }

                first ^= third;
                second ^= fourth;
            }

            ref var tail = ref Unsafe.AddByteOffset(ref input, Isize.FromI32Unchecked(length.WrappingSub(8)));
            first = MixWords(ref input, 0, ref tail, -8, first);
            second = MixWords(ref input, 8, ref tail, 0, second);
            if (length >= 32)
            {
                first = MixWords(ref input, 16, ref tail, -24, first);
                second = MixWords(ref input, 24, ref tail, -16, second);
                if (length >= 64)
                {
                    first = MixWords(ref input, 32, ref tail, -40, first);
                    second = MixWords(ref input, 40, ref tail, -32, second);
                    if (length >= 96)
                    {
                        first = MixWords(ref input, 48, ref tail, -56, first);
                        second = MixWords(ref input, 56, ref tail, -48, second);
                    }
                }
            }

            return first ^ second;
        }

        /// <summary>
        ///     Computes the foldhash quality variant for the specified bytes and seed.
        /// </summary>
        /// <param name="bytes">The bytes to hash.</param>
        /// <param name="seed">The caller-provided per-hasher seed.</param>
        /// <returns>The 64-bit quality hash value.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong HashToU64(ReadOnlySpan<byte> bytes, ulong seed)
        {
            var length = bytes.Length;
            var accumulator = BitOperationsHelpers.RotateRight(seed, length);
            var result = length <= 16 ? HashBytesShort(bytes, accumulator) : HashBytesLong(bytes, accumulator);
            return FoldedMultiply(result, ARBITRARY0);
        }
    }
}
#endif