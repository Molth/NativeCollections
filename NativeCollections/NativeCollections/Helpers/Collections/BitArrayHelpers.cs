using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

#if !NET5_0_OR_GREATER
using System.Numerics;
#else
using System.Runtime.Intrinsics;
#if !NET7_0_OR_GREATER
using System.Runtime.Intrinsics.Arm;
using System.Runtime.Intrinsics.X86;
#endif
#endif

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Provides helper methods for bit array operations.
    /// </summary>
    internal static class BitArrayHelpers
    {
        /// <summary>
        ///     Applies bitwise AND to the specified words and stores the result in the destination.
        /// </summary>
        /// <param name="destination">The span of 32-bit words that receives the result.</param>
        /// <param name="source">The span of 32-bit words to combine with the destination.</param>
        /// <param name="count">The number of words to process, starting at index <c>0</c>.</param>
        /// <remarks>
        ///     Counts up to seven use span indexers. For larger counts, the caller must supply
        ///     at least <paramref name="count" /> words in both spans.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void And(Span<int> destination, Span<int> source, uint count)
        {
            switch (count)
            {
                case 7U:
                    destination[6] &= source[6];
                    goto case 6U;

                case 6U:
                    destination[5] &= source[5];
                    goto case 5U;

                case 5U:
                    destination[4] &= source[4];
                    goto case 4U;

                case 4U:
                    destination[3] &= source[3];
                    goto case 3U;

                case 3U:
                    destination[2] &= source[2];
                    goto case 2U;

                case 2U:
                    destination[1] &= source[1];
                    goto case 1U;

                case 1U:
                    destination[0] &= source[0];
                    return;

                case 0U:
                    return;
            }

            Apply<AndOperation>(ref MemoryMarshal.GetReference(destination), ref MemoryMarshal.GetReference(source), count);
        }

        /// <summary>
        ///     Applies bitwise OR to the specified words and stores the result in the destination.
        /// </summary>
        /// <param name="destination">The span of 32-bit words that receives the result.</param>
        /// <param name="source">The span of 32-bit words to combine with the destination.</param>
        /// <param name="count">The number of words to process, starting at index <c>0</c>.</param>
        /// <remarks>
        ///     Counts up to seven use span indexers. For larger counts, the caller must supply
        ///     at least <paramref name="count" /> words in both spans.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void Or(Span<int> destination, Span<int> source, uint count)
        {
            switch (count)
            {
                case 7U:
                    destination[6] |= source[6];
                    goto case 6U;

                case 6U:
                    destination[5] |= source[5];
                    goto case 5U;

                case 5U:
                    destination[4] |= source[4];
                    goto case 4U;

                case 4U:
                    destination[3] |= source[3];
                    goto case 3U;

                case 3U:
                    destination[2] |= source[2];
                    goto case 2U;

                case 2U:
                    destination[1] |= source[1];
                    goto case 1U;

                case 1U:
                    destination[0] |= source[0];
                    return;

                case 0U:
                    return;
            }

            Apply<OrOperation>(ref MemoryMarshal.GetReference(destination), ref MemoryMarshal.GetReference(source), count);
        }

        /// <summary>
        ///     Applies bitwise XOR to the specified words and stores the result in the destination.
        /// </summary>
        /// <param name="destination">The span of 32-bit words that receives the result.</param>
        /// <param name="source">The span of 32-bit words to combine with the destination.</param>
        /// <param name="count">The number of words to process, starting at index <c>0</c>.</param>
        /// <remarks>
        ///     Counts up to seven use span indexers. For larger counts, the caller must supply
        ///     at least <paramref name="count" /> words in both spans.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void Xor(Span<int> destination, Span<int> source, uint count)
        {
            switch (count)
            {
                case 7U:
                    destination[6] ^= source[6];
                    goto case 6U;

                case 6U:
                    destination[5] ^= source[5];
                    goto case 5U;

                case 5U:
                    destination[4] ^= source[4];
                    goto case 4U;

                case 4U:
                    destination[3] ^= source[3];
                    goto case 3U;

                case 3U:
                    destination[2] ^= source[2];
                    goto case 2U;

                case 2U:
                    destination[1] ^= source[1];
                    goto case 1U;

                case 1U:
                    destination[0] ^= source[0];
                    return;

                case 0U:
                    return;
            }

            Apply<XorOperation>(ref MemoryMarshal.GetReference(destination), ref MemoryMarshal.GetReference(source), count);
        }

        /// <summary>
        ///     Inverts the specified 32-bit words in place.
        /// </summary>
        /// <param name="destination">The span of 32-bit words that receives the result.</param>
        /// <param name="count">The number of words to process, starting at index <c>0</c>.</param>
        /// <remarks>
        ///     Counts up to seven use span indexers. For larger counts, the caller must supply
        ///     at least <paramref name="count" /> words in the span.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void Not(Span<int> destination, uint count)
        {
            switch (count)
            {
                case 7U:
                    destination[6] = ~destination[6];
                    goto case 6U;

                case 6U:
                    destination[5] = ~destination[5];
                    goto case 5U;

                case 5U:
                    destination[4] = ~destination[4];
                    goto case 4U;

                case 4U:
                    destination[3] = ~destination[3];
                    goto case 3U;

                case 3U:
                    destination[2] = ~destination[2];
                    goto case 2U;

                case 2U:
                    destination[1] = ~destination[1];
                    goto case 1U;

                case 1U:
                    destination[0] = ~destination[0];
                    return;

                case 0U:
                    return;
            }

            ref var words = ref MemoryMarshal.GetReference(destination);
            Apply<NotOperation>(ref words, ref words, count);
        }

        /// <summary>
        ///     Applies an operation to the requested words in the destination.
        /// </summary>
        /// <param name="left">The first destination word.</param>
        /// <param name="right">The first source word, or the destination word when the source is not read.</param>
        /// <param name="count">The number of words to update.</param>
        /// <typeparam name="TOperation">The bitwise operation to apply.</typeparam>
        /// <remarks>
        ///     <typeparamref name="TOperation" /> must be one of <see cref="AndOperation" />, <see cref="OrOperation" />,
        ///     <see cref="XorOperation" />, or <see cref="NotOperation" />.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void Apply<TOperation>(ref int left, ref int right, uint count) where TOperation : unmanaged
        {
#if NET5_0_OR_GREATER
            var offset = 0U;

#if NET8_0_OR_GREATER
            if (Vector512.IsHardwareAccelerated && count >= U32.FromI32Unchecked(Vector512<int>.Count))
            {
                var width = U32.FromI32Unchecked(Vector512<int>.Count);
                var end = count & ~width.WrappingSub(1U);
                while (true)
                {
                    ApplyVector512<TOperation>(ref left, ref right, offset);
                    offset = offset.WrappingAdd(width);

                    if (offset == end)
                        break;
                }
            }
            else
#endif
            if (IsHardwareAccelerated256 && (Environment.Is64BitProcess || count >= U32.FromI32Unchecked(Vector256<int>.Count)))
            {
                var width = U32.FromI32Unchecked(Vector256<int>.Count);
                if (Environment.Is64BitProcess)
                {
                    var end = count & ~width.WrappingSub(1U);
                    while (true)
                    {
                        ApplyVector256<TOperation>(ref left, ref right, offset);
                        offset = offset.WrappingAdd(width);

                        if (offset == end)
                            break;
                    }
                }
                else
                {
                    var limit = count.WrappingSub(width.WrappingSub(1U));
                    for (; offset < limit; offset = offset.WrappingAdd(width))
                        ApplyVector256<TOperation>(ref left, ref right, offset);
                }
            }
            else if (IsHardwareAccelerated128 && count >= U32.FromI32Unchecked(Vector128<int>.Count))
            {
                var width = U32.FromI32Unchecked(Vector128<int>.Count);
                var limit = count.WrappingSub(width.WrappingSub(1U));
                for (; offset < limit; offset = offset.WrappingAdd(width))
                    ApplyVector128<TOperation>(ref left, ref right, offset);
            }
            else
            {
                ApplyScalar<TOperation>(ref left, ref right, count);
                return;
            }

            ApplyRemainingWords<TOperation>(ref left, ref right, offset, count);
#else
            if (count >= 64U && Vector.IsHardwareAccelerated && (typeof(TOperation) == typeof(NotOperation) || Usize.FromIsizeUnchecked(Unsafe.ByteOffset(ref right, ref left).WrappingSub(Isize.FromI32Unchecked(1))) >= Usize.FromI32Unchecked(Vector<byte>.Count.WrappingSub(1))))
            {
                ApplyPortableVectors<TOperation>(ref left, ref right, count);
                return;
            }

            ApplyScalar<TOperation>(ref left, ref right, count);
#endif
        }

#if !NET5_0_OR_GREATER
        /// <summary>
        ///     Applies the operation using the runtime's accelerated vector width.
        /// </summary>
        /// <param name="left">The first destination word.</param>
        /// <param name="right">The first source word, ignored by the NOT operation.</param>
        /// <param name="count">The number of words to update.</param>
        /// <typeparam name="TOperation">The bitwise operation to apply.</typeparam>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ApplyPortableVectors<TOperation>(ref int left, ref int right, uint count) where TOperation : unmanaged
        {
            var width = U32.FromI32Unchecked(Vector<int>.Count);
            var limit = count.WrappingSub(width.WrappingSub(1U));
            var offset = 0U;
            for (; offset < limit; offset = offset.WrappingAdd(width))
            {
                var index = Isize.FromU32Unchecked(offset);
                ref var target = ref Unsafe.As<int, byte>(ref Unsafe.Add(ref left, index));
                var value = Unsafe.ReadUnaligned<Vector<int>>(ref target);
                if (typeof(TOperation) == typeof(NotOperation))
                {
                    value = ~value;
                }
                else
                {
                    var operand = Unsafe.ReadUnaligned<Vector<int>>(ref Unsafe.As<int, byte>(ref Unsafe.Add(ref right, index)));
                    if (typeof(TOperation) == typeof(AndOperation))
                        value &= operand;
                    else if (typeof(TOperation) == typeof(OrOperation))
                        value |= operand;
                    else if (typeof(TOperation) == typeof(XorOperation))
                        value ^= operand;
                }

                Unsafe.WriteUnaligned(ref target, value);
            }

            ApplyRemainingWords<TOperation>(ref left, ref right, offset, count);
        }
#endif

        /// <summary>
        ///     Applies a bitwise operation to a single word.
        /// </summary>
        /// <param name="left">The word to update.</param>
        /// <param name="right">The source word to combine with the destination; ignored by the NOT operation.</param>
        /// <typeparam name="TOperation">The bitwise operation to apply.</typeparam>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void ApplyWord<TOperation>(ref int left, ref int right) where TOperation : unmanaged
        {
            if (typeof(TOperation) == typeof(NotOperation))
                left = ~left;
            else if (typeof(TOperation) == typeof(AndOperation))
                left &= right;
            else if (typeof(TOperation) == typeof(OrOperation))
                left |= right;
            else if (typeof(TOperation) == typeof(XorOperation))
                left ^= right;
        }

        /// <summary>
        ///     Processes the words using unrolled scalar operations.
        /// </summary>
        /// <param name="left">The first destination word.</param>
        /// <param name="right">The first source word.</param>
        /// <param name="count">The number of words to update.</param>
        /// <typeparam name="TOperation">The bitwise operation to apply.</typeparam>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ApplyScalar<TOperation>(ref int left, ref int right, uint count) where TOperation : unmanaged
        {
            var offset = 0U;
            if (Environment.Is64BitProcess && (typeof(TOperation) == typeof(NotOperation) || Usize.FromIsizeUnchecked(Unsafe.ByteOffset(ref right, ref left).WrappingSub(Isize.FromI32Unchecked(1))) >= Usize.FromI32Unchecked(7)))
            {
                var end = count & ~3U;
                while (true)
                {
                    ApplyWordPair<TOperation>(ref left, ref right, offset);
                    ApplyWordPair<TOperation>(ref left, ref right, offset.WrappingAdd(2U));
                    offset = offset.WrappingAdd(4U);

                    if (offset == end)
                        break;
                }
            }

            ApplyRemainingWords<TOperation>(ref left, ref right, offset, count);
        }

        /// <summary>
        ///     Processes the remaining words in ascending order, including scalar-only inputs.
        /// </summary>
        /// <param name="left">The first destination word.</param>
        /// <param name="right">The first source word.</param>
        /// <param name="offset">The first word to update.</param>
        /// <param name="count">The total number of words to update.</param>
        /// <typeparam name="TOperation">The bitwise operation to apply.</typeparam>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void ApplyRemainingWords<TOperation>(ref int left, ref int right, uint offset, uint count) where TOperation : unmanaged
        {
            var end = count & ~3U;
            for (; offset < end; offset = offset.WrappingAdd(4U))
            {
                ApplyWord<TOperation>(ref Unsafe.Add(ref left, Isize.FromU32Unchecked(offset)), ref Unsafe.Add(ref right, Isize.FromU32Unchecked(offset)));
                ApplyWord<TOperation>(ref Unsafe.Add(ref left, Isize.FromU32Unchecked(offset.WrappingAdd(1U))), ref Unsafe.Add(ref right, Isize.FromU32Unchecked(offset.WrappingAdd(1U))));
                ApplyWord<TOperation>(ref Unsafe.Add(ref left, Isize.FromU32Unchecked(offset.WrappingAdd(2U))), ref Unsafe.Add(ref right, Isize.FromU32Unchecked(offset.WrappingAdd(2U))));
                ApplyWord<TOperation>(ref Unsafe.Add(ref left, Isize.FromU32Unchecked(offset.WrappingAdd(3U))), ref Unsafe.Add(ref right, Isize.FromU32Unchecked(offset.WrappingAdd(3U))));
            }

            for (; offset < count; offset = offset.WrappingAdd(1U))
                ApplyWord<TOperation>(ref Unsafe.Add(ref left, Isize.FromU32Unchecked(offset)), ref Unsafe.Add(ref right, Isize.FromU32Unchecked(offset)));
        }

        /// <summary>
        ///     Processes two consecutive words as one 64-bit value.
        /// </summary>
        /// <param name="left">The first destination word.</param>
        /// <param name="right">The first source word.</param>
        /// <param name="offset">The first word in the pair.</param>
        /// <typeparam name="TOperation">The bitwise operation to apply.</typeparam>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void ApplyWordPair<TOperation>(ref int left, ref int right, uint offset) where TOperation : unmanaged
        {
            var index = Isize.FromU32Unchecked(offset);
            ref var target = ref Unsafe.As<int, byte>(ref Unsafe.Add(ref left, index));
            var value = Unsafe.ReadUnaligned<ulong>(ref target);
            if (typeof(TOperation) == typeof(NotOperation))
            {
                value = ~value;
            }
            else
            {
                var operand = Unsafe.ReadUnaligned<ulong>(ref Unsafe.As<int, byte>(ref Unsafe.Add(ref right, index)));
                if (typeof(TOperation) == typeof(AndOperation))
                    value &= operand;
                else if (typeof(TOperation) == typeof(OrOperation))
                    value |= operand;
                else if (typeof(TOperation) == typeof(XorOperation))
                    value ^= operand;
            }

            Unsafe.WriteUnaligned(ref target, value);
        }

#if NET5_0_OR_GREATER
        /// <summary>
        ///     Gets whether 256-bit operations on integer vectors have hardware support.
        /// </summary>
        private static bool IsHardwareAccelerated256
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get =>
#if NET7_0_OR_GREATER
                Vector256.IsHardwareAccelerated;
#else
                Avx2.IsSupported;
#endif
        }

        /// <summary>
        ///     Gets whether 128-bit operations on integer vectors have hardware support.
        /// </summary>
        private static bool IsHardwareAccelerated128
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get =>
#if NET7_0_OR_GREATER
                Vector128.IsHardwareAccelerated;
#else
                Sse2.IsSupported || AdvSimd.IsSupported;
#endif
        }

#if NET8_0_OR_GREATER
        /// <summary>
        ///     Applies a bitwise operation to 16 consecutive words.
        /// </summary>
        /// <param name="left">The first destination word.</param>
        /// <param name="right">The first source word.</param>
        /// <param name="offset">The first word in the batch.</param>
        /// <typeparam name="TOperation">The bitwise operation to apply.</typeparam>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void ApplyVector512<TOperation>(ref int left, ref int right, uint offset) where TOperation : unmanaged
        {
            var index = Usize.FromU32Unchecked(offset);
            var value = Vector512.LoadUnsafe(ref left, index);
            if (typeof(TOperation) == typeof(NotOperation))
            {
                value = ~value;
            }
            else
            {
                var operand = Vector512.LoadUnsafe(ref right, index);
                if (typeof(TOperation) == typeof(AndOperation))
                    value &= operand;
                else if (typeof(TOperation) == typeof(OrOperation))
                    value |= operand;
                else if (typeof(TOperation) == typeof(XorOperation))
                    value ^= operand;
            }

            value.StoreUnsafe(ref left, index);
        }
#endif

        /// <summary>
        ///     Applies a bitwise operation to 8 consecutive words.
        /// </summary>
        /// <param name="left">The first destination word.</param>
        /// <param name="right">The first source word.</param>
        /// <param name="offset">The first word in the batch.</param>
        /// <typeparam name="TOperation">The bitwise operation to apply.</typeparam>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void ApplyVector256<TOperation>(ref int left, ref int right, uint offset) where TOperation : unmanaged
        {
            var index = Usize.FromU32Unchecked(offset);

#if NET7_0_OR_GREATER
            var value = Vector256.LoadUnsafe(ref left, index);
            if (typeof(TOperation) == typeof(NotOperation))
            {
                value = ~value;
            }
            else
            {
                var operand = Vector256.LoadUnsafe(ref right, index);
                if (typeof(TOperation) == typeof(AndOperation))
                    value &= operand;
                else if (typeof(TOperation) == typeof(OrOperation))
                    value |= operand;
                else if (typeof(TOperation) == typeof(XorOperation))
                    value ^= operand;
            }

            value.StoreUnsafe(ref left, index);
#else
            var signedIndex = Isize.FromUsizeUnchecked(index);
            ref var target = ref Unsafe.As<int, byte>(ref Unsafe.Add(ref left, signedIndex));
            var value = Unsafe.ReadUnaligned<Vector256<int>>(ref target);
            if (typeof(TOperation) == typeof(NotOperation))
            {
                value = Avx2.Xor(value, Vector256.Create(-1));
            }
            else
            {
                var operand = Unsafe.ReadUnaligned<Vector256<int>>(ref Unsafe.As<int, byte>(ref Unsafe.Add(ref right, signedIndex)));
                if (typeof(TOperation) == typeof(AndOperation))
                    value = Avx2.And(value, operand);
                else if (typeof(TOperation) == typeof(OrOperation))
                    value = Avx2.Or(value, operand);
                else if (typeof(TOperation) == typeof(XorOperation))
                    value = Avx2.Xor(value, operand);
            }

            Unsafe.WriteUnaligned(ref target, value);
#endif
        }

        /// <summary>
        ///     Applies a bitwise operation to 4 consecutive words.
        /// </summary>
        /// <param name="left">The first destination word.</param>
        /// <param name="right">The first source word.</param>
        /// <param name="offset">The first word in the batch.</param>
        /// <typeparam name="TOperation">The bitwise operation to apply.</typeparam>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void ApplyVector128<TOperation>(ref int left, ref int right, uint offset) where TOperation : unmanaged
        {
            var index = Usize.FromU32Unchecked(offset);

#if NET7_0_OR_GREATER
            var value = Vector128.LoadUnsafe(ref left, index);
            if (typeof(TOperation) == typeof(NotOperation))
            {
                value = ~value;
            }
            else
            {
                var operand = Vector128.LoadUnsafe(ref right, index);
                if (typeof(TOperation) == typeof(AndOperation))
                    value &= operand;
                else if (typeof(TOperation) == typeof(OrOperation))
                    value |= operand;
                else if (typeof(TOperation) == typeof(XorOperation))
                    value ^= operand;
            }

            value.StoreUnsafe(ref left, index);
#else
            var signedIndex = Isize.FromUsizeUnchecked(index);
            ref var target = ref Unsafe.As<int, byte>(ref Unsafe.Add(ref left, signedIndex));
            var value = Unsafe.ReadUnaligned<Vector128<int>>(ref target);
            if (typeof(TOperation) == typeof(NotOperation))
            {
                value = Sse2.IsSupported ? Sse2.Xor(value, Vector128.Create(-1)) : AdvSimd.Not(value);
            }
            else
            {
                var operand = Unsafe.ReadUnaligned<Vector128<int>>(ref Unsafe.As<int, byte>(ref Unsafe.Add(ref right, signedIndex)));
                if (typeof(TOperation) == typeof(AndOperation))
                    value = Sse2.IsSupported ? Sse2.And(value, operand) : AdvSimd.And(value, operand);
                else if (typeof(TOperation) == typeof(OrOperation))
                    value = Sse2.IsSupported ? Sse2.Or(value, operand) : AdvSimd.Or(value, operand);
                else if (typeof(TOperation) == typeof(XorOperation))
                    value = Sse2.IsSupported ? Sse2.Xor(value, operand) : AdvSimd.Xor(value, operand);
            }

            Unsafe.WriteUnaligned(ref target, value);
#endif
        }
#endif

        /// <summary>
        ///     Selects the bitwise AND operation.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private readonly struct AndOperation
        {
        }

        /// <summary>
        ///     Selects the bitwise OR operation.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private readonly struct OrOperation
        {
        }

        /// <summary>
        ///     Selects the bitwise XOR operation.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private readonly struct XorOperation
        {
        }

        /// <summary>
        ///     Selects the bitwise NOT operation.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private readonly struct NotOperation
        {
        }
    }
}