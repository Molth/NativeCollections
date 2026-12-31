using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using static NativeCollections.StringRadixHelpers;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Represents a set of ordinal UTF-16 keys stored in a compressed radix tree.
    /// </summary>
    /// <remarks>
    ///     Keys are compared by their UTF-16 code units.
    ///     An empty span denotes the empty key; a null string
    ///     converted to a span is therefore also the empty key.
    ///     <para>
    ///         Common key prefixes share tree paths. Labels use Latin-1 bytes when all code units fit;
    ///         otherwise they use native-endian UTF-16 bytes. Splitting a label preserves its encoding.
    ///         Key membership is stored in the node.
    ///     </para>
    ///     <para>Its storage and routing policies are:</para>
    ///     <list type="bullet">
    ///         <item>
    ///             <description>Nodes with at most 16 child edges search their sibling chain.</description>
    ///         </item>
    ///         <item>
    ///             <description>Nodes with 17 through 8191 child edges use the shared hash index.</description>
    ///         </item>
    ///         <item>
    ///             <description>
    ///                 At eligible fan-outs from 64 through 511, a 256-entry direct table handles a high-byte
    ///                 page when at least 48 edges form a strict majority; other edges remain hashed.
    ///             </description>
    ///         </item>
    ///         <item>
    ///             <description>
    ///                 Nodes with at least 8192 child edges use a direct table indexed by the complete UTF-16 code
    ///                 unit.
    ///             </description>
    ///         </item>
    ///         <item>
    ///             <description>
    ///                 Removed paths remain until <see cref="Clear" /> or
    ///                 <see cref="TrimExcess" />.
    ///             </description>
    ///         </item>
    ///     </list>
    ///     <para>Implementation by OpenAI Codex.</para>
    ///     <para>
    ///         Vector comparison reference:
    ///         <see href="https://sourceware.org/pipermail/glibc-cvs/2021q2/073156.html">glibc AVX2 memcmp</see>.
    ///     </para>
    /// </remarks>
    [StructLayout(LayoutKind.Sequential)]
    [UnsafeCollection(FromType.None)]
    public unsafe struct UnsafeStringRadixHashSet : IIsCreated, IDisposable, IEquatable<UnsafeStringRadixHashSet>
    {
        /// <summary>
        ///     The bit marking a direct table. The remaining bits store the page fanout or zero for a full table.
        /// </summary>
        private const int DIRECT = 1 << 13;

        /// <summary>
        ///     The first packed routing state whose fanout uses the shared hash.
        /// </summary>
        private const int HASH_ROUTING = (INDEX_THRESHOLD + 1) << 2;

        /// <summary>
        ///     The first packed routing state backed by a direct table.
        /// </summary>
        private const int DIRECT_ROUTING = DIRECT << 2;

        /// <summary>
        ///     The first packed routing state backed by a single page.
        /// </summary>
        private const int PAGE_ROUTING = (DIRECT + 1) << 2;

        /// <summary>
        ///     The native node array.
        /// </summary>
        private Node* _nodes;

        /// <summary>
        ///     The lazily allocated hash index for child edges not routed by a direct table.
        /// </summary>
        private UnsafeDictionary<ulong, int> _edgeIndex;

        /// <summary>
        ///     The native byte array containing encoded edge labels.
        /// </summary>
        private byte* _labels;

        /// <summary>
        ///     The number of initialized nodes, including the root.
        /// </summary>
        private int _nodeCount;

        /// <summary>
        ///     The capacity of the node array.
        /// </summary>
        private int _nodeCapacity;

        /// <summary>
        ///     The number of bytes used in the label array, including retained removed paths.
        /// </summary>
        private int _labelBytes;

        /// <summary>
        ///     The capacity of the label array, in bytes.
        /// </summary>
        private int _labelCapacity;

        /// <summary>
        ///     The number of live entries.
        /// </summary>
        private int _count;

        /// <summary>
        ///     Initializes the set with its allocated root and node storage.
        /// </summary>
        /// <param name="nodes">The allocation containing the initialized root.</param>
        /// <param name="capacity">The number of nodes the allocation can hold.</param>
        private UnsafeStringRadixHashSet(Node* nodes, int capacity)
        {
            this = default;
            _nodes = nodes;
            _nodeCount = 1;
            _nodeCapacity = capacity;
        }

        /// <summary>
        ///     Creates a new instance of the class with the specified initial capacity.
        /// </summary>
        /// <param name="capacity">
        ///     The initial number of nodes that the instance can hold, including the root node. Must be non-negative.
        /// </param>
        /// <returns>An unsafe string radix hash set with the specified initial capacity.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="capacity" /> is negative.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required node storage byte count exceeds the maximum native-sized unsigned integer on a
        ///     32-bit process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required node allocation size exceeds the maximum native-sized signed integer when using
        ///     the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <remarks>
        ///     The requested capacity is clamped to a minimum of 2 and includes the root node.
        /// </remarks>
        public static UnsafeStringRadixHashSet Create(int capacity)
        {
            ThrowHelpers.ThrowIfNegative(capacity, ExceptionArgument.capacity);
            var size = Math.Max(capacity, 2);
            var nodes = AllocateNodes<Node>(size);
            Unsafe.AsRef<Node>(nodes) = default;
            return new UnsafeStringRadixHashSet(nodes, size);
        }

        /// <summary>
        ///     Gets a value that indicates whether this has been allocated or initialized.
        /// </summary>
        public readonly bool IsCreated => _nodes != null;

        /// <summary>
        ///     Gets the number of elements contained in this.
        /// </summary>
        public readonly int Count => _count;

        /// <summary>
        ///     Gets a value that indicates whether this is empty.
        /// </summary>
        public readonly bool IsEmpty => _count == 0;

        /// <summary>
        ///     Adds the specified key to this set.
        /// </summary>
        /// <param name="key">The key to add.</param>
        /// <returns><see langword="true" /> if the key was added; otherwise, <see langword="false" />.</returns>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a node count greater than <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a node storage byte count greater than the maximum native-sized
        ///     unsigned integer on a 32-bit process using either the .NET 6 or later built-in native allocator or a
        ///     custom native allocator.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a node allocation size greater than the maximum native-sized
        ///     signed integer when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a
        ///     32-bit process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a child-edge index storage size greater than the maximum native-sized
        ///     value.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a label allocation size greater than the maximum native-sized
        ///     signed integer when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a
        ///     32-bit process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires an encoded label size greater than <see cref="int.MaxValue" /> bytes.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a total label storage size greater than <see cref="int.MaxValue" /> bytes.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Add(ReadOnlySpan<char> key) => Insert(key);

        /// <summary>
        ///     Determines whether this set contains the specified key.
        /// </summary>
        /// <param name="key">The key to locate.</param>
        /// <returns><see langword="true" /> if the set contains the key; otherwise, <see langword="false" />.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly bool Contains(ReadOnlySpan<char> key)
        {
            ref var node = ref FindNode(key);
            return !Unsafe.IsNullRef(ref node) && node.HasKey;
        }

        /// <summary>
        ///     Removes the specified key from this set.
        /// </summary>
        /// <param name="key">The key to remove.</param>
        /// <returns><see langword="true" /> if the key was removed; otherwise, <see langword="false" />.</returns>
        /// <remarks>
        ///     The key path is retained until <see cref="Clear" /> or <see cref="TrimExcess" />.
        /// </remarks>
        public bool Remove(ReadOnlySpan<char> key)
        {
            ref var node = ref FindNode(key);
            if (Unsafe.IsNullRef(ref node) || !node.HasKey)
                return false;

            node.HasKey = false;
            _count = _count.WrappingSub(1);
            return true;
        }

        /// <summary>
        ///     Clears the contents of this.
        /// </summary>
        public void Clear()
        {
            _edgeIndex.Clear();
            ref var root = ref Unsafe.AsRef<Node>(_nodes);
            var directory = Unsafe.As<Node, RootData>(ref root).Directory;
            if (directory != null)
                FreeDenseDirectory(directory);

            root = default;
            _nodeCount = 1;
            _labelBytes = 0;
            _count = 0;
        }

        /// <summary>
        ///     Releases unused storage and discards paths that no longer lead to a live entry.
        /// </summary>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <remarks>
        ///     Adjacent labels along a path are merged when they use the same encoding and the intermediate
        ///     node represents no key and has no other surviving children.
        /// </remarks>
        public void TrimExcess()
        {
            if (_count == 0)
            {
                var empty = Create(2);
                Dispose();
                this = empty;
                return;
            }

            var plan = NativeMemoryAllocator.AlignedAlloc<TrimEntry>(Usize.FromI32Unchecked(_nodeCount));
            PlanTrim(plan, out var nodes, out var bytes, out var indexedEdges);

            var replacement = Create(nodes);
            replacement.EnsureLabelCapacity(bytes);
            if (indexedEdges != 0)
                replacement._edgeIndex = UnsafeDictionary<ulong, int>.Create(indexedEdges);

            CopyLiveTree(plan, ref replacement);
            replacement._count = _count;
            NativeMemoryAllocator.AlignedFree(plan);
            Dispose();
            this = replacement;
        }

        /// <summary>
        ///     Records parents before children, then scans backward to plan the live tree.
        /// </summary>
        /// <param name="plan">Scratch storage indexed by traversal position and source node index.</param>
        /// <param name="nodes">The number of destination nodes, including the root.</param>
        /// <param name="bytes">The number of bytes needed for the surviving label slices.</param>
        /// <param name="indexedEdges">The number of surviving child edges whose chains require an index.</param>
        private readonly void PlanTrim(TrimEntry* plan, out int nodes, out int bytes, out int indexedEdges)
        {
            ref var entries = ref Unsafe.AsRef<TrimEntry>(plan);
            ref var sourceNodes = ref Unsafe.AsRef<Node>(_nodes);
            entries.Source = 0;
            var end = 1;
            for (var i = 0; i < end; i = i.WrappingAdd(1))
            {
                var source = Unsafe.Add(ref entries, Isize.FromI32Unchecked(i)).Source;
                var child = FirstChild(ref Unsafe.Add(ref sourceNodes, Isize.FromI32Unchecked(source)));
                for (; child != 0; child = Unsafe.Add(ref sourceNodes, Isize.FromI32Unchecked(child)).Sibling)
                {
                    Unsafe.Add(ref entries, Isize.FromI32Unchecked(end)).Source = child;
                    end = end.WrappingAdd(1);
                }
            }

            nodes = 1;
            bytes = 0;
            indexedEdges = 0;
            while (end != 0)
            {
                end = end.WrappingSub(1);
                var source = Unsafe.Add(ref entries, Isize.FromI32Unchecked(end)).Source;
                ref var entry = ref Unsafe.Add(ref entries, Isize.FromI32Unchecked(source));
                ref var node = ref Unsafe.Add(ref sourceNodes, Isize.FromI32Unchecked(source));
                var liveChild = 0;
                var count = 0;
                for (var child = FirstChild(ref node); child != 0; child = Unsafe.Add(ref sourceNodes, Isize.FromI32Unchecked(child)).Sibling)
                {
                    if (Unsafe.Add(ref entries, Isize.FromI32Unchecked(child)).Next == 0)
                        continue;

                    liveChild = child;
                    count = count.WrappingAdd(1);
                }

                if (!node.HasKey && count == 0)
                {
                    entry.Next = 0;
                    continue;
                }

                var retained = -1;
                if (count > INDEX_THRESHOLD && count < DENSE_THRESHOLD)
                {
                    var localCount = 0;
                    if (count >= PAGE_THRESHOLD && count < PAGE_MAX_FANOUT)
                    {
                        var page = SelectPage(ref sourceNodes, FirstChild(ref node), count, plan, -1, out localCount);
                        if (page >= 0)
                            retained = (-2).WrappingSub(page);
                    }

                    indexedEdges = indexedEdges.WrappingAdd(count.WrappingSub(localCount));
                }

                if (source == 0)
                {
                    entry.Next = retained;
                    continue;
                }

                bytes = bytes.WrappingAdd(LabelBytes(node.Length, node.Latin1));
                if (!node.HasKey && count == 1 && node.Latin1 == Unsafe.Add(ref sourceNodes, Isize.FromI32Unchecked(liveChild)).Latin1)
                {
                    entry.Next = liveChild;
                }
                else
                {
                    entry.Next = retained;
                    nodes = nodes.WrappingAdd(1);
                }
            }
        }

        /// <summary>
        ///     Copies the live topology, labels, and membership into the reserved replacement storage.
        /// </summary>
        /// <param name="plan">The live state and the destination-to-source traversal queue.</param>
        /// <param name="target">The replacement set.</param>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        private readonly void CopyLiveTree(TrimEntry* plan, [MustNotSelfAlias] ref UnsafeStringRadixHashSet target)
        {
            ref var entries = ref Unsafe.AsRef<TrimEntry>(plan);
            ref var sourceNodes = ref Unsafe.AsRef<Node>(_nodes);
            ref var targetNodes = ref Unsafe.AsRef<Node>(target._nodes);
            entries.Source = 0;
            targetNodes.HasKey = sourceNodes.HasKey;
            for (var i = 0; i < target._nodeCount; i = i.WrappingAdd(1))
            {
                ref var parent = ref Unsafe.Add(ref targetNodes, Isize.FromI32Unchecked(i));
                var source = Unsafe.Add(ref entries, Isize.FromI32Unchecked(i)).Source;
                var tail = 0;
                var count = 0;
                for (var child = FirstChild(ref Unsafe.Add(ref sourceNodes, Isize.FromI32Unchecked(source))); child != 0; child = Unsafe.Add(ref sourceNodes, Isize.FromI32Unchecked(child)).Sibling)
                {
                    if (Unsafe.Add(ref entries, Isize.FromI32Unchecked(child)).Next == 0)
                        continue;

                    var next = target._nodeCount;
                    target._nodeCount = next.WrappingAdd(1);
                    var endpoint = CopyLiveEdge(plan, child, ref target, next);
                    Unsafe.Add(ref entries, Isize.FromI32Unchecked(next)).Source = endpoint;

                    if (tail == 0)
                        parent.Child = next;
                    else
                        Unsafe.Add(ref targetNodes, Isize.FromI32Unchecked(tail)).Sibling = next;

                    tail = next;
                    count = count.WrappingAdd(1);
                }

                var route = Unsafe.Add(ref entries, Isize.FromI32Unchecked(source)).Next;
                if (count >= DENSE_THRESHOLD || route < -1)
                {
                    var page = route < -1 ? (-2).WrappingSub(route) : -1;
                    var group = AllocateDenseGroup(ref Unsafe.As<Node, RootData>(ref targetNodes), page);
                    target.BuildDirectGroup(ref parent, group, count, false, null);
                }
                else
                {
                    if (count > INDEX_THRESHOLD)
                        target.IndexChildren(ref parent);

                    parent.ChildState = U16.FromI32Unchecked(count);
                }
            }
        }

        /// <summary>
        ///     Copies an incoming edge and any consecutive labels that can be merged into it.
        /// </summary>
        /// <param name="plan">The live state of each source node.</param>
        /// <param name="source">The first source node of the edge.</param>
        /// <param name="target">The replacement set.</param>
        /// <param name="destination">The destination node index.</param>
        /// <returns>The source node at the end of the copied edge.</returns>
        private readonly int CopyLiveEdge(TrimEntry* plan, int source, [MustNotSelfAlias] ref UnsafeStringRadixHashSet target, int destination)
        {
            ref var sourceNodes = ref Unsafe.AsRef<Node>(_nodes);
            ref var sourceLabels = ref Unsafe.AsRef<byte>(_labels);
            ref var targetLabels = ref Unsafe.AsRef<byte>(target._labels);
            ref var entries = ref Unsafe.AsRef<TrimEntry>(plan);
            ref var edge = ref Unsafe.Add(ref sourceNodes, Isize.FromI32Unchecked(source));
            var offset = target._labelBytes;
            var position = offset;
            var first = edge.First;
            var latin1 = edge.Latin1;
            var runStart = edge.Offset;
            var runEnd = runStart.WrappingAdd(LabelBytes(edge.Length, latin1));
            var next = Unsafe.Add(ref entries, Isize.FromI32Unchecked(source)).Next;
            while (next > 0)
            {
                source = next;
                edge = ref Unsafe.Add(ref sourceNodes, Isize.FromI32Unchecked(source));
                if (edge.Offset != runEnd)
                {
                    var bytes = runEnd.WrappingSub(runStart);
                    UnsafeUtilities.Copy(ref Unsafe.AddByteOffset(ref targetLabels, Isize.FromI32Unchecked(position)), ref Unsafe.AddByteOffset(ref sourceLabels, Isize.FromI32Unchecked(runStart)), Usize.FromI32Unchecked(bytes));
                    position = position.WrappingAdd(bytes);
                    runStart = edge.Offset;
                }

                runEnd = edge.Offset.WrappingAdd(LabelBytes(edge.Length, latin1));
                next = Unsafe.Add(ref entries, Isize.FromI32Unchecked(source)).Next;
            }

            var lastBytes = runEnd.WrappingSub(runStart);
            UnsafeUtilities.Copy(ref Unsafe.AddByteOffset(ref targetLabels, Isize.FromI32Unchecked(position)), ref Unsafe.AddByteOffset(ref sourceLabels, Isize.FromI32Unchecked(runStart)), Usize.FromI32Unchecked(lastBytes));
            target._labelBytes = position.WrappingAdd(lastBytes);
            var labelBytes = target._labelBytes.WrappingSub(offset);
            Unsafe.Add(ref Unsafe.AsRef<Node>(target._nodes), Isize.FromI32Unchecked(destination)) = Node.Create(offset, latin1 ? labelBytes : labelBytes >> 1, first, latin1, edge.HasKey);
            return source;
        }

        /// <summary>
        ///     Performs application-defined tasks associated with
        ///     freeing, releasing, or resetting unmanaged resources.
        /// </summary>
        public readonly void Dispose()
        {
            if (_nodes != null)
            {
                var directory = Unsafe.As<Node, RootData>(ref Unsafe.AsRef<Node>(_nodes)).Directory;
                if (directory != null)
                    FreeDenseDirectory(directory);
            }

            _edgeIndex.Dispose();
            NativeMemoryAllocator.AlignedFree(_labels);
            NativeMemoryAllocator.AlignedFree(_nodes);
        }

        /// <summary>
        ///     Follows the edge labels of an ordinal key to its terminal node.
        /// </summary>
        /// <param name="key">The key to locate.</param>
        /// <returns>A reference to the terminal node, or a null reference if the path is absent.</returns>
        private readonly ref Node FindNode(ReadOnlySpan<char> key)
        {
            if (_count == 0)
                return ref Unsafe.NullRef<Node>();

            ref var input = ref MemoryMarshal.GetReference(key);
            ref var nodes = ref Unsafe.AsRef<Node>(_nodes);
            ref var parent = ref nodes;
            var remaining = key.Length;
            while (remaining != 0)
            {
                var child = FindChild(ref nodes, ref parent, input);
                if (child == 0)
                    return ref Unsafe.NullRef<Node>();

                ref var edge = ref Unsafe.Add(ref nodes, Isize.FromI32Unchecked(child));
                var length = edge.Length;
                remaining = remaining.WrappingSub(length);
                if (remaining < 0 || (remaining != 0 && edge.Child == 0) || (length > 1 && !EqualsLabel(ref edge, ref input, length.WrappingSub(1))))
                    return ref Unsafe.NullRef<Node>();

                parent = ref edge;
                input = ref Unsafe.Add(ref input, Isize.FromI32Unchecked(length));
            }

            return ref parent;
        }

        /// <summary>
        ///     Finds a child in the sibling chain or its index.
        /// </summary>
        /// <param name="nodes">The first node in storage.</param>
        /// <param name="node">The parent node.</param>
        /// <param name="character">The first code unit to match.</param>
        /// <returns>The child node index or zero.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private readonly int FindChild(ref Node nodes, ref Node node, char character)
        {
            var child = node.Child;
            var routing = I32.FromU16Unchecked(node.Routing);
            if (routing >= HASH_ROUTING)
            {
                if (routing >= DIRECT_ROUTING)
                {
                    var directory = Unsafe.As<Node, RootData>(ref nodes).Directory;
                    ref var group = ref Unsafe.Add(ref Unsafe.AsRef<DenseDirectory>(directory).First, Isize.FromI32Unchecked(child.WrappingSub(1)));
                    var unit = I32.FromCharUnchecked(character);
                    if (routing < PAGE_ROUTING)
                        return Unsafe.Add(ref Unsafe.AsRef<int>(group.Routes), Isize.FromI32Unchecked(unit));

                    var offset = unit.WrappingSub(group.PageBase);
                    if (U32.FromI32Unchecked(offset) < 256U)
                        return Unsafe.Add(ref Unsafe.AsRef<int>(group.Routes), Isize.FromI32Unchecked(offset));

                    if (!_edgeIndex.IsCreated)
                        return 0;

                    child = group.Head;
                }

                return _edgeIndex.TryGetValue(EdgeKey(child, character), out var indexed) ? indexed : 0;
            }

            while (child != 0)
            {
                ref var edge = ref Unsafe.Add(ref nodes, Isize.FromI32Unchecked(child));
                if (edge.First.Equals(character))
                    return child;

                child = edge.Sibling;
            }

            return 0;
        }

        /// <summary>
        ///     Gets the head of the sibling chain used to enumerate a node's children.
        /// </summary>
        /// <param name="node">The parent node.</param>
        /// <returns>The first child node index or zero.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private readonly int FirstChild(ref Node node)
        {
            if (I32.FromU16Unchecked(node.Routing) < DIRECT_ROUTING)
                return node.Child;

            var directory = Unsafe.As<Node, RootData>(ref Unsafe.AsRef<Node>(_nodes)).Directory;
            return Unsafe.Add(ref Unsafe.AsRef<DenseDirectory>(directory).First, Isize.FromI32Unchecked(node.Child.WrappingSub(1))).Head;
        }

        /// <summary>
        ///     Builds the selected direct table and moves or indexes the corresponding edges.
        /// </summary>
        /// <param name="parent">The parent whose children already form a sibling chain.</param>
        /// <param name="index">The reserved direct group index.</param>
        /// <param name="count">The number of children when using a single page.</param>
        /// <param name="migrate">Whether affected entries must be removed from the current hash index.</param>
        /// <param name="expanded">A full table replacing the current group's page, or null.</param>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private void BuildDirectGroup(ref Node parent, int index, int count, bool migrate, int* expanded)
        {
            ref var nodes = ref Unsafe.AsRef<Node>(_nodes);
            var directory = Unsafe.As<Node, RootData>(ref nodes).Directory;
            ref var group = ref Unsafe.Add(ref Unsafe.AsRef<DenseDirectory>(directory).First, Isize.FromI32Unchecked(index.WrappingSub(1)));
            var head = FirstChild(ref parent);
            var previousPage = -1;
            if (expanded != null)
            {
                previousPage = group.PageBase;
                NativeMemoryAllocator.AlignedFree(group.Routes);
                group.Routes = expanded;
                group.PageBase = -1;
            }

            group.Head = head;
            var pageBase = group.PageBase;
            ref var routes = ref Unsafe.AsRef<int>(group.Routes);
            for (var child = head; child != 0;)
            {
                ref var edge = ref Unsafe.Add(ref nodes, Isize.FromI32Unchecked(child));
                var unit = I32.FromCharUnchecked(edge.First);
                var offset = pageBase < 0 ? unit : unit.WrappingSub(pageBase);
                if (pageBase < 0 || U32.FromI32Unchecked(offset) < 256U)
                {
                    Unsafe.Add(ref routes, Isize.FromI32Unchecked(offset)) = child;
                    if (migrate && (previousPage < 0 || U32.FromI32Unchecked(unit.WrappingSub(previousPage)) >= 256U))
                        _edgeIndex.Remove(EdgeKey(head, edge.First));
                }
                else if (!migrate)
                {
                    _edgeIndex.Add(EdgeKey(head, edge.First), child);
                }

                child = edge.Sibling;
            }

            parent.Child = index;
            parent.ChildState = U16.FromI32Unchecked(pageBase < 0 ? DIRECT : DIRECT | count);
            if (migrate && _edgeIndex.Count == 0)
            {
                _edgeIndex.Dispose();
                _edgeIndex = default;
            }
        }

        /// <summary>
        ///     Selects a page by majority vote and verifies its occupancy with a second pass.
        /// </summary>
        /// <param name="nodes">The first node in storage.</param>
        /// <param name="head">The head of the sibling chain.</param>
        /// <param name="count">The total number of children being considered.</param>
        /// <param name="plan">The compaction plan for excluding dead children, or null.</param>
        /// <param name="incomingPage">The high byte of a pending insertion, or -1.</param>
        /// <param name="localCount">The number of edges covered by the selected page, or zero.</param>
        /// <returns>The selected high byte, or -1 if the fanout should remain hashed.</returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int SelectPage(ref Node nodes, int head, int count, TrimEntry* plan, int incomingPage, out int localCount)
        {
            var votes = incomingPage < 0 ? 0 : 1;
            var candidate = incomingPage;
            ref var entries = ref Unsafe.AsRef<TrimEntry>(plan);
            for (var child = head; child != 0;)
            {
                ref var edge = ref Unsafe.Add(ref nodes, Isize.FromI32Unchecked(child));
                if (plan == null || Unsafe.Add(ref entries, Isize.FromI32Unchecked(child)).Next != 0)
                {
                    var page = I32.FromCharUnchecked(edge.First) >> 8;
                    if (votes == 0)
                        candidate = page;

                    votes = votes.WrappingAdd(page == candidate ? 1 : -1);
                }

                child = edge.Sibling;
            }

            if (votes == 0)
            {
                localCount = 0;
                return -1;
            }

            localCount = incomingPage == candidate ? 1 : 0;
            for (var child = head; child != 0;)
            {
                ref var edge = ref Unsafe.Add(ref nodes, Isize.FromI32Unchecked(child));
                if (I32.FromCharUnchecked(edge.First) >> 8 == candidate && (plan == null || Unsafe.Add(ref entries, Isize.FromI32Unchecked(child)).Next != 0))
                    localCount = localCount.WrappingAdd(1);

                child = edge.Sibling;
            }

            if (localCount >= PAGE_MIN_EDGES && localCount > count >> 1)
                return candidate;

            localCount = 0;
            return -1;
        }

        /// <summary>
        ///     Registers every child of a wide node under the stable first child index.
        /// </summary>
        /// <param name="parent">The parent whose index capacity has already been reserved.</param>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        private void IndexChildren(ref Node parent)
        {
            ref var nodes = ref Unsafe.AsRef<Node>(_nodes);
            var first = parent.Child;
            var child = first;
            while (child != 0)
            {
                ref var edge = ref Unsafe.Add(ref nodes, Isize.FromI32Unchecked(child));
                _edgeIndex.Add(EdgeKey(first, edge.First), child);
                child = edge.Sibling;
            }
        }

        /// <summary>
        ///     Inserts a key when it is absent.
        /// </summary>
        /// <param name="key">The key to insert.</param>
        /// <returns>Whether a new entry was inserted.</returns>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a node count greater than <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a node storage byte count greater than the maximum native-sized
        ///     unsigned integer on a 32-bit process using either the .NET 6 or later built-in native allocator or a
        ///     custom native allocator.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a node allocation size greater than the maximum native-sized
        ///     signed integer when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a
        ///     32-bit process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a child-edge index storage size greater than the maximum native-sized
        ///     value.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a label allocation size greater than the maximum native-sized
        ///     signed integer when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a
        ///     32-bit process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires an encoded label size greater than <see cref="int.MaxValue" /> bytes.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when inserting a new key requires a total label storage size greater than <see cref="int.MaxValue" /> bytes.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        private bool Insert([MustNotSelfAlias] ReadOnlySpan<char> key)
        {
            ref var nodes = ref Unsafe.AsRef<Node>(_nodes);
            ref var input = ref MemoryMarshal.GetReference(key);
            var current = 0;
            var position = 0;
            while (position < key.Length)
            {
                var child = FindChild(ref nodes, ref Unsafe.Add(ref nodes, Isize.FromI32Unchecked(current)), Unsafe.Add(ref input, Isize.FromI32Unchecked(position)));
                if (child == 0)
                {
                    AddLeaf(current, key.Slice(position));
                    return true;
                }

                ref var edge = ref Unsafe.Add(ref nodes, Isize.FromI32Unchecked(child));
                var remaining = key.Length.WrappingSub(position);
                var limit = Math.Min(edge.Length, remaining);
                ref var remainingInput = ref Unsafe.Add(ref input, Isize.FromI32Unchecked(position));
                var common = limit == 1 ? 1 : CommonPrefix(ref edge, ref remainingInput, limit);
                position = position.WrappingAdd(common);
                if (common != edge.Length)
                {
                    SplitEdge(child, common, key.Slice(position));
                    return true;
                }

                current = child;
            }

            ref var terminal = ref Unsafe.Add(ref nodes, Isize.FromI32Unchecked(current));
            if (terminal.HasKey)
                return false;

            terminal.HasKey = true;
            _count = _count.WrappingAdd(1);
            return true;
        }

        /// <summary>
        ///     Appends the unmatched remainder of a key as a new child edge.
        /// </summary>
        /// <param name="parentIndex">The node under which to add the edge.</param>
        /// <param name="label">The unmatched key suffix.</param>
        /// <exception cref="OverflowException">
        ///     Thrown when the required node count exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required node storage byte count exceeds the maximum native-sized unsigned integer on a
        ///     32-bit process using either the .NET 6 or later built-in native allocator or a custom native allocator.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required node allocation size exceeds the maximum native-sized signed integer when using
        ///     the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required index storage size exceeds the maximum native-sized value.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the encoded label size exceeds <see cref="int.MaxValue" /> bytes.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when total label storage size exceeds <see cref="int.MaxValue" /> bytes.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required label allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        private void AddLeaf(int parentIndex, [MustNotSelfAlias] ReadOnlySpan<char> label)
        {
            var index = _nodeCount;
            EnsureNodes(_nodeCount + 1);
            ref var parent = ref Unsafe.Add(ref Unsafe.AsRef<Node>(_nodes), Isize.FromI32Unchecked(parentIndex));
            var state = I32.FromU16Unchecked(parent.ChildState);
            var stateCount = state & ~DIRECT;
            var head = parent.Child;
            var character = label[0];
            var code = I32.FromCharUnchecked(character);
            var routeOffset = code;
            ref var group = ref Unsafe.NullRef<DenseGroup>();
            var direct = state == DIRECT;
            if (state >= DIRECT)
            {
                var directory = Unsafe.As<Node, RootData>(ref Unsafe.AsRef<Node>(_nodes)).Directory;
                group = ref Unsafe.Add(ref Unsafe.AsRef<DenseDirectory>(directory).First, Isize.FromI32Unchecked(head.WrappingSub(1)));
                head = group.Head;
                if (!direct)
                {
                    routeOffset = code.WrappingSub(group.PageBase);
                    direct = U32.FromI32Unchecked(routeOffset) < 256U;
                }
            }

            var growFull = stateCount == LAST_HASHED_COUNT;
            if (!direct && stateCount >= INDEX_THRESHOLD && !growFull)
                EnsureIndexCapacity(ref _edgeIndex, stateCount == INDEX_THRESHOLD ? INDEX_THRESHOLD + 1 : 1);

            var offset = AppendLabel(label, out var latin1);
            ref var nodes = ref Unsafe.AsRef<Node>(_nodes);
            var nextCount = stateCount.WrappingAdd(1);
            var promoted = 0;
            int* expanded = null;
            if (growFull)
            {
                if (state < DIRECT)
                    promoted = AllocateDenseGroup(ref Unsafe.As<Node, RootData>(ref nodes), -1);
                else
                    expanded = NativeMemoryAllocator.AlignedAllocZeroed<int>(Usize.FromI32Unchecked(UTF16_CODE_UNITS));
            }
            else if (state < DIRECT && nextCount >= PAGE_THRESHOLD && nextCount < PAGE_MAX_FANOUT && (nextCount & stateCount) == 0)
            {
                var page = SelectPage(ref nodes, head, nextCount, null, code >> 8, out _);
                if (page >= 0)
                    promoted = AllocateDenseGroup(ref Unsafe.As<Node, RootData>(ref nodes), page);
            }

            ref var leaf = ref Unsafe.Add(ref nodes, Isize.FromI32Unchecked(index));
            leaf = Node.Create(offset, label.Length, character, latin1, true);
            if (head == 0)
            {
                parent.Child = index;
            }
            else
            {
                ref var first = ref Unsafe.Add(ref nodes, Isize.FromI32Unchecked(head));
                leaf.Sibling = first.Sibling;
                first.Sibling = index;
            }

            if (growFull)
            {
                BuildDirectGroup(ref parent, expanded != null ? parent.Child : promoted, 0, true, expanded);
            }
            else
            {
                if (direct)
                    Unsafe.Add(ref Unsafe.AsRef<int>(group.Routes), Isize.FromI32Unchecked(routeOffset)) = index;
                else if (stateCount > INDEX_THRESHOLD)
                    _edgeIndex.Add(EdgeKey(head, character), index);
                else if (stateCount == INDEX_THRESHOLD)
                    IndexChildren(ref parent);

                if (promoted != 0)
                    BuildDirectGroup(ref parent, promoted, nextCount, true, null);
                else if (state != DIRECT)
                    parent.ChildState = U16.FromI32Unchecked(state.WrappingAdd(1));
            }

            _nodeCount = index.WrappingAdd(1);
            _count = _count.WrappingAdd(1);
        }

        /// <summary>
        ///     Splits an edge while retaining both its incoming index and the moved suffix child chain.
        /// </summary>
        /// <param name="index">The edge node to split.</param>
        /// <param name="common">The length of the shared prefix.</param>
        /// <param name="suffix">The unmatched portion of the new key.</param>
        /// <exception cref="OverflowException">
        ///     Thrown when the required node count exceeds <see cref="int.MaxValue" />.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required node storage byte count exceeds the maximum native-sized unsigned integer on a
        ///     32-bit process using either the .NET 6 or later built-in native allocator or a custom native allocator.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required node allocation size exceeds the maximum native-sized signed integer when using
        ///     the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required index storage size exceeds the maximum native-sized value.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the encoded label size exceeds <see cref="int.MaxValue" /> bytes.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when total label storage size exceeds <see cref="int.MaxValue" /> bytes.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required label allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        private void SplitEdge(int index, int common, [MustNotSelfAlias] ReadOnlySpan<char> suffix)
        {
            var movedIndex = _nodeCount;
            var addedNodes = suffix.IsEmpty ? 1 : 2;
            EnsureNodes(_nodeCount + addedNodes);
            var hasSuffix = !suffix.IsEmpty;
            var latin1 = false;
            var offset = hasSuffix ? AppendLabel(suffix, out latin1) : 0;
            ref var branch = ref Unsafe.Add(ref Unsafe.AsRef<Node>(_nodes), Isize.FromI32Unchecked(index));
            ref var moved = ref Unsafe.Add(ref Unsafe.AsRef<Node>(_nodes), Isize.FromI32Unchecked(movedIndex));
            moved = branch;
            moved.Offset = moved.Offset.WrappingAdd(LabelBytes(common, moved.Latin1));
            moved.Length = moved.Length.WrappingSub(common);
            ref var start = ref Unsafe.AddByteOffset(ref Unsafe.AsRef<byte>(_labels), Isize.FromI32Unchecked(moved.Offset));
            moved.First = moved.Latin1 ? Char.FromU8Unchecked(start) : Unsafe.ReadUnaligned<char>(ref start);
            moved.Sibling = 0;
            branch = Node.Create(branch.Offset, common, branch.First, branch.Latin1, !hasSuffix, movedIndex, branch.Sibling, U16.FromI32Unchecked(hasSuffix ? 2 : 1));
            if (hasSuffix)
            {
                var leafIndex = movedIndex.WrappingAdd(1);
                moved.Sibling = leafIndex;
                Unsafe.Add(ref Unsafe.AsRef<Node>(_nodes), Isize.FromI32Unchecked(leafIndex)) = Node.Create(offset, suffix.Length, suffix[0], latin1, true);
            }

            _nodeCount = movedIndex.WrappingAdd(addedNodes);
            _count = _count.WrappingAdd(1);
        }

        /// <summary>
        ///     Ensures that the native node array can hold the required number of nodes.
        /// </summary>
        /// <param name="requiredCapacity">The required node count.</param>
        /// <exception cref="OverflowException">
        ///     Thrown when the required node storage byte count exceeds the maximum native-sized unsigned integer on a
        ///     32-bit process using either the .NET 6 or later built-in native allocator or a custom native allocator.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required node allocation size exceeds the maximum native-sized signed integer when using
        ///     the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void EnsureNodes(int requiredCapacity)
        {
            if (requiredCapacity > _nodeCapacity)
                GrowNodes(ref _nodes, _nodeCount, ref _nodeCapacity, requiredCapacity);
        }

        /// <summary>
        ///     Compares the remainder of an edge label after its first code unit has matched.
        /// </summary>
        /// <param name="edge">The edge whose first character has matched.</param>
        /// <param name="key">The first code unit of the input.</param>
        /// <param name="length">The number of remaining code units in the edge.</param>
        /// <returns>Whether the remainder of the edge label matches.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private readonly bool EqualsLabel(ref Node edge, ref char key, int length)
        {
            var latin1 = edge.Latin1;
            ref var stored = ref Unsafe.AddByteOffset(ref Unsafe.AsRef<byte>(_labels), Isize.FromI32Unchecked(edge.Offset.WrappingAdd(latin1 ? 1 : 2)));
            ref var input = ref Unsafe.Add(ref key, Isize.FromI32Unchecked(1));
            if (length == 1)
                return (latin1 ? Char.FromU8Unchecked(stored) : Unsafe.ReadUnaligned<char>(ref stored)).Equals(input);

            return latin1 ? CommonPrefixLatin1(ref stored, ref input, length) == length : EqualsUtf16(ref stored, ref input, length);
        }

        /// <summary>
        ///     Counts matching code units in an edge whose first code unit has already matched.
        /// </summary>
        /// <param name="edge">The edge to compare.</param>
        /// <param name="key">The first input code unit.</param>
        /// <param name="length">The maximum number of code units to compare.</param>
        /// <returns>The number of equal leading code units.</returns>
        private readonly int CommonPrefix(ref Node edge, ref char key, int length)
        {
            var latin1 = edge.Latin1;
            ref var stored = ref Unsafe.AddByteOffset(ref Unsafe.AsRef<byte>(_labels), Isize.FromI32Unchecked(edge.Offset.WrappingAdd(latin1 ? 1 : 2)));
            ref var input = ref Unsafe.Add(ref key, Isize.FromI32Unchecked(1));
            var remaining = length.WrappingSub(1);
            var matched = latin1 ? CommonPrefixLatin1(ref stored, ref input, remaining) : CommonPrefixUtf16(ref stored, ref input, remaining);
            return matched.WrappingAdd(1);
        }

        /// <summary>
        ///     Appends an encoded edge label to the native byte array.
        /// </summary>
        /// <param name="label">The edge label.</param>
        /// <param name="latin1">When this method returns, indicates whether the label was encoded as Latin-1 bytes.</param>
        /// <returns>The byte offset of the label.</returns>
        /// <exception cref="OverflowException">
        ///     Thrown when the encoded label size exceeds <see cref="int.MaxValue" /> bytes.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when total label storage size exceeds <see cref="int.MaxValue" /> bytes.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required label allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        private int AppendLabel([MustNotSelfAlias] ReadOnlySpan<char> label, out bool latin1)
        {
            latin1 = IsLatin1(label);
            var bytes = latin1 ? label.Length : label.Length * 2;
            var required = _labelBytes + bytes;
            EnsureLabelCapacity(required);
            var offset = _labelBytes;
            ref var target = ref Unsafe.AddByteOffset(ref Unsafe.AsRef<byte>(_labels), Isize.FromI32Unchecked(offset));
            if (latin1)
                WriteLatin1(label, ref target);
            else
                UnsafeUtilities.Copy(ref target, ref Unsafe.As<char, byte>(ref MemoryMarshal.GetReference(label)), Usize.FromI32Unchecked(bytes));

            _labelBytes = required;
            return offset;
        }

        /// <summary>
        ///     Ensures that native label storage can hold the required number of bytes.
        /// </summary>
        /// <param name="required">The required number of label bytes.</param>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size exceeds the maximum native-sized signed integer
        ///     when using the built-in native allocator in the .NET Standard 2.1 or .NET 5 builds on a 32-bit process.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void EnsureLabelCapacity(int required)
        {
            if (required > _labelCapacity)
                GrowLabels(ref _labels, _labelBytes, ref _labelCapacity, required);
        }

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public readonly bool Equals(UnsafeStringRadixHashSet other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public readonly override bool Equals(object? obj) => obj is UnsafeStringRadixHashSet other && Equals(other);

        /// <summary>
        ///     Returns the hash code for this instance.
        /// </summary>
        /// <returns>The hash code for this instance.</returns>
        public readonly override int GetHashCode() => NativeHashCode.GetHashCode(this);

        /// <summary>
        ///     Returns the string representation of this instance.
        /// </summary>
        /// <returns>The string representation of this instance.</returns>
        public readonly override string ToString() => "UnsafeStringRadixHashSet";

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(UnsafeStringRadixHashSet left, UnsafeStringRadixHashSet right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(UnsafeStringRadixHashSet left, UnsafeStringRadixHashSet right) => !left.Equals(right);

        /// <summary>
        ///     Stores an incoming edge, an outgoing child chain, and key membership.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct Node
        {
            /// <summary>
            ///     The byte offset of the edge label.
            /// </summary>
            public int Offset;

            /// <summary>
            ///     The label length in UTF-16 code units.
            /// </summary>
            public int Length;

            /// <summary>
            ///     The sibling chain head or the one-based direct group index.
            /// </summary>
            public int Child;

            /// <summary>
            ///     The next child in the incoming sibling chain.
            /// </summary>
            public int Sibling;

            /// <summary>
            ///     The first code unit of the edge label.
            /// </summary>
            public char First;

            /// <summary>
            ///     The child count and routing state in the upper bits, membership in bit one, and encoding in bit zero.
            /// </summary>
            public ushort Routing;

            /// <summary>
            ///     Gets or sets the child count or direct-table marker while preserving membership and label encoding.
            /// </summary>
            public ushort ChildState
            {
                readonly get => U16.FromI32Unchecked(I32.FromU16Unchecked(Routing) >> 2);
                set => Routing = U16.FromI32Unchecked((I32.FromU16Unchecked(value) << 2) | (I32.FromU16Unchecked(Routing) & 3));
            }

            /// <summary>
            ///     Gets or sets whether the node represents a key in the set.
            /// </summary>
            public bool HasKey
            {
                readonly get => (I32.FromU16Unchecked(Routing) & 2) != 0;
                set => Routing = U16.FromI32Unchecked(value ? I32.FromU16Unchecked(Routing) | 2 : I32.FromU16Unchecked(Routing) & ~2);
            }

            /// <summary>
            ///     Whether the edge label uses Latin-1 bytes.
            /// </summary>
            public readonly bool Latin1 => (I32.FromU16Unchecked(Routing) & 1) != 0;

            /// <summary>
            ///     Initializes the edge and links of a node.
            /// </summary>
            /// <param name="offset">The byte offset of the edge label.</param>
            /// <param name="length">The label length in code units.</param>
            /// <param name="first">The first code unit.</param>
            /// <param name="child">The first child index or zero.</param>
            /// <param name="sibling">The next sibling index or zero.</param>
            /// <param name="routing">The routing state, membership flag, and label encoding.</param>
            private Node(int offset, int length, char first, int child, int sibling, ushort routing)
            {
                Offset = offset;
                Length = length;
                First = first;
                Child = child;
                Sibling = sibling;
                Routing = routing;
            }

            /// <summary>
            ///     Creates an initialized node.
            /// </summary>
            /// <param name="offset">The byte offset of the edge label.</param>
            /// <param name="length">The label length in code units.</param>
            /// <param name="first">The first code unit.</param>
            /// <param name="latin1">Whether the label uses Latin-1.</param>
            /// <param name="hasKey">Whether the node represents a key in the set.</param>
            /// <param name="child">The first child index or zero.</param>
            /// <param name="sibling">The next sibling index or zero.</param>
            /// <param name="childState">The child count or the direct-table sentinel.</param>
            /// <returns>The initialized node.</returns>
            public static Node Create(int offset, int length, char first, bool latin1, bool hasKey, int child = 0, int sibling = 0, ushort childState = 0) => new(offset, length, first, child, sibling, U16.FromI32Unchecked((I32.FromU16Unchecked(childState) << 2) | (hasKey ? 2 : 0) | (latin1 ? 1 : 0)));
        }
    }
}