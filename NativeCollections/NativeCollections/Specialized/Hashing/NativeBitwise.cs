using System;
using System.Numerics;
using System.Runtime.CompilerServices;

#if NET5_0_OR_GREATER
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
#if !NET7_0_OR_GREATER
using System.Runtime.Intrinsics.Arm;
#endif
#endif

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Provides raw-byte comparison utilities for unmanaged values.
    /// </summary>
    public static class NativeBitwise
    {
        /// <summary>
        ///     Determines whether every byte in an unmanaged value is zero.
        /// </summary>
        /// <param name="obj">The value to examine.</param>
        /// <typeparam name="T">The unmanaged type to examine.</typeparam>
        /// <returns>
        ///     <see langword="true" /> if all bytes in the value are zero, including padding; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     The caller must supply a valid reference. The test uses the byte representation, so floating-point
        ///     negative zero returns <see langword="false" />.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsDefault<T>(in T obj) where T : unmanaged
#if NET9_0_OR_GREATER
            , allows ref struct
#endif
        {
            ref var source = ref Unsafe.As<T, byte>(ref Unsafe.AsRef(in obj));
            if (Unsafe.SizeOf<T>() <= 32)
                return AreSmallValueBytesZero(ref source, Unsafe.SizeOf<T>());

            if (Unsafe.SizeOf<T>() <= 64)
            {
                var first = Or32Bytes(ref source);
                ref var last = ref Unsafe.AddByteOffset(ref source, Isize.FromI32Unchecked(Unsafe.SizeOf<T>().WrappingSub(32)));
                var zero = Usize.FromI32Unchecked(0);
                return !Environment.Is64BitProcess ? first == zero && Or32Bytes(ref last) == zero : (first | Or32Bytes(ref last)) == zero;
            }

            if (Unsafe.SizeOf<T>() >= 128 && Vector.IsHardwareAccelerated && Unsafe.SizeOf<T>() >= Vector<byte>.Count.WrappingMul(2))
                return AreVectorBatchesZero(ref source, Unsafe.SizeOf<T>());

            return AreScalarBatchesZero(ref source, Unsafe.SizeOf<T>());
        }

        /// <summary>
        ///     Determines whether the raw bytes of two values are equal.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <typeparam name="T">The unmanaged type to compare.</typeparam>
        /// <returns>
        ///     <see langword="true" /> if the byte representations are equal; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     This method does not check whether <paramref name="left" /> or <paramref name="right" /> is a null
        ///     reference. Passing a reference such as the one returned by <see cref="Unsafe.NullRef{T}()" /> reads
        ///     address zero, which is undefined behavior; callers must verify the references first.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool Equals<T>(ref T left, ref T right) where T : unmanaged
#if NET9_0_OR_GREATER
            , allows ref struct
#endif
        {
            ref var x = ref Unsafe.As<T, byte>(ref left);
            ref var y = ref Unsafe.As<T, byte>(ref right);
            if (Unsafe.SizeOf<T>() <= 16)
                return EqualSmall(ref x, ref y, Unsafe.SizeOf<T>());

#if NET5_0_OR_GREATER
            if (!Environment.Is64BitProcess && Unsafe.SizeOf<T>() >= 32 && Unsafe.SizeOf<T>() <= 64 && IsHardwareAccelerated256)
                return EqualVector256(ref x, ref y, Unsafe.SizeOf<T>());

            if (Unsafe.SizeOf<T>() <= 32 && IsHardwareAccelerated128 && (Unsafe.SizeOf<T>() < 32 || !Environment.Is64BitProcess))
                return EqualVector128(ref x, ref y, Unsafe.SizeOf<T>());
#else
            if (Vector.IsHardwareAccelerated && Unsafe.SizeOf<T>() >= Vector<byte>.Count && Unsafe.SizeOf<T>() <= Vector<byte>.Count.WrappingMul(2))
            {
                var first = Unsafe.ReadUnaligned<Vector<byte>>(ref x) ^ Unsafe.ReadUnaligned<Vector<byte>>(ref y);
                if (Unsafe.SizeOf<T>() == Vector<byte>.Count)
                    return first == Vector<byte>.Zero;

                var offset = Isize.FromI32Unchecked(Unsafe.SizeOf<T>().WrappingSub(Vector<byte>.Count));
                return (first | (Unsafe.ReadUnaligned<Vector<byte>>(ref Unsafe.AddByteOffset(ref x, offset)) ^ Unsafe.ReadUnaligned<Vector<byte>>(ref Unsafe.AddByteOffset(ref y, offset)))) == Vector<byte>.Zero;
            }
#endif

            return MemoryMarshalHelpers.AsBytes(ref left).SequenceEqual(MemoryMarshalHelpers.AsBytes(ref right));
        }

        /// <summary>
        ///     Compares the raw bytes of two values in lexicographic order.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <typeparam name="T">The unmanaged type to compare.</typeparam>
        /// <returns>
        ///     A negative value if <paramref name="left" /> is less than <paramref name="right" />,
        ///     zero if they are equal, or a positive value if <paramref name="left" /> is greater than
        ///     <paramref name="right" />, based on byte-wise comparison.
        /// </returns>
        /// <remarks>
        ///     This method does not check whether <paramref name="left" /> or <paramref name="right" /> is a null
        ///     reference. Passing a reference such as the one returned by <see cref="Unsafe.NullRef{T}()" /> reads
        ///     address zero, which is undefined behavior; callers must verify the references first.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Compare<T>(ref T left, ref T right) where T : unmanaged
#if NET9_0_OR_GREATER
            , allows ref struct
#endif
        {
            ref var x = ref Unsafe.As<T, byte>(ref left);
            ref var y = ref Unsafe.As<T, byte>(ref right);

#if NET5_0_OR_GREATER
            if (Unsafe.SizeOf<T>() >= 32 && IsHardwareAccelerated256)
            {
                if (Unsafe.SizeOf<T>() > 64 && Unsafe.AreSame(ref x, ref y))
                    return 0;

                var order = CompareVector256(ref x, ref y);
                if (order != 0 || Unsafe.SizeOf<T>() == 32)
                    return order;

                if (Unsafe.SizeOf<T>() > 64)
                {
                    var batch = Isize.FromI32Unchecked(32);
                    return CompareVectorBatches(ref Unsafe.AddByteOffset(ref x, batch), ref Unsafe.AddByteOffset(ref y, batch), Unsafe.SizeOf<T>().WrappingSub(32));
                }

                var offset = Isize.FromI32Unchecked(Unsafe.SizeOf<T>().WrappingSub(32));
                return CompareVector256(ref Unsafe.AddByteOffset(ref x, offset), ref Unsafe.AddByteOffset(ref y, offset));
            }

            if (Unsafe.SizeOf<T>() >= 16 && IsHardwareAccelerated128)
            {
                if (Unsafe.SizeOf<T>() > 32 && Unsafe.AreSame(ref x, ref y))
                    return 0;

                var order = CompareVector128(ref x, ref y);
                if (order != 0 || Unsafe.SizeOf<T>() == 16)
                    return order;

                if (Unsafe.SizeOf<T>() > 32)
                {
                    var batch = Isize.FromI32Unchecked(16);
                    return CompareVectorBatches(ref Unsafe.AddByteOffset(ref x, batch), ref Unsafe.AddByteOffset(ref y, batch), Unsafe.SizeOf<T>().WrappingSub(16));
                }

                var offset = Isize.FromI32Unchecked(Unsafe.SizeOf<T>().WrappingSub(16));
                return CompareVector128(ref Unsafe.AddByteOffset(ref x, offset), ref Unsafe.AddByteOffset(ref y, offset));
            }
#endif

            if (Unsafe.SizeOf<T>() <= 16)
                return CompareSmall(ref x, ref y, Unsafe.SizeOf<T>());

            return MemoryMarshalHelpers.AsBytes(ref left).SequenceCompareTo(MemoryMarshalHelpers.AsBytes(ref right));
        }

        /// <summary>
        ///     Tests the byte representations of two values between one and 16 bytes long for equality.
        /// </summary>
        /// <param name="left">The first byte of the left value.</param>
        /// <param name="right">The first byte of the right value.</param>
        /// <param name="size">The number of bytes in each value.</param>
        /// <returns><see langword="true" /> if the bytes are equal; otherwise, <see langword="false" />.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool EqualSmall(ref byte left, ref byte right, int size)
        {
            if (size == 1)
                return left.Equals(right);

            if (size < 4)
            {
                var first = U32.FromU16Unchecked(Unsafe.ReadUnaligned<ushort>(ref left)) ^ U32.FromU16Unchecked(Unsafe.ReadUnaligned<ushort>(ref right));
                if (size == 2)
                    return first == 0U;

                var last = U32.FromU16Unchecked(Unsafe.ReadUnaligned<ushort>(ref Unsafe.AddByteOffset(ref left, Isize.FromI32Unchecked(1)))) ^ U32.FromU16Unchecked(Unsafe.ReadUnaligned<ushort>(ref Unsafe.AddByteOffset(ref right, Isize.FromI32Unchecked(1))));
                return (first | last) == 0U;
            }

            if (size <= 7)
            {
                var first = Unsafe.ReadUnaligned<uint>(ref left) ^ Unsafe.ReadUnaligned<uint>(ref right);
                if (size == 4)
                    return first == 0U;

                var offset = Isize.FromI32Unchecked(size.WrappingSub(4));
                return (first | (Unsafe.ReadUnaligned<uint>(ref Unsafe.AddByteOffset(ref left, offset)) ^ Unsafe.ReadUnaligned<uint>(ref Unsafe.AddByteOffset(ref right, offset)))) == 0U;
            }

            if (size == 8)
                return Unsafe.ReadUnaligned<ulong>(ref left) == Unsafe.ReadUnaligned<ulong>(ref right);

            if (!Environment.Is64BitProcess)
            {
                var word = Isize.FromI32Unchecked(4);
                var next = Isize.FromI32Unchecked(size.WrappingSub(8));
                var end = Isize.FromI32Unchecked(size.WrappingSub(4));
                return ((Unsafe.ReadUnaligned<uint>(ref left) ^ Unsafe.ReadUnaligned<uint>(ref right)) | (Unsafe.ReadUnaligned<uint>(ref Unsafe.AddByteOffset(ref left, word)) ^ Unsafe.ReadUnaligned<uint>(ref Unsafe.AddByteOffset(ref right, word))) | (Unsafe.ReadUnaligned<uint>(ref Unsafe.AddByteOffset(ref left, next)) ^ Unsafe.ReadUnaligned<uint>(ref Unsafe.AddByteOffset(ref right, next))) | (Unsafe.ReadUnaligned<uint>(ref Unsafe.AddByteOffset(ref left, end)) ^ Unsafe.ReadUnaligned<uint>(ref Unsafe.AddByteOffset(ref right, end)))) == 0U;
            }

            var offset64 = Isize.FromI32Unchecked(size.WrappingSub(8));
            return ((Unsafe.ReadUnaligned<ulong>(ref left) ^ Unsafe.ReadUnaligned<ulong>(ref right)) | (Unsafe.ReadUnaligned<ulong>(ref Unsafe.AddByteOffset(ref left, offset64)) ^ Unsafe.ReadUnaligned<ulong>(ref Unsafe.AddByteOffset(ref right, offset64)))) == 0UL;
        }

        /// <summary>
        ///     Compares two byte representations between one and 16 bytes long in address order.
        /// </summary>
        /// <param name="left">The first byte of the left value.</param>
        /// <param name="right">The first byte of the right value.</param>
        /// <param name="size">The number of bytes in each value.</param>
        /// <returns>The difference at the first unequal byte, or zero if the bytes are equal.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int CompareSmall(ref byte left, ref byte right, int size)
        {
            if (size == 1)
                return I32.FromU8Unchecked(left).WrappingSub(I32.FromU8Unchecked(right));

            if (size < 4)
            {
                var difference = U32.FromU16Unchecked(Unsafe.ReadUnaligned<ushort>(ref left)) ^ U32.FromU16Unchecked(Unsafe.ReadUnaligned<ushort>(ref right));
                if (difference != 0U)
                {
                    var index = BitConverter.IsLittleEndian ? BitOperationsHelpers.TrailingZeroCount(difference) >> 3 : (BitOperationsHelpers.LeadingZeroCount(difference) >> 3).WrappingSub(2);
                    return SubtractBytes(ref left, ref right, index);
                }

                return size == 2 ? 0 : SubtractBytes(ref left, ref right, 2);
            }

            if (size < 8)
            {
                var order = CompareFourBytes(ref left, ref right);
                if (order != 0 || size == 4)
                    return order;

                var offset = Isize.FromI32Unchecked(size.WrappingSub(4));
                return CompareFourBytes(ref Unsafe.AddByteOffset(ref left, offset), ref Unsafe.AddByteOffset(ref right, offset));
            }

            var first = CompareEightBytes(ref left, ref right);
            if (first != 0 || size == 8)
                return first;

            var last = Isize.FromI32Unchecked(size.WrappingSub(8));
            return CompareEightBytes(ref Unsafe.AddByteOffset(ref left, last), ref Unsafe.AddByteOffset(ref right, last));
        }

        /// <summary>
        ///     Compares four bytes at each reference in address order.
        /// </summary>
        /// <param name="left">The first byte of the left value.</param>
        /// <param name="right">The first byte of the right value.</param>
        /// <returns>The difference at the first unequal byte, or zero if the bytes are equal.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int CompareFourBytes(ref byte left, ref byte right)
        {
            var difference = Unsafe.ReadUnaligned<uint>(ref left) ^ Unsafe.ReadUnaligned<uint>(ref right);
            if (difference == 0U)
                return 0;

            var index = (BitConverter.IsLittleEndian ? BitOperationsHelpers.TrailingZeroCount(difference) : BitOperationsHelpers.LeadingZeroCount(difference)) >> 3;
            return SubtractBytes(ref left, ref right, index);
        }

        /// <summary>
        ///     Compares eight bytes at each reference in address order.
        /// </summary>
        /// <param name="left">The first byte of the left value.</param>
        /// <param name="right">The first byte of the right value.</param>
        /// <returns>The difference at the first unequal byte, or zero if the bytes are equal.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int CompareEightBytes(ref byte left, ref byte right)
        {
            if (!Environment.Is64BitProcess)
            {
                var first = CompareFourBytes(ref left, ref right);
                return first != 0 ? first : CompareFourBytes(ref Unsafe.AddByteOffset(ref left, Isize.FromI32Unchecked(4)), ref Unsafe.AddByteOffset(ref right, Isize.FromI32Unchecked(4)));
            }

            var difference = Unsafe.ReadUnaligned<ulong>(ref left) ^ Unsafe.ReadUnaligned<ulong>(ref right);
            if (difference == 0UL)
                return 0;

            var index = (BitConverter.IsLittleEndian ? BitOperationsHelpers.TrailingZeroCount(difference) : BitOperationsHelpers.LeadingZeroCount(difference)) >> 3;
            return SubtractBytes(ref left, ref right, index);
        }

        /// <summary>
        ///     Subtracts the unsigned bytes at the same offset in two values.
        /// </summary>
        /// <param name="left">The first byte of the left value.</param>
        /// <param name="right">The first byte of the right value.</param>
        /// <param name="index">The byte offset from the start of each value.</param>
        /// <returns>The left byte minus the right byte.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int SubtractBytes(ref byte left, ref byte right, int index)
        {
            var offset = Isize.FromI32Unchecked(index);
            return I32.FromU8Unchecked(Unsafe.AddByteOffset(ref left, offset)).WrappingSub(I32.FromU8Unchecked(Unsafe.AddByteOffset(ref right, offset)));
        }

        /// <summary>
        ///     Checks the bytes of a value between one and 32 bytes long.
        /// </summary>
        /// <param name="source">The first byte to read.</param>
        /// <param name="size">The number of available bytes.</param>
        /// <returns><see langword="true" /> if every byte is zero; otherwise, <see langword="false" />.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool AreSmallValueBytesZero(ref byte source, int size)
        {
            if (size <= 8)
            {
                if (size == 8)
                    return Unsafe.ReadUnaligned<ulong>(ref source) == 0UL;

                if (size == 4)
                    return Unsafe.ReadUnaligned<uint>(ref source) == 0U;

                if (size > 4)
                    return (Unsafe.ReadUnaligned<uint>(ref source) | Unsafe.ReadUnaligned<uint>(ref Unsafe.AddByteOffset(ref source, Isize.FromI32Unchecked(size.WrappingSub(4))))) == 0U;

                if (size == 1)
                    return I32.FromU8Unchecked(source) == 0;

                if (size == 2)
                    return I32.FromU16Unchecked(Unsafe.ReadUnaligned<ushort>(ref source)) == 0;

                return (I32.FromU16Unchecked(Unsafe.ReadUnaligned<ushort>(ref source)) | I32.FromU16Unchecked(Unsafe.ReadUnaligned<ushort>(ref Unsafe.AddByteOffset(ref source, Isize.FromI32Unchecked(1))))) == 0;
            }

            ref var lastWord = ref Unsafe.AddByteOffset(ref source, Isize.FromI32Unchecked(size.WrappingSub(Unsafe.SizeOf<nuint>())));
            var zero = Usize.FromI32Unchecked(0);
            if (size <= Unsafe.SizeOf<nuint>().WrappingMul(2))
                return (Unsafe.ReadUnaligned<nuint>(ref source) | Unsafe.ReadUnaligned<nuint>(ref lastWord)) == zero;

            if (size <= Unsafe.SizeOf<nuint>().WrappingMul(4))
            {
                var first = Unsafe.ReadUnaligned<nuint>(ref source) | Unsafe.ReadUnaligned<nuint>(ref Unsafe.AddByteOffset(ref source, Isize.FromI32Unchecked(Unsafe.SizeOf<nuint>())));
                if (size <= Unsafe.SizeOf<nuint>().WrappingMul(3))
                    return (first | Unsafe.ReadUnaligned<nuint>(ref lastWord)) == zero;

                return (first | Unsafe.ReadUnaligned<nuint>(ref Unsafe.AddByteOffset(ref source, Isize.FromI32Unchecked(size.WrappingSub(Unsafe.SizeOf<nuint>().WrappingMul(2))))) | Unsafe.ReadUnaligned<nuint>(ref lastWord)) == zero;
            }

            var head = OrFourNativeWords(ref source);
            if (size <= Unsafe.SizeOf<nuint>().WrappingMul(5))
                return (head | Unsafe.ReadUnaligned<nuint>(ref lastWord)) == zero;

            if (size <= Unsafe.SizeOf<nuint>().WrappingMul(6))
                return (head | Unsafe.ReadUnaligned<nuint>(ref Unsafe.AddByteOffset(ref source, Isize.FromI32Unchecked(size.WrappingSub(Unsafe.SizeOf<nuint>().WrappingMul(2))))) | Unsafe.ReadUnaligned<nuint>(ref lastWord)) == zero;

            return (head | OrFourNativeWords(ref Unsafe.AddByteOffset(ref source, Isize.FromI32Unchecked(size.WrappingSub(Unsafe.SizeOf<nuint>().WrappingMul(4)))))) == zero;
        }

        /// <summary>
        ///     Combines four consecutive native words with bitwise OR.
        /// </summary>
        /// <param name="source">The first byte to read.</param>
        /// <returns>The bitwise OR of the four words.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static nuint OrFourNativeWords(ref byte source) => Unsafe.ReadUnaligned<nuint>(ref source) | Unsafe.ReadUnaligned<nuint>(ref Unsafe.AddByteOffset(ref source, Isize.FromI32Unchecked(Unsafe.SizeOf<nuint>()))) | Unsafe.ReadUnaligned<nuint>(ref Unsafe.AddByteOffset(ref source, Isize.FromI32Unchecked(Unsafe.SizeOf<nuint>().WrappingMul(2)))) | Unsafe.ReadUnaligned<nuint>(ref Unsafe.AddByteOffset(ref source, Isize.FromI32Unchecked(Unsafe.SizeOf<nuint>().WrappingMul(3))));

        /// <summary>
        ///     Combines 32 consecutive bytes using native-word bitwise OR.
        /// </summary>
        /// <param name="source">The first byte to read.</param>
        /// <returns>The bitwise OR of the native words.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static nuint Or32Bytes(ref byte source)
        {
            var bits = OrFourNativeWords(ref source);
            if (!Environment.Is64BitProcess)
                bits |= OrFourNativeWords(ref Unsafe.AddByteOffset(ref source, Isize.FromI32Unchecked(16)));

            return bits;
        }

        /// <summary>
        ///     Checks native words in batches, stopping at the first non-zero batch.
        /// </summary>
        /// <param name="source">The first byte to read.</param>
        /// <param name="size">The number of available bytes.</param>
        /// <returns><see langword="true" /> if every byte is zero; otherwise, <see langword="false" />.</returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool AreScalarBatchesZero(ref byte source, int size)
        {
            var zero = Usize.FromI32Unchecked(0);
            if (Environment.Is64BitProcess)
            {
                while (size > 64)
                {
                    if ((Or32Bytes(ref source) | Or32Bytes(ref Unsafe.AddByteOffset(ref source, Isize.FromI32Unchecked(32)))) != zero)
                        return false;

                    source = ref Unsafe.AddByteOffset(ref source, Isize.FromI32Unchecked(64));
                    size = size.WrappingSub(64);
                }
            }

            while (size > 32)
            {
                if (Or32Bytes(ref source) != zero)
                    return false;

                source = ref Unsafe.AddByteOffset(ref source, Isize.FromI32Unchecked(32));
                size = size.WrappingSub(32);
            }

            return AreSmallValueBytesZero(ref source, size);
        }

        /// <summary>
        ///     Checks two vectors per batch, stopping at the first non-zero batch.
        /// </summary>
        /// <param name="source">The first byte to read.</param>
        /// <param name="size">The number of available bytes.</param>
        /// <returns><see langword="true" /> if every byte is zero; otherwise, <see langword="false" />.</returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool AreVectorBatchesZero(ref byte source, int size)
        {
            var width = Vector<byte>.Count;
            var batchSize = width.WrappingMul(2);
            ref var lastBatch = ref Unsafe.AddByteOffset(ref source, Isize.FromI32Unchecked(size.WrappingSub(batchSize)));
            while (Unsafe.IsAddressLessThan(ref source, ref lastBatch))
            {
                if ((Unsafe.ReadUnaligned<Vector<byte>>(ref source) | Unsafe.ReadUnaligned<Vector<byte>>(ref Unsafe.AddByteOffset(ref source, Isize.FromI32Unchecked(width)))) != Vector<byte>.Zero)
                    return false;

                source = ref Unsafe.AddByteOffset(ref source, Isize.FromI32Unchecked(batchSize));
            }

            return (Unsafe.ReadUnaligned<Vector<byte>>(ref lastBatch) | Unsafe.ReadUnaligned<Vector<byte>>(ref Unsafe.AddByteOffset(ref lastBatch, Isize.FromI32Unchecked(width)))) == Vector<byte>.Zero;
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

        /// <summary>
        ///     Checks two values between 17 and 32 bytes using their first and last 128-bit blocks.
        /// </summary>
        /// <param name="left">The first byte of the left value.</param>
        /// <param name="right">The first byte of the right value.</param>
        /// <param name="size">The number of bytes in each value.</param>
        /// <returns>Whether the values have equal byte representations.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool EqualVector128(ref byte left, ref byte right, int size)
        {
            var offset = Isize.FromI32Unchecked(size.WrappingSub(16));
            var leftHead = Unsafe.ReadUnaligned<Vector128<byte>>(ref left);
            var rightHead = Unsafe.ReadUnaligned<Vector128<byte>>(ref right);
            var leftTail = Unsafe.ReadUnaligned<Vector128<byte>>(ref Unsafe.AddByteOffset(ref left, offset));
            var rightTail = Unsafe.ReadUnaligned<Vector128<byte>>(ref Unsafe.AddByteOffset(ref right, offset));
            if (Sse41.IsSupported)
            {
                var differences = Sse2.Or(Sse2.Xor(leftHead, rightHead), Sse2.Xor(leftTail, rightTail));
                return Sse41.TestZ(differences, differences);
            }

#if NET7_0_OR_GREATER
            var difference = (leftHead ^ rightHead) | (leftTail ^ rightTail);
            return difference == Vector128<byte>.Zero;
#else
            if (Sse2.IsSupported)
            {
                var equal = Sse2.And(Sse2.CompareEqual(leftHead, rightHead), Sse2.CompareEqual(leftTail, rightTail));
                return Sse2.MoveMask(equal) == 0xFFFF;
            }

            var bits = AdvSimd.Or(AdvSimd.Xor(leftHead, rightHead), AdvSimd.Xor(leftTail, rightTail)).AsUInt64();
            return (bits.GetLower().ToScalar() | bits.GetUpper().ToScalar()) == 0UL;
#endif
        }

        /// <summary>
        ///     Checks two values between 32 and 64 bytes using 256-bit blocks.
        /// </summary>
        /// <param name="left">The first byte of the left value.</param>
        /// <param name="right">The first byte of the right value.</param>
        /// <param name="size">The number of bytes in each value.</param>
        /// <returns>Whether the values have equal byte representations.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool EqualVector256(ref byte left, ref byte right, int size)
        {
            var leftHead = Unsafe.ReadUnaligned<Vector256<byte>>(ref left);
            var rightHead = Unsafe.ReadUnaligned<Vector256<byte>>(ref right);

#if NET7_0_OR_GREATER
            if (size == 32)
                return leftHead == rightHead;

            var offset = Isize.FromI32Unchecked(size.WrappingSub(32));
            var leftTail = Unsafe.ReadUnaligned<Vector256<byte>>(ref Unsafe.AddByteOffset(ref left, offset));
            var rightTail = Unsafe.ReadUnaligned<Vector256<byte>>(ref Unsafe.AddByteOffset(ref right, offset));
            return ((leftHead ^ rightHead) | (leftTail ^ rightTail)) == Vector256<byte>.Zero;
#else
            var first = Avx2.CompareEqual(leftHead, rightHead);
            if (size == 32)
                return Avx2.MoveMask(first) == -1;

            var offset = Isize.FromI32Unchecked(size.WrappingSub(32));
            var last = Avx2.CompareEqual(Unsafe.ReadUnaligned<Vector256<byte>>(ref Unsafe.AddByteOffset(ref left, offset)), Unsafe.ReadUnaligned<Vector256<byte>>(ref Unsafe.AddByteOffset(ref right, offset)));
            return Avx2.MoveMask(Avx2.And(first, last)) == -1;
#endif
        }

        /// <summary>
        ///     Compares 16 bytes at each reference in address order.
        /// </summary>
        /// <param name="left">The first byte of the left value.</param>
        /// <param name="right">The first byte of the right value.</param>
        /// <returns>The difference at the first unequal byte, or zero if the bytes are equal.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int CompareVector128(ref byte left, ref byte right)
        {
            var x = Unsafe.ReadUnaligned<Vector128<byte>>(ref left);
            var y = Unsafe.ReadUnaligned<Vector128<byte>>(ref right);

#if NET7_0_OR_GREATER
            var difference = Vector128.Equals(x, y).ExtractMostSignificantBits() ^ 0xFFFFU;
            return difference == 0U ? 0 : SubtractBytes(ref left, ref right, BitOperationsHelpers.TrailingZeroCount(difference));
#else
            if (Sse2.IsSupported)
            {
                var difference = Sse2.MoveMask(Sse2.CompareEqual(x, y)) ^ 0xFFFF;
                return difference == 0 ? 0 : SubtractBytes(ref left, ref right, BitOperationsHelpers.TrailingZeroCount(U32.FromI32Unchecked(difference)));
            }

            var bits = AdvSimd.Xor(x, y).AsUInt64();
            var lower = bits.GetLower().ToScalar();
            if (lower != 0UL)
            {
                var index = (BitConverter.IsLittleEndian ? BitOperationsHelpers.TrailingZeroCount(lower) : BitOperationsHelpers.LeadingZeroCount(lower)) >> 3;
                return SubtractBytes(ref left, ref right, index);
            }

            var upper = bits.GetUpper().ToScalar();
            if (upper == 0UL)
                return 0;

            var last = (BitConverter.IsLittleEndian ? BitOperationsHelpers.TrailingZeroCount(upper) : BitOperationsHelpers.LeadingZeroCount(upper)) >> 3;
            return SubtractBytes(ref left, ref right, last.WrappingAdd(8));
#endif
        }

        /// <summary>
        ///     Compares 32 bytes at each reference in address order.
        /// </summary>
        /// <param name="left">The first byte of the left value.</param>
        /// <param name="right">The first byte of the right value.</param>
        /// <returns>The difference at the first unequal byte, or zero if the bytes are equal.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int CompareVector256(ref byte left, ref byte right)
        {
            var x = Unsafe.ReadUnaligned<Vector256<byte>>(ref left);
            var y = Unsafe.ReadUnaligned<Vector256<byte>>(ref right);

#if NET7_0_OR_GREATER
            var difference = ~Vector256.Equals(x, y).ExtractMostSignificantBits();
#else
            var difference = ~U32.FromI32Unchecked(Avx2.MoveMask(Avx2.CompareEqual(x, y)));
#endif

            return difference == 0U ? 0 : SubtractBytes(ref left, ref right, BitOperationsHelpers.TrailingZeroCount(difference));
        }

        /// <summary>
        ///     Compares the remaining blocks at the largest accelerated vector width.
        /// </summary>
        /// <param name="left">The first remaining byte of the left value.</param>
        /// <param name="right">The first remaining byte of the right value.</param>
        /// <param name="size">The number of remaining bytes in each value.</param>
        /// <returns>The difference at the first unequal byte, or zero if the bytes are equal.</returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int CompareVectorBatches(ref byte left, ref byte right, int size)
        {
            var width = IsHardwareAccelerated256 ? 32 : 16;
            var last = size.WrappingSub(width);
            for (var index = 0; index < last; index = index.WrappingAdd(width))
            {
                var order = CompareVectorAt(ref left, ref right, index);
                if (order != 0)
                    return order;
            }

            return CompareVectorAt(ref left, ref right, last);
        }

        /// <summary>
        ///     Compares one block at the largest accelerated vector width and the given byte offset.
        /// </summary>
        /// <param name="left">The first byte of the left range.</param>
        /// <param name="right">The first byte of the right range.</param>
        /// <param name="index">The byte offset of the block in both ranges.</param>
        /// <returns>The difference at the first unequal byte in the block, or zero.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int CompareVectorAt(ref byte left, ref byte right, int index)
        {
            var offset = Isize.FromI32Unchecked(index);
            ref var x = ref Unsafe.AddByteOffset(ref left, offset);
            ref var y = ref Unsafe.AddByteOffset(ref right, offset);
            return IsHardwareAccelerated256 ? CompareVector256(ref x, ref y) : CompareVector128(ref x, ref y);
        }
#endif
    }
}