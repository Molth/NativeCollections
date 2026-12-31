using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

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
    ///     Provides shared storage and label operations for ordinal UTF-16 radix collections.
    /// </summary>
    internal static unsafe class StringRadixHelpers
    {
        /// <summary>
        ///     The maximum number of child edges searched without an index.
        /// </summary>
        public const int INDEX_THRESHOLD = 16;

        /// <summary>
        ///     The child count at which a node switches to a full direct routing table.
        /// </summary>
        public const int DENSE_THRESHOLD = 8192;

        /// <summary>
        ///     The largest fanout retained in the shared hash index.
        /// </summary>
        public const int LAST_HASHED_COUNT = DENSE_THRESHOLD - 1;

        /// <summary>
        ///     The number of possible UTF-16 code units.
        /// </summary>
        public const int UTF16_CODE_UNITS = 65536;

        /// <summary>
        ///     The first fanout considered for a 256-code-unit routing page.
        /// </summary>
        public const int PAGE_THRESHOLD = 64;

        /// <summary>
        ///     The fanout at which no single page can have a strict majority.
        /// </summary>
        public const int PAGE_MAX_FANOUT = 512;

        /// <summary>
        ///     The minimum number of edges a high-byte page must contain before it can be selected.
        /// </summary>
        public const int PAGE_MIN_EDGES = 48;

        /// <summary>
        ///     The number of entries in a single high-byte page.
        /// </summary>
        public const int PAGE_LENGTH = 256;

        /// <summary>
        ///     Combines the stable first child of a sibling chain with the character being indexed.
        /// </summary>
        /// <param name="firstChild">The first child index, which remains unchanged when a split moves the chain.</param>
        /// <param name="character">The first code unit of the child being indexed.</param>
        /// <returns>The composite key with its bits mixed for hashing.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong EdgeKey(int firstChild, char character) => ((U64.FromI32Unchecked(firstChild) << 16) | U64.FromCharUnchecked(character)).WrappingMul(11400714819323198485UL);

        /// <summary>
        ///     Allocates a zeroed direct routing table and registers it in the directory.
        /// </summary>
        /// <param name="root">The root storage that owns the directory.</param>
        /// <param name="page">The high byte of a single page, or -1 for the full alphabet.</param>
        /// <returns>The one-based index of the new direct group.</returns>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int AllocateDenseGroup(ref RootData root, int page)
        {
            var directory = root.Directory;
            if (directory == null || Unsafe.AsRef<DenseDirectory>(directory).Count == Unsafe.AsRef<DenseDirectory>(directory).Capacity)
            {
                var oldCount = directory == null ? 0 : Unsafe.AsRef<DenseDirectory>(directory).Count;
                var capacity = Grow(oldCount, oldCount + 1);
                var headerBytes = Usize.FromI32Unchecked(Unsafe.SizeOf<DenseDirectory>().WrappingSub(Unsafe.SizeOf<DenseGroup>()));
                var groupBytes = Usize.FromI32Unchecked(Unsafe.SizeOf<DenseGroup>());
                var bytes = headerBytes + Usize.FromI32Unchecked(capacity) * groupBytes;
                var replacement = (DenseDirectory*)NativeMemoryAllocator.AlignedAlloc(bytes, UnsafeUtilities.AlignOf<DenseDirectory>());
                ref var header = ref Unsafe.AsRef<DenseDirectory>(replacement);
                if (directory != null)
                {
                    var used = headerBytes.WrappingAdd(Usize.FromI32Unchecked(oldCount).WrappingMul(groupBytes));
                    UnsafeUtilities.Copy(ref Unsafe.AsRef<byte>(replacement), ref Unsafe.AsRef<byte>(directory), used);
                    NativeMemoryAllocator.AlignedFree(directory);
                }
                else
                {
                    header.Count = 0;
                }

                header.Capacity = capacity;
                root.Directory = replacement;
                directory = replacement;
            }

            ref var state = ref Unsafe.AsRef<DenseDirectory>(directory);
            var routes = NativeMemoryAllocator.AlignedAllocZeroed<int>(Usize.FromI32Unchecked(page < 0 ? UTF16_CODE_UNITS : PAGE_LENGTH));
            ref var group = ref Unsafe.Add(ref state.First, Isize.FromI32Unchecked(state.Count));
            group.Routes = routes;
            group.Head = 0;
            group.PageBase = page < 0 ? -1 : page << 8;
            state.Count = state.Count.WrappingAdd(1);
            return state.Count;
        }

        /// <summary>
        ///     Releases all direct routing tables followed by their directory.
        /// </summary>
        /// <param name="directory">The directory that owns the tables.</param>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void FreeDenseDirectory(DenseDirectory* directory)
        {
            ref var state = ref Unsafe.AsRef<DenseDirectory>(directory);
            for (var i = 0; i < state.Count; i = i.WrappingAdd(1))
                NativeMemoryAllocator.AlignedFree(Unsafe.Add(ref state.First, Isize.FromI32Unchecked(i)).Routes);

            NativeMemoryAllocator.AlignedFree(directory);
        }

        /// <summary>
        ///     Reserves space for new indexed children before modifying the tree.
        /// </summary>
        /// <param name="index">The child-edge hash index.</param>
        /// <param name="additional">The number of additional indexed children.</param>
        /// <exception cref="OverflowException">
        ///     Thrown when the required child-edge index storage size exceeds the maximum native-sized value.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void EnsureIndexCapacity(ref UnsafeDictionary<ulong, int> index, int additional)
        {
            var required = index.Count + additional;
            if (required > index.Capacity)
                GrowIndex(ref index, required);
        }

        /// <summary>
        ///     Allocates or expands the child-edge index.
        /// </summary>
        /// <param name="index">The child-edge hash index.</param>
        /// <param name="required">The number of entries the index must hold.</param>
        /// <exception cref="OverflowException">
        ///     Thrown when the required child-edge index storage size exceeds the maximum native-sized value.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void GrowIndex(ref UnsafeDictionary<ulong, int> index, int required)
        {
            if (!index.IsCreated)
                index = UnsafeDictionary<ulong, int>.Create(required);
            else
                index.EnsureCapacity(Grow(index.Capacity, required));
        }

        /// <summary>
        ///     Chooses a geometrically larger capacity without overflowing the element count.
        /// </summary>
        /// <param name="capacity">The current capacity.</param>
        /// <param name="required">The minimum required capacity.</param>
        /// <returns>The new capacity.</returns>
        public static int Grow(int capacity, int required) => Math.Max(required, capacity <= int.MaxValue / 2 ? Math.Max(2, capacity.WrappingMul(2)) : int.MaxValue);

        /// <summary>
        ///     Allocates the node array with the alignment required by the root's routing pointer.
        /// </summary>
        /// <param name="capacity">The number of nodes to reserve.</param>
        /// <typeparam name="TNode">The concrete node layout.</typeparam>
        /// <returns>The allocated storage.</returns>
        /// <exception cref="OverflowException">
        ///     Thrown when the required node storage byte count exceeds the maximum native-sized unsigned integer on a
        ///     32-bit process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required node allocation size exceeds the maximum native-sized signed integer when using
        ///     the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        public static TNode* AllocateNodes<TNode>(int capacity) where TNode : unmanaged
        {
            var bytes = Usize.FromI32Unchecked(capacity) * Usize.FromI32Unchecked(Unsafe.SizeOf<TNode>());
            var alignment = MathHelpers.Max(UnsafeUtilities.AlignOf<TNode>(), UnsafeUtilities.AlignOf<RootData>());
            return (TNode*)NativeMemoryAllocator.AlignedAlloc(bytes, alignment);
        }

        /// <summary>
        ///     Allocates a larger node array and transfers the initialized nodes.
        /// </summary>
        /// <param name="storage">The storage to expand.</param>
        /// <param name="nodeCount">The number of initialized nodes.</param>
        /// <param name="nodeCapacity">The current node capacity.</param>
        /// <param name="requiredCapacity">The required node count.</param>
        /// <typeparam name="TNode">The concrete node layout.</typeparam>
        /// <exception cref="OverflowException">
        ///     Thrown when the required node storage byte count exceeds the maximum native-sized unsigned integer on a
        ///     32-bit process using either the .NET 6 or later built-in native allocator or a custom native allocator.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required node allocation size exceeds the maximum native-sized signed integer when using
        ///     the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void GrowNodes<TNode>(ref TNode* storage, int nodeCount, ref int nodeCapacity, int requiredCapacity) where TNode : unmanaged
        {
            var capacity = Grow(nodeCapacity, requiredCapacity);
            var nodes = AllocateNodes<TNode>(capacity);
            var bytes = Usize.FromI32Unchecked(nodeCount).WrappingMul(Usize.FromI32Unchecked(Unsafe.SizeOf<TNode>()));
            UnsafeUtilities.Copy(ref Unsafe.AsRef<byte>(nodes), ref Unsafe.AsRef<byte>(storage), bytes);
            NativeMemoryAllocator.AlignedFree(storage);
            storage = nodes;
            nodeCapacity = capacity;
        }

        /// <summary>
        ///     Allocates a larger label arena and transfers the written bytes.
        /// </summary>
        /// <param name="labels">The label arena to expand.</param>
        /// <param name="labelBytes">The bytes already written.</param>
        /// <param name="labelCapacity">The current capacity in bytes.</param>
        /// <param name="required">The required number of label bytes.</param>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void GrowLabels(ref byte* labels, int labelBytes, ref int labelCapacity, int required)
        {
            var capacity = Grow(labelCapacity, required);
            var characters = NativeMemoryAllocator.AlignedAlloc<byte>(Usize.FromI32Unchecked(capacity));
            if (labelBytes != 0)
            {
                var bytes = Usize.FromI32Unchecked(labelBytes);
                UnsafeUtilities.Copy(ref Unsafe.AsRef<byte>(characters), ref Unsafe.AsRef<byte>(labels), bytes);
            }

            NativeMemoryAllocator.AlignedFree(labels);
            labels = characters;
            labelCapacity = capacity;
        }

        /// <summary>
        ///     Compares whole UTF-16 code units as unaligned bytes.
        /// </summary>
        /// <param name="stored">The first stored byte.</param>
        /// <param name="key">The first input code unit.</param>
        /// <param name="length">The number of code units to compare.</param>
        /// <returns>Whether the code units match.</returns>
        public static bool EqualsUtf16(ref byte stored, ref char key, int length)
        {
            var bytes = length.WrappingMul(2);
            return MemoryMarshal.CreateReadOnlySpan(ref stored, bytes).SequenceEqual(MemoryMarshal.CreateReadOnlySpan(ref Unsafe.As<char, byte>(ref key), bytes));
        }

        /// <summary>
        ///     Counts the leading matches between a Latin-1 label and UTF-16 input.
        /// </summary>
        /// <param name="stored">The first stored byte.</param>
        /// <param name="key">The first input code unit.</param>
        /// <param name="length">The maximum number of code units to compare.</param>
        /// <returns>The number of equal leading code units.</returns>
        public static int CommonPrefixLatin1(ref byte stored, ref char key, int length)
        {
#if NET5_0_OR_GREATER
            if (Avx2.IsSupported && length >= 16)
                return length >= 64 ? CommonPrefixLatin1Avx2(ref stored, ref key, length) : CommonPrefixLatin1Avx2Short(ref stored, ref key, length);

            if (Sse2.IsSupported && length >= 8 && length < 16)
                return CommonPrefixLatin1Sse2(ref stored, ref key, length);
#else
            if (Vector.IsHardwareAccelerated && Vector<ushort>.Count == 8 && length >= 8 && length < 16)
                return CommonPrefixLatin1Portable128(ref stored, ref key, length);
#endif

            var index = 0;
            if (Vector.IsHardwareAccelerated && length >= Vector<byte>.Count)
            {
                var width = Vector<byte>.Count;
                var half = Vector<ushort>.Count;
                var last = length.WrappingSub(width);
                while (index <= last)
                {
                    var packed = Unsafe.ReadUnaligned<Vector<byte>>(ref Unsafe.AddByteOffset(ref stored, Isize.FromI32Unchecked(index)));
                    Vector.Widen(packed, out var low, out var high);
                    ref var current = ref Unsafe.Add(ref key, Isize.FromI32Unchecked(index));
                    var first = Unsafe.ReadUnaligned<Vector<ushort>>(ref Unsafe.As<char, byte>(ref current));
                    var second = Unsafe.ReadUnaligned<Vector<ushort>>(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref current, Isize.FromI32Unchecked(half))));
                    if (width == 16)
                    {
                        if (((low ^ first) | (high ^ second)) != Vector<ushort>.Zero)
                            break;
                    }
                    else if (!Vector.EqualsAll(low, first) || !Vector.EqualsAll(high, second))
                    {
                        break;
                    }

                    index = index.WrappingAdd(width);
                }
            }

#if NET5_0_OR_GREATER
#if NET7_0_OR_GREATER
            if (!Sse2.IsSupported && Vector128.IsHardwareAccelerated && length.WrappingSub(index) >= 8)
#else
            if (AdvSimd.IsSupported && length.WrappingSub(index) >= 8)
#endif
            {
                var offset = Isize.FromI32Unchecked(index);
                return index.WrappingAdd(CommonPrefixLatin1Vector128(ref Unsafe.AddByteOffset(ref stored, offset), ref Unsafe.Add(ref key, offset), length.WrappingSub(index)));
            }
#endif

            while (index < length && Char.FromU8Unchecked(Unsafe.AddByteOffset(ref stored, Isize.FromI32Unchecked(index))).Equals(Unsafe.Add(ref key, Isize.FromI32Unchecked(index))))
                index = index.WrappingAdd(1);

            return index;
        }

#if !NET5_0_OR_GREATER
        /// <summary>
        ///     Compares short Latin-1 labels using a 128-bit portable vector.
        /// </summary>
        /// <param name="stored">The first stored byte.</param>
        /// <param name="key">The first input code unit.</param>
        /// <param name="length">The number of code units, from eight to fifteen.</param>
        /// <returns>The number of equal leading code units.</returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int CommonPrefixLatin1Portable128(ref byte stored, ref char key, int length)
        {
            var first = MatchLatin1PortableBlock(ref stored, ref key);
            if (first != 8 || length == 8)
                return first;

            var end = length.WrappingSub(8);
            var offset = Isize.FromI32Unchecked(end);
            return end.WrappingAdd(MatchLatin1PortableBlock(ref Unsafe.AddByteOffset(ref stored, offset), ref Unsafe.Add(ref key, offset)));
        }

        /// <summary>
        ///     Locates the first mismatch in eight widened Latin-1 code units.
        /// </summary>
        /// <param name="stored">The first of eight stored bytes.</param>
        /// <param name="key">The first of eight UTF-16 code units.</param>
        /// <returns>The first mismatch index, or eight when all lanes match.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int MatchLatin1PortableBlock(ref byte stored, ref char key)
        {
            var packed = Vector.AsVectorByte(new Vector<ulong>(Unsafe.ReadUnaligned<ulong>(ref stored)));
            Vector.Widen(packed, out var widened, out _);
            var right = Unsafe.ReadUnaligned<Vector<ushort>>(ref Unsafe.As<char, byte>(ref key));
            var difference = Vector.AsVectorUInt64(widened ^ right);
            var lower = difference[0];
            if (lower != 0UL)
                return (BitConverter.IsLittleEndian ? BitOperationsHelpers.TrailingZeroCount(lower) : BitOperationsHelpers.LeadingZeroCount(lower)) >> 4;

            var upper = difference[1];
            var index = (BitConverter.IsLittleEndian ? BitOperationsHelpers.TrailingZeroCount(upper) : BitOperationsHelpers.LeadingZeroCount(upper)) >> 4;
            return 4.WrappingAdd(index);
        }
#endif

        /// <summary>
        ///     Counts matching UTF-16 code units in an unaligned label.
        /// </summary>
        /// <param name="stored">The first stored byte.</param>
        /// <param name="key">The first input code unit.</param>
        /// <param name="length">The maximum number of code units to compare.</param>
        /// <returns>The number of equal leading code units.</returns>
        public static int CommonPrefixUtf16(ref byte stored, ref char key, int length)
        {
#if NET8_0_OR_GREATER
            var bytes = length.WrappingMul(2);
            return MemoryMarshal.CreateReadOnlySpan(ref stored, bytes).CommonPrefixLength(MemoryMarshal.CreateReadOnlySpan(ref Unsafe.As<char, byte>(ref key), bytes)) >> 1;
#else
            var index = 0;
            if (Vector.IsHardwareAccelerated && length >= Vector<ushort>.Count)
            {
                var width = Vector<ushort>.Count;
                var last = length.WrappingSub(width);
                while (index <= last)
                {
                    var byteOffset = index.WrappingMul(2);
                    var left = Unsafe.ReadUnaligned<Vector<ushort>>(ref Unsafe.AddByteOffset(ref stored, Isize.FromI32Unchecked(byteOffset)));
                    var right = Unsafe.ReadUnaligned<Vector<ushort>>(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref key, Isize.FromI32Unchecked(index))));
                    if (!Vector.EqualsAll(left, right))
                        break;

                    index = index.WrappingAdd(width);
                }
            }

            while (index < length && Unsafe.ReadUnaligned<char>(ref Unsafe.AddByteOffset(ref stored, Isize.FromI32Unchecked(index.WrappingMul(2)))).Equals(Unsafe.Add(ref key, Isize.FromI32Unchecked(index))))
                index = index.WrappingAdd(1);

            return index;
#endif
        }

        /// <summary>
        ///     Determines whether every code unit can be stored in one Latin-1 byte.
        /// </summary>
        /// <param name="label">The edge label.</param>
        /// <returns>Whether every code unit can be stored in one Latin-1 byte.</returns>
        public static bool IsLatin1(ReadOnlySpan<char> label)
        {
            var i = 0;
            if (Vector.IsHardwareAccelerated && label.Length >= Vector<ushort>.Count)
            {
                var width = Vector<ushort>.Count;
                var limit = label.Length.WrappingSub(width);
                var max = new Vector<ushort>(U16.FromI32Unchecked(255));
                ref var first = ref MemoryMarshal.GetReference(label);
                for (; i <= limit; i = i.WrappingAdd(width))
                {
                    ref var current = ref Unsafe.Add(ref first, Isize.FromI32Unchecked(i));
                    var block = Unsafe.ReadUnaligned<Vector<ushort>>(ref Unsafe.As<char, byte>(ref current));
                    if (Vector.GreaterThanAny(block, max))
                        return false;
                }
            }

            for (; i < label.Length; i = i.WrappingAdd(1))
            {
                if (U32.FromCharUnchecked(label[i]) > 255U)
                    return false;
            }

            return true;
        }

        /// <summary>
        ///     Packs UTF-16 code units that have already been validated as Latin-1.
        /// </summary>
        /// <param name="label">The validated label.</param>
        /// <param name="target">The first byte of the destination.</param>
        public static void WriteLatin1([MustNotSelfAlias] ReadOnlySpan<char> label, ref byte target)
        {
            var i = 0;
            if (Vector.IsHardwareAccelerated && label.Length >= Vector<byte>.Count)
            {
                var width = Vector<byte>.Count;
                var half = Vector<ushort>.Count;
                var limit = label.Length.WrappingSub(width);
                ref var first = ref MemoryMarshal.GetReference(label);
                for (; i <= limit; i = i.WrappingAdd(width))
                {
                    ref var current = ref Unsafe.Add(ref first, Isize.FromI32Unchecked(i));
                    ref var second = ref Unsafe.Add(ref current, Isize.FromI32Unchecked(half));
                    var low = Unsafe.ReadUnaligned<Vector<ushort>>(ref Unsafe.As<char, byte>(ref current));
                    var high = Unsafe.ReadUnaligned<Vector<ushort>>(ref Unsafe.As<char, byte>(ref second));
                    Unsafe.WriteUnaligned(ref Unsafe.AddByteOffset(ref target, Isize.FromI32Unchecked(i)), Vector.Narrow(low, high));
                }
            }

            for (; i < label.Length; i = i.WrappingAdd(1))
                Unsafe.AddByteOffset(ref target, Isize.FromI32Unchecked(i)) = U8.FromCharUnchecked(label[i]);
        }

        /// <summary>
        ///     Converts a validated stored label length to bytes.
        /// </summary>
        /// <param name="length">The number of UTF-16 code units.</param>
        /// <param name="latin1">Whether the stored label uses one byte per code unit.</param>
        /// <returns>The encoded label size in bytes.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int LabelBytes(int length, bool latin1) => latin1 ? length : length.WrappingMul(2);

        /// <summary>
        ///     The dense-directory pointer overlaid on the unused label fields of the root node.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct RootData
        {
            /// <summary>
            ///     The lazily allocated directory of dense groups.
            /// </summary>
            public DenseDirectory* Directory;
        }

        /// <summary>
        ///     The directory header followed by its inline array of dense groups.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct DenseDirectory
        {
            /// <summary>
            ///     The number of initialized group slots.
            /// </summary>
            public int Count;

            /// <summary>
            ///     The number of group slots reserved after the header.
            /// </summary>
            public int Capacity;

            /// <summary>
            ///     The first slot in the variable-length array after the header.
            /// </summary>
            public DenseGroup First;
        }

        /// <summary>
        ///     A direct table for one high-byte page or the full UTF-16 alphabet.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct DenseGroup
        {
            /// <summary>
            ///     The direct child indices, with zero for an absent edge.
            /// </summary>
            public int* Routes;

            /// <summary>
            ///     The first child of the group in sibling traversal order.
            /// </summary>
            public int Head;

            /// <summary>
            ///     The first UTF-16 code unit in the page, or -1 for a full table.
            /// </summary>
            public int PageBase;
        }

        /// <summary>
        ///     Stores traversal order and live-child information during compaction.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct TrimEntry
        {
            /// <summary>
            ///     An old node index in traversal order, reused to map each new node to its source endpoint.
            /// </summary>
            public int Source;

            /// <summary>
            ///     The child to merge, zero for a dead subtree, -1 for an ordinary retained edge, or -2 minus the selected high byte.
            /// </summary>
            public int Next;
        }

#if NET5_0_OR_GREATER
        /// <summary>
        ///     Checks two 16-code-unit comparisons with one mask before locating a mismatch.
        /// </summary>
        /// <param name="stored">The first stored byte.</param>
        /// <param name="key">The first input code unit.</param>
        /// <param name="length">The maximum number of code units to compare, at least 64.</param>
        /// <returns>The number of equal leading code units.</returns>
        private static int CommonPrefixLatin1Avx2(ref byte stored, ref char key, int length)
        {
            var pairEnd = length.WrappingSub(32);
            var index = 0;
            while (index <= pairEnd)
            {
                var next = index.WrappingAdd(16);
                var first = CompareLatin1Block256(ref Unsafe.AddByteOffset(ref stored, Isize.FromI32Unchecked(index)), ref Unsafe.Add(ref key, Isize.FromI32Unchecked(index)));
                var second = CompareLatin1Block256(ref Unsafe.AddByteOffset(ref stored, Isize.FromI32Unchecked(next)), ref Unsafe.Add(ref key, Isize.FromI32Unchecked(next)));
                var mask = Avx2.MoveMask(Avx2.And(first, second).AsByte());
                if (mask != -1)
                {
                    var firstMask = Avx2.MoveMask(first.AsByte());
                    return firstMask == -1 ? next.WrappingAdd(BitOperationsHelpers.TrailingZeroCount(U32.FromI32Unchecked(~mask)) >> 1) : index.WrappingAdd(BitOperationsHelpers.TrailingZeroCount(U32.FromI32Unchecked(~firstMask)) >> 1);
                }

                index = index.WrappingAdd(32);
            }

            if (index == length)
                return length;

            var end = length.WrappingSub(16);
            if (index < end)
            {
                var first = CompareLatin1Block256(ref Unsafe.AddByteOffset(ref stored, Isize.FromI32Unchecked(index)), ref Unsafe.Add(ref key, Isize.FromI32Unchecked(index)));
                var firstMask = Avx2.MoveMask(first.AsByte());
                if (firstMask != -1)
                    return index.WrappingAdd(BitOperationsHelpers.TrailingZeroCount(U32.FromI32Unchecked(~firstMask)) >> 1);
            }

            var tail = CompareLatin1Block256(ref Unsafe.AddByteOffset(ref stored, Isize.FromI32Unchecked(end)), ref Unsafe.Add(ref key, Isize.FromI32Unchecked(end)));
            var tailMask = Avx2.MoveMask(tail.AsByte());
            return tailMask == -1 ? length : end.WrappingAdd(BitOperationsHelpers.TrailingZeroCount(U32.FromI32Unchecked(~tailMask)) >> 1);
        }

        /// <summary>
        ///     Locates the first mismatch in a short label one AVX2 block at a time.
        /// </summary>
        /// <param name="stored">The first stored byte.</param>
        /// <param name="key">The first input code unit.</param>
        /// <param name="length">The number of code units to compare, from 16 through 63.</param>
        /// <returns>The number of equal leading code units.</returns>
        private static int CommonPrefixLatin1Avx2Short(ref byte stored, ref char key, int length)
        {
            var end = length.WrappingSub(16);
            var index = 0;
            while (index < end)
            {
                var match = CompareLatin1Block256(ref Unsafe.AddByteOffset(ref stored, Isize.FromI32Unchecked(index)), ref Unsafe.Add(ref key, Isize.FromI32Unchecked(index)));
                var mask = Avx2.MoveMask(match.AsByte());
                if (mask != -1)
                    return index.WrappingAdd(BitOperationsHelpers.TrailingZeroCount(U32.FromI32Unchecked(~mask)) >> 1);

                index = index.WrappingAdd(16);
            }

            var tail = CompareLatin1Block256(ref Unsafe.AddByteOffset(ref stored, Isize.FromI32Unchecked(end)), ref Unsafe.Add(ref key, Isize.FromI32Unchecked(end)));
            var tailMask = Avx2.MoveMask(tail.AsByte());
            return tailMask == -1 ? length : end.WrappingAdd(BitOperationsHelpers.TrailingZeroCount(U32.FromI32Unchecked(~tailMask)) >> 1);
        }

        /// <summary>
        ///     Compares 16 UTF-16 code units against zero-extended Latin-1 bytes.
        /// </summary>
        /// <param name="stored">The first of 16 stored bytes.</param>
        /// <param name="key">The first of 16 UTF-16 code units.</param>
        /// <returns>One all-bits-set lane for each equal code unit.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Vector256<short> CompareLatin1Block256(ref byte stored, ref char key)
        {
            var left = Avx2.ConvertToVector256Int16(Unsafe.ReadUnaligned<Vector128<byte>>(ref stored));
            var right = Unsafe.ReadUnaligned<Vector256<short>>(ref Unsafe.As<char, byte>(ref key));
            return Avx2.CompareEqual(left, right);
        }

        /// <summary>
        ///     Checks a short Latin-1 label with up to two overlapping SSE2 comparisons.
        /// </summary>
        /// <param name="stored">The first stored byte.</param>
        /// <param name="key">The first input code unit.</param>
        /// <param name="length">The number of code units, from eight to fifteen.</param>
        /// <returns>The number of equal leading code units.</returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int CommonPrefixLatin1Sse2(ref byte stored, ref char key, int length)
        {
            var first = CompareLatin1Block128(ref stored, ref key);
            if (first != 65535)
                return BitOperationsHelpers.TrailingZeroCount(U32.FromI32Unchecked(~first)) >> 1;

            if (length == 8)
                return length;

            var end = length.WrappingSub(8);
            var tail = CompareLatin1Block128(ref Unsafe.AddByteOffset(ref stored, Isize.FromI32Unchecked(end)), ref Unsafe.Add(ref key, Isize.FromI32Unchecked(end)));
            return tail == 65535 ? length : end.WrappingAdd(BitOperationsHelpers.TrailingZeroCount(U32.FromI32Unchecked(~tail)) >> 1);
        }

        /// <summary>
        ///     Compares eight UTF-16 code units against zero-extended Latin-1 bytes.
        /// </summary>
        /// <param name="stored">The first of eight stored bytes.</param>
        /// <param name="key">The first of eight UTF-16 code units.</param>
        /// <returns>A mask with two set bits for each equal code unit.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int CompareLatin1Block128(ref byte stored, ref char key)
        {
            var packed = Vector128.CreateScalar(Unsafe.ReadUnaligned<ulong>(ref stored)).AsByte();
            var left = Sse2.UnpackLow(packed, Vector128<byte>.Zero).AsInt16();
            var right = Unsafe.ReadUnaligned<Vector128<short>>(ref Unsafe.As<char, byte>(ref key));
            return Sse2.MoveMask(Sse2.CompareEqual(left, right).AsByte());
        }

        /// <summary>
        ///     Compares eight code units at a time, ending with a full block within the label.
        /// </summary>
        /// <param name="stored">The first stored byte.</param>
        /// <param name="key">The first input code unit.</param>
        /// <param name="length">The number of code units to compare, at least eight.</param>
        /// <returns>The number of equal leading code units.</returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int CommonPrefixLatin1Vector128(ref byte stored, ref char key, int length)
        {
            var end = length.WrappingSub(8);
            var index = 0;
            while (index < end)
            {
                var offset = Isize.FromI32Unchecked(index);
                var matched = MatchLatin1Block128(ref Unsafe.AddByteOffset(ref stored, offset), ref Unsafe.Add(ref key, offset));
                if (matched != 8)
                    return index.WrappingAdd(matched);

                index = index.WrappingAdd(8);
            }

            var tail = Isize.FromI32Unchecked(end);
            return end.WrappingAdd(MatchLatin1Block128(ref Unsafe.AddByteOffset(ref stored, tail), ref Unsafe.Add(ref key, tail)));
        }

        /// <summary>
        ///     Counts matching code units within one block of zero-extended Latin-1 bytes.
        /// </summary>
        /// <param name="stored">The first of eight stored bytes.</param>
        /// <param name="key">The first of eight UTF-16 code units.</param>
        /// <returns>The first mismatch index, or eight when all lanes match.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int MatchLatin1Block128(ref byte stored, ref char key)
        {
            var packed = Vector128.CreateScalar(Unsafe.ReadUnaligned<ulong>(ref stored)).AsByte();
            var right = Unsafe.ReadUnaligned<Vector128<ushort>>(ref Unsafe.As<char, byte>(ref key));

#if NET7_0_OR_GREATER
#if NET8_0_OR_GREATER
            var left = Vector128.WidenLower(packed);
#else
            var left = Vector128.Widen(packed).Lower;
#endif

            var equal = Vector128.Equals(left, right);
            return BitOperationsHelpers.TrailingZeroCount(~equal.AsByte().ExtractMostSignificantBits()) >> 1;
#else
            var widened = AdvSimd.ZeroExtendWideningLower(packed.GetLower());
            var difference = AdvSimd.Xor(widened, right).AsUInt64();
            var lower = difference.GetLower().ToScalar();
            if (lower != 0UL)
                return (BitConverter.IsLittleEndian ? BitOperationsHelpers.TrailingZeroCount(lower) : BitOperationsHelpers.LeadingZeroCount(lower)) >> 4;

            var upper = difference.GetUpper().ToScalar();
            var index = (BitConverter.IsLittleEndian ? BitOperationsHelpers.TrailingZeroCount(upper) : BitOperationsHelpers.LeadingZeroCount(upper)) >> 4;
            return 4.WrappingAdd(index);
#endif
        }
#endif
    }
}