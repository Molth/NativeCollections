using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Provides low-level helpers for copying, filling, comparing, and aligning unmanaged memory.
    /// </summary>
    public static unsafe class UnsafeUtilities
    {
        /// <summary>
        ///     Copies a block of bytes to the destination address.
        /// </summary>
        /// <param name="destination">A reference to the first byte of the destination memory.</param>
        /// <param name="source">A reference to the first byte of the source memory.</param>
        /// <param name="byteCount">The number of bytes to copy.</param>
        /// <remarks>
        ///     <list type="bullet">
        ///         <item>
        ///             <description>
        ///                 Use <see cref="Move" /> to copy between overlapping ranges.
        ///             </description>
        ///         </item>
        ///         <item>
        ///             <description>
        ///                 This method performs no bounds validation; callers must ensure that
        ///                 <paramref name="source" /> refers to a readable block of at least
        ///                 <paramref name="byteCount" /> bytes and that <paramref name="destination" />
        ///                 refers to a writable block of at least <paramref name="byteCount" /> bytes.
        ///             </description>
        ///         </item>
        ///     </list>
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void Copy(ref byte destination, [MustNotSelfAlias] ref byte source, nuint byteCount)
        {
            if (!Environment.Is64BitProcess || byteCount <= Usize.FromU32Unchecked(uint.MaxValue))
            {
                Unsafe.CopyBlockUnaligned(ref destination, ref source, U32.FromUsizeUnchecked(byteCount));
                return;
            }

            Move(ref destination, ref source, byteCount);
        }

        /// <summary>
        ///     Copies a block of bytes to the destination address, allowing the
        ///     source and destination ranges to overlap.
        /// </summary>
        /// <param name="destination">A reference to the first byte of the destination memory.</param>
        /// <param name="source">A reference to the first byte of the source memory.</param>
        /// <param name="byteCount">The number of bytes to copy.</param>
        /// <remarks>
        ///     This method performs no bounds validation; callers must ensure that
        ///     <paramref name="source" /> refers to a readable block of at least
        ///     <paramref name="byteCount" /> bytes and that <paramref name="destination" />
        ///     refers to a writable block of at least <paramref name="byteCount" /> bytes.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void Move(ref byte destination, ref byte source, nuint byteCount)
        {
            fixed (void* pinnedDestination = &destination)
            {
                fixed (void* pinnedSource = &source)
                {
#if NET7_0_OR_GREATER
                    NativeMemory.Copy(pinnedSource, pinnedDestination, byteCount);
#else
                    Buffer.MemoryCopy(pinnedSource, pinnedDestination, U64.FromUsizeUnchecked(byteCount), U64.FromUsizeUnchecked(byteCount));
#endif
                }
            }
        }

        /// <summary>
        ///     Initializes a block of memory at the given location with the given value.
        /// </summary>
        /// <param name="startAddress">A reference to the first byte of the memory to initialize.</param>
        /// <param name="value">The value to assign to each byte.</param>
        /// <param name="byteCount">The number of bytes to initialize.</param>
        /// <remarks>
        ///     This method performs no bounds validation; callers must ensure that <paramref name="startAddress" />
        ///     refers to a writable block of at least <paramref name="byteCount" /> bytes.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void Set(ref byte startAddress, byte value, nuint byteCount)
        {
#if NET7_0_OR_GREATER
            fixed (void* pinnedStartAddress = &startAddress)
            {
                NativeMemory.Fill(pinnedStartAddress, byteCount, value);
            }
#else
            for (uint count; byteCount > Usize.FromI32Unchecked(0); byteCount = byteCount.WrappingSub(Usize.FromU32Unchecked(count)), startAddress = ref Unsafe.AddByteOffset(ref startAddress, Isize.FromU32Unchecked(count)))
            {
                count = byteCount > Usize.FromU32Unchecked(uint.MaxValue) ? uint.MaxValue : U32.FromUsizeUnchecked(byteCount);
                Unsafe.InitBlockUnaligned(ref startAddress, value, count);
            }
#endif
        }

        /// <summary>
        ///     Determines whether two sequences are equal.
        /// </summary>
        /// <param name="left">A reference to the first sequence.</param>
        /// <param name="right">A reference to the second sequence.</param>
        /// <param name="byteCount">The number of bytes to compare.</param>
        /// <returns><see langword="true" /> if the sequences are equal; otherwise, <see langword="false" />.</returns>
        /// <exception cref="ArgumentNullException">
        ///     Thrown when <paramref name="left" /> is <see langword="null" /> and <paramref name="right" /> is not
        ///     <see langword="null" />.
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     Thrown when <paramref name="right" /> is <see langword="null" /> and <paramref name="left" /> is not
        ///     <see langword="null" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool Equals(ref byte left, ref byte right, nuint byteCount)
        {
            if (Unsafe.IsNullRef(ref left) && Unsafe.IsNullRef(ref right))
                return true;

            if (Unsafe.IsNullRef(ref left) || Unsafe.IsNullRef(ref right))
                ThrowHelpers.ThrowArgumentNullException(Unsafe.IsNullRef(ref left) ? ExceptionArgument.left : ExceptionArgument.right);

            for (int count; byteCount > Usize.FromI32Unchecked(0); byteCount = byteCount.WrappingSub(Usize.FromI32Unchecked(count)), left = ref Unsafe.AddByteOffset(ref left, Isize.FromI32Unchecked(count)), right = ref Unsafe.AddByteOffset(ref right, Isize.FromI32Unchecked(count)))
            {
                count = byteCount > Usize.FromI32Unchecked(int.MaxValue) ? int.MaxValue : I32.FromUsizeUnchecked(byteCount);
                if (!MemoryMarshal.CreateReadOnlySpan(ref left, count).SequenceEqual(MemoryMarshal.CreateReadOnlySpan(ref right, count)))
                    return false;
            }

            return true;
        }

        /// <summary>
        ///     Determines the relative order of the sequences.
        /// </summary>
        /// <param name="left">A reference to the first sequence.</param>
        /// <param name="right">A reference to the second sequence.</param>
        /// <param name="byteCount">The number of bytes to compare.</param>
        /// <returns>A value that indicates the relative order of the sequences.</returns>
        /// <exception cref="ArgumentNullException">
        ///     Thrown when <paramref name="left" /> is <see langword="null" /> and <paramref name="right" /> is not
        ///     <see langword="null" />.
        /// </exception>
        /// <exception cref="ArgumentNullException">
        ///     Thrown when <paramref name="right" /> is <see langword="null" /> and <paramref name="left" /> is not
        ///     <see langword="null" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Compare(ref byte left, ref byte right, nuint byteCount)
        {
            if (Unsafe.IsNullRef(ref left) && Unsafe.IsNullRef(ref right))
                return 0;

            if (Unsafe.IsNullRef(ref left) || Unsafe.IsNullRef(ref right))
                ThrowHelpers.ThrowArgumentNullException(Unsafe.IsNullRef(ref left) ? ExceptionArgument.left : ExceptionArgument.right);

            for (int count; byteCount > Usize.FromI32Unchecked(0); byteCount = byteCount.WrappingSub(Usize.FromI32Unchecked(count)), left = ref Unsafe.AddByteOffset(ref left, Isize.FromI32Unchecked(count)), right = ref Unsafe.AddByteOffset(ref right, Isize.FromI32Unchecked(count)))
            {
                count = byteCount > Usize.FromI32Unchecked(int.MaxValue) ? int.MaxValue : I32.FromUsizeUnchecked(byteCount);
                var comparison = MemoryMarshal.CreateReadOnlySpan(ref left, count).SequenceCompareTo(MemoryMarshal.CreateReadOnlySpan(ref right, count));
                if (comparison != 0)
                    return comparison;
            }

            return 0;
        }

        /// <summary>
        ///     Fills the specified buffer with the given value.
        /// </summary>
        /// <param name="startAddress">A reference to the first byte of the memory to fill.</param>
        /// <param name="value">The value to assign to each element.</param>
        /// <param name="elementCount">The number of elements to fill.</param>
        /// <typeparam name="T">The unmanaged element type of the values to write.</typeparam>
        /// <remarks>
        ///     This method performs no bounds validation; callers must ensure that <paramref name="startAddress" />
        ///     refers to a writable block of at least <paramref name="elementCount" /> elements.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void Fill<T>(ref byte startAddress, T value, nuint elementCount) where T : unmanaged
        {
            if (Unsafe.SizeOf<T>() == 1)
            {
                Set(ref startAddress, Unsafe.As<T, byte>(ref value), elementCount);
                return;
            }

            if (IsAligned<T>())
            {
                fixed (void* pinnedStartAddress = &startAddress)
                {
                    if (IsAligned(pinnedStartAddress, AlignOf<T>()))
                    {
                        ref var refData1 = ref Unsafe.AsRef<T>(pinnedStartAddress);
                        for (int count; elementCount > Usize.FromI32Unchecked(0); elementCount = elementCount.WrappingSub(Usize.FromI32Unchecked(count)), refData1 = ref Unsafe.Add(ref refData1, Isize.FromI32Unchecked(count)))
                        {
                            count = elementCount > Usize.FromI32Unchecked(int.MaxValue) ? int.MaxValue : I32.FromUsizeUnchecked(elementCount);
                            MemoryMarshal.CreateSpan(ref refData1, count).Fill(value);
                        }

                        return;
                    }
                }
            }

            FillSlow(ref startAddress, value, elementCount);

            [MethodImpl(MethodImplOptions.NoInlining)]
            static void FillSlow(ref byte startAddress2, T value2, nuint elementCount2)
            {
                ref var refData2 = ref Unsafe.As<byte, T>(ref startAddress2);
                for (var i = Usize.FromI32Unchecked(0); i < elementCount2; i = i.WrappingAdd(Usize.FromI32Unchecked(1)), refData2 = ref Unsafe.Add(ref refData2, Isize.FromI32Unchecked(1)))
                    UnsafeHelpers.WriteUnaligned(ref refData2, value2);
            }
        }

        /// <summary>
        ///     Rounds a value up to the specified alignment boundary.
        /// </summary>
        /// <param name="value">The value, in bytes, to align.</param>
        /// <param name="alignment">The alignment, in bytes. This must be a power of <c>2</c>.</param>
        /// <returns>A value at or after value that is a multiple of alignment.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown when <paramref name="alignment" /> is not a power of two.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the aligned value exceeds the maximum native-sized value.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static nuint AlignUp(nuint value, nuint alignment)
        {
            ThrowHelpers.ThrowIfAlignmentNotBePow2(alignment, ExceptionArgument.alignment);
            return (value + alignment.WrappingSub(Usize.FromI32Unchecked(1))) & ~alignment.WrappingSub(Usize.FromI32Unchecked(1));
        }

        /// <summary>
        ///     Rounds a value down to the specified alignment boundary.
        /// </summary>
        /// <param name="value">The value, in bytes, to align.</param>
        /// <param name="alignment">The alignment, in bytes. This must be a power of <c>2</c>.</param>
        /// <returns>A value at or before value that is a multiple of alignment.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown when <paramref name="alignment" /> is not a power of two.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static nuint AlignDown(nuint value, nuint alignment)
        {
            ThrowHelpers.ThrowIfAlignmentNotBePow2(alignment, ExceptionArgument.alignment);
            return value.WrappingSub(value & alignment.WrappingSub(Usize.FromI32Unchecked(1)));
        }

        /// <summary>
        ///     Gets the alignment, in bytes, of the specified unmanaged type.
        /// </summary>
        /// <typeparam name="T">The unmanaged type whose alignment is to be determined.</typeparam>
        /// <returns>The alignment, in bytes, of type <typeparamref name="T" />.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static nuint AlignOf<T>() where T : unmanaged
#if NET9_0_OR_GREATER
            , allows ref struct
#endif
        {
            var alignment = Unsafe.SizeOf<AlignOfHelper1<T>>().WrappingSub(Unsafe.SizeOf<AlignOfHelper2<T>>());

#if !NET7_0_OR_GREATER
            alignment &= ~(alignment >> 1);
#endif

            return Usize.FromI32Unchecked(alignment);
        }

        /// <summary>
        ///     Determines whether the specified unmanaged type <typeparamref name="T" /> is
        ///     naturally aligned, meaning its size is a multiple of its alignment requirement.
        /// </summary>
        /// <typeparam name="T">The unmanaged type to check for alignment.</typeparam>
        /// <returns>
        ///     <see langword="true" /> if the size of <typeparamref name="T" /> is
        ///     a multiple of its alignment; otherwise, <see langword="false" />.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsAligned<T>() where T : unmanaged
#if NET9_0_OR_GREATER
            , allows ref struct
#endif
            => (Usize.FromI32Unchecked(Unsafe.SizeOf<T>()) & AlignOf<T>().WrappingSub(Usize.FromI32Unchecked(1))) == Usize.FromI32Unchecked(0);

        /// <summary>
        ///     Determines whether the specified memory pointer is aligned to the given alignment boundary.
        /// </summary>
        /// <param name="ptr">The pointer to the memory address to check for alignment.</param>
        /// <param name="alignment">The alignment, in bytes. This must be a power of <c>2</c>.</param>
        /// <returns>
        ///     <see langword="true" /> if the address of <paramref name="ptr" /> is a
        ///     multiple of <paramref name="alignment" />; otherwise, <see langword="false" />.
        /// </returns>
        /// <exception cref="ArgumentException">
        ///     Thrown when <paramref name="alignment" /> is not a power of two.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsAligned(void* ptr, nuint alignment)
        {
            ThrowHelpers.ThrowIfAlignmentNotBePow2(alignment, ExceptionArgument.alignment);
            return (Usize.FromPtrUnchecked(ptr) & alignment.WrappingSub(Usize.FromI32Unchecked(1))) == Usize.FromI32Unchecked(0);
        }

        /// <summary>
        ///     Returns the address of the specified by-ref parameter.
        /// </summary>
        /// <param name="reference">The object whose address is obtained.</param>
        /// <typeparam name="T">The type of object.</typeparam>
        /// <returns>The address of the specified by-ref parameter.</returns>
        /// <remarks>
        ///     The returned address is not tracked by the garbage collector, so it is valid only while
        ///     <paramref name="reference" /> refers to a location that stays alive and is not relocated.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static nuint AddressOf<T>([MustBePinned] ref T reference) where T : unmanaged => Usize.FromPtrUnchecked(Unsafe.AsPointer(ref reference));

        /// <summary>
        ///     Helper structure for calculating type alignment.
        /// </summary>
        /// <typeparam name="T">The unmanaged type being measured.</typeparam>
        [StructLayout(LayoutKind.Sequential)]
        private readonly
#if NET9_0_OR_GREATER
            ref
#endif
            struct AlignOfHelper1<T> where T : unmanaged
#if NET9_0_OR_GREATER
            , allows ref struct
#endif
        {
            /// <summary>
            ///     Padding byte used for alignment calculation.
            /// </summary>
            private readonly byte _dummy;

            /// <summary>
            ///     The typed data used for alignment measurement.
            /// </summary>
            private readonly T _data;
        }

        /// <summary>
        ///     Helper structure for calculating the padded size of a type.
        /// </summary>
        /// <typeparam name="T">The unmanaged type being measured.</typeparam>
        [StructLayout(LayoutKind.Sequential)]
        private readonly
#if NET9_0_OR_GREATER
            ref
#endif
            struct AlignOfHelper2<T> where T : unmanaged
#if NET9_0_OR_GREATER
            , allows ref struct
#endif
        {
            /// <summary>
            ///     The typed data used for padded size measurement.
            /// </summary>
            private readonly T _data;
        }
    }
}