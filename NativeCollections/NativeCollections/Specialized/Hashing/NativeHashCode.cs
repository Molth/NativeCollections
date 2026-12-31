using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Computes hash codes for unmanaged values and byte buffers.
    /// </summary>
    [Customizable("public static int GetHashCode(ReadOnlySpan<byte> buffer)")]
    public static unsafe class NativeHashCode
    {
        /// <summary>
        ///     Default seed value used for hash code calculation.
        /// </summary>
        private static readonly nuint DefaultSeed = NativeRandom.Next<nuint>();

        /// <summary>
        ///     Custom get hash code handler.
        /// </summary>
        private static delegate* managed<ReadOnlySpan<byte>, int> _getHashCode;

        /// <summary>
        ///     Configures custom get hash code handler.
        /// </summary>
        /// <param name="getHashCode">
        ///     The function used to compute hash codes from byte spans, or <see langword="null" /> to restore the
        ///     built-in hash function.
        /// </param>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Custom(delegate* managed<ReadOnlySpan<byte>, int> getHashCode) => _getHashCode = getHashCode;

        /// <summary>
        ///     Computes the hash code for the byte representation of the specified value.
        /// </summary>
        /// <param name="obj">The value to hash.</param>
        /// <typeparam name="T">The unmanaged type to hash.</typeparam>
        /// <returns>The hash code for <paramref name="obj" />.</returns>
        /// <remarks>
        ///     This method does not check whether <paramref name="obj" /> is a null reference. Passing a reference
        ///     such as the one returned by <see cref="Unsafe.NullRef{T}()" /> reads address zero, which is
        ///     undefined behavior; callers must verify the reference first.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetHashCode<T>(in T obj) where T : unmanaged
#if NET9_0_OR_GREATER
            , allows ref struct
#endif
            => GetHashCode(MemoryMarshalHelpers.AsReadOnlyBytes(ref Unsafe.AsRef(in obj)));

        /// <summary>
        ///     Computes the hash code for the byte representation of the specified elements.
        /// </summary>
        /// <param name="buffer">The elements to hash.</param>
        /// <typeparam name="T">The unmanaged type of the elements to hash.</typeparam>
        /// <returns>The hash code for <paramref name="buffer" />.</returns>
        /// <exception cref="OverflowException">
        ///     Thrown when the byte length of <paramref name="buffer" /> exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetHashCode<T>(ReadOnlySpan<T> buffer) where T : unmanaged => GetHashCode(MemoryMarshal.AsBytes(buffer));

        /// <summary>
        ///     Computes the hash code for the specified bytes.
        /// </summary>
        /// <param name="ptr">A pointer to the bytes to hash.</param>
        /// <param name="byteCount">The number of bytes to hash.</param>
        /// <returns>The hash code for the specified bytes.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="byteCount" /> is negative.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetHashCode(void* ptr, int byteCount)
        {
            ThrowHelpers.ThrowIfNegative(byteCount, ExceptionArgument.byteCount);
            return GetHashCode(MemoryMarshal.CreateReadOnlySpan(ref Unsafe.AsRef<byte>(ptr), byteCount));
        }

        /// <summary>
        ///     Computes the hash code for the specified bytes.
        /// </summary>
        /// <param name="buffer">The bytes to hash.</param>
        /// <returns>The hash code for the specified bytes.</returns>
        [Customizable]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetHashCode(ReadOnlySpan<byte> buffer)
        {
            var getHashCode = _getHashCode;
            if (getHashCode != null)
                return getHashCode(buffer);

            if (!Environment.Is64BitProcess)
                return XxHash32.HashToU32(buffer, U32.FromUsizeUnchecked(DefaultSeed)).GetHashCode();

#if NET5_0_OR_GREATER
            if (FoldHash64.IsHardwareAccelerated)
                return FoldHash64.HashToU64(buffer, U64.FromUsizeUnchecked(DefaultSeed)).GetHashCode();
#endif

            return XxHash64.HashToU64(buffer, U64.FromUsizeUnchecked(DefaultSeed)).GetHashCode();
        }
    }
}