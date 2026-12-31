using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Represents a collection of items that have a value and a priority.
    ///     On dequeue, the item with the lowest priority value is removed.
    /// </summary>
    /// <typeparam name="TElement">The type of elements in the queue.</typeparam>
    /// <typeparam name="TPriority">The type of the priority values.</typeparam>
    [StructLayout(LayoutKind.Sequential)]
    [StackallocCollection(FromType.Standard)]
    public unsafe struct StackallocPriorityQueue<TElement, TPriority> : IIsCreated, IEquatable<StackallocPriorityQueue<TElement, TPriority>> where TElement : unmanaged where TPriority : unmanaged, IComparable<TPriority>
    {
        /// <summary>
        ///     Represents a contiguous region of arbitrary memory.
        /// </summary>
        private readonly (TElement Element, TPriority Priority)* _buffer;

        /// <summary>
        ///     Gets the total number of elements the internal data structure can hold.
        /// </summary>
        private readonly int _capacity;

        /// <summary>
        ///     Gets the number of elements.
        /// </summary>
        private int _count;

        /// <summary>
        ///     Used to keep the enumerator synchronized with the collection.
        /// </summary>
        private int _version;

        /// <summary>
        ///     Gets a value that indicates whether this has been allocated or initialized.
        /// </summary>
        public readonly bool IsCreated => _buffer != null;

        /// <summary>
        ///     Gets a value that indicates whether this is empty.
        /// </summary>
        public readonly bool IsEmpty => _count == 0;

        /// <summary>
        ///     Gets the number of elements contained in this.
        /// </summary>
        public readonly int Count => _count;

        /// <summary>
        ///     Gets the total number of elements the internal data structure can hold.
        /// </summary>
        public readonly int Capacity => _capacity;

        /// <summary>
        ///     Gets a read-only reference to the element and priority of the node at the specified index in the heap.
        /// </summary>
        /// <param name="index">
        ///     The zero-based index of the node in the heap, where index <c>0</c>
        ///     refers to the node that would be returned by the next dequeue operation.
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="index" /> is greater than or equal to <see cref="Count" />.
        /// </exception>
        public readonly ref readonly (TElement Element, TPriority Priority) this[int index]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                ThrowHelpers.ThrowIfGreaterThanOrEqual(U32.FromI32Unchecked(index), U32.FromI32Unchecked(_count), ExceptionArgument.index);
                return ref Unsafe.Add(ref Unsafe.AsRef<(TElement Element, TPriority Priority)>(_buffer), Isize.FromI32Unchecked(index));
            }
        }

        /// <summary>
        ///     Gets a collection that enumerates the elements of the queue in an unordered manner.
        /// </summary>
        [MustBePinned(SR.parameter_this)]
        public UnorderedItemsCollection UnorderedItems => UnorderedItemsCollection.From(UnsafeHelpers.AsPointer(ref this));

        /// <summary>
        ///     Calculates the minimum number of bytes required to store a specified number of
        ///     elements, taking into account alignment requirements for the underlying buffer.
        /// </summary>
        /// <param name="capacity">The number of elements to store. Must be non-negative.</param>
        /// <returns>
        ///     The minimum byte count needed to allocate a buffer capable of
        ///     holding <paramref name="capacity" /> elements with proper alignment.
        /// </returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="capacity" /> is negative.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when the required byte count including alignment padding exceeds the maximum
        ///     native-sized unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required byte count including alignment padding is representable as a native-sized
        ///     unsigned integer but exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetByteCount(int capacity)
        {
            ThrowHelpers.ThrowIfNegative(capacity, ExceptionArgument.capacity);
            var nativeCapacity = Usize.FromI32Unchecked(capacity);
            var byteCount = nativeCapacity * Usize.FromI32Unchecked(Unsafe.SizeOf<(TElement Element, TPriority Priority)>()) + UnsafeUtilities.AlignOf<(TElement Element, TPriority Priority)>().WrappingSub(Usize.FromI32Unchecked(1));
            return I32.FromUsize(byteCount);
        }

        /// <summary>
        ///     Creates a new instance of this class that uses a caller-provided byte buffer as storage.
        /// </summary>
        /// <param name="buffer">
        ///     The byte buffer to use as underlying storage. It must be large enough
        ///     to store the specified number of elements with proper alignment.
        /// </param>
        /// <param name="capacity">
        ///     The maximum number of elements the priority queue can hold. Must be non-negative.
        /// </param>
        /// <returns>
        ///     A priority queue that uses <paramref name="buffer" /> as its
        ///     storage and holds up to <paramref name="capacity" /> elements.
        /// </returns>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="capacity" /> is negative.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        ///     Thrown when <paramref name="buffer" /> is too small to hold the required number of elements (including alignment
        ///     padding).
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown on 32-bit processes when the required byte count including alignment padding exceeds the maximum
        ///     native-sized unsigned integer.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required byte count including alignment padding is representable as a native-sized
        ///     unsigned integer but exceeds <see cref="int.MaxValue" />.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static StackallocPriorityQueue<TElement, TPriority> FromBytes([MustBePinned] Span<byte> buffer, int capacity)
        {
            ThrowHelpers.ThrowIfLessThan(buffer.Length, GetByteCount(capacity), ExceptionArgument.buffer);
            return new StackallocPriorityQueue<TElement, TPriority>(NativeArray<(TElement Element, TPriority Priority)>.FromBytes(buffer).Buffer, capacity);
        }

        /// <summary>
        ///     Initializes a new instance of this class.
        /// </summary>
        /// <param name="buffer">
        ///     The buffer to use as underlying storage.
        /// </param>
        /// <param name="capacity">
        ///     The maximum number of elements the priority queue can hold.
        /// </param>
        private StackallocPriorityQueue((TElement Element, TPriority Priority)* buffer, int capacity)
        {
            _buffer = buffer;
            _capacity = capacity;
            _count = 0;
            _version = 0;
        }

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="other">The value to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public readonly bool Equals(StackallocPriorityQueue<TElement, TPriority> other) => NativeBitwise.Equals(ref Unsafe.AsRef(in this), ref other);

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="obj">The object to compare with this instance.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public readonly override bool Equals(object? obj) => obj is StackallocPriorityQueue<TElement, TPriority> other && other.Equals(this);

        /// <summary>
        ///     Returns the hash code for this instance.
        /// </summary>
        /// <returns>The hash code for this instance.</returns>
        public readonly override int GetHashCode() => NativeHashCode.GetHashCode(this);

        /// <summary>
        ///     Returns the string representation of this instance.
        /// </summary>
        /// <returns>The string representation of this instance.</returns>
        /// <exception cref="OutOfMemoryException">Thrown when memory allocation fails.</exception>
        public readonly override string ToString() => SR.Format("StackallocPriorityQueue<{0}, {1}>", SR.GetTypeName(typeof(TElement)), SR.GetTypeName(typeof(TPriority)));

        /// <summary>
        ///     Indicates whether the current object is equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator ==(StackallocPriorityQueue<TElement, TPriority> left, StackallocPriorityQueue<TElement, TPriority> right) => left.Equals(right);

        /// <summary>
        ///     Indicates whether the current object is not equal to another object.
        /// </summary>
        /// <param name="left">The first value to compare.</param>
        /// <param name="right">The second value to compare.</param>
        /// <returns>
        ///     <see langword="true" /> if this instance is not equal to
        ///     the other object; otherwise, <see langword="false" />.
        /// </returns>
        public static bool operator !=(StackallocPriorityQueue<TElement, TPriority> left, StackallocPriorityQueue<TElement, TPriority> right) => !left.Equals(right);

        /// <summary>
        ///     Clears the contents of this.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Clear()
        {
            _count = 0;
            _version = _version.WrappingAdd(1);
        }

        /// <summary>
        ///     Removes the item at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index of the item to remove.</param>
        /// <returns>
        ///     <see langword="true" /> if the item is successfully removed; otherwise, <see langword="false" />.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool RemoveAt(int index)
        {
            if (U32.FromI32Unchecked(index) >= U32.FromI32Unchecked(_count))
                return false;

            var nodes = _buffer;
            var priority = Unsafe.Add(ref Unsafe.AsRef<(TElement Element, TPriority Priority)>(nodes), Isize.FromI32Unchecked(index)).Priority;
            var num = _count = _count.WrappingSub(1);
            if (index < num)
            {
                var node = Unsafe.Add(ref Unsafe.AsRef<(TElement Element, TPriority Priority)>(nodes), Isize.FromI32Unchecked(num));
                if (node.Priority.CompareTo(priority) < 0)
                    MoveUp(node, index);
                else
                    MoveDown(node, index);
            }

            _version = _version.WrappingAdd(1);
            return true;
        }

        /// <summary>
        ///     Removes the item at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index of the item to remove.</param>
        /// <param name="element">The actual element that got removed from the queue.</param>
        /// <param name="priority">The priority value associated with the removed element.</param>
        /// <returns>
        ///     <see langword="true" /> if the item is successfully removed; otherwise, <see langword="false" />.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool RemoveAt(int index, out TElement element, out TPriority priority)
        {
            if (U32.FromI32Unchecked(index) >= U32.FromI32Unchecked(_count))
            {
                element = default;
                priority = default;
                return false;
            }

            var nodes = _buffer;
            (element, priority) = Unsafe.Add(ref Unsafe.AsRef<(TElement Element, TPriority Priority)>(nodes), Isize.FromI32Unchecked(index));
            var num = _count = _count.WrappingSub(1);
            if (index < num)
            {
                var node = Unsafe.Add(ref Unsafe.AsRef<(TElement Element, TPriority Priority)>(nodes), Isize.FromI32Unchecked(num));
                if (node.Priority.CompareTo(priority) < 0)
                    MoveUp(node, index);
                else
                    MoveDown(node, index);
            }

            _version = _version.WrappingAdd(1);
            return true;
        }

        /// <summary>
        ///     Attempts to add the specified element with the associated priority to this.
        /// </summary>
        /// <param name="element">The element to add to this.</param>
        /// <param name="priority">The priority with which to associate the new element.</param>
        /// <returns>
        ///     <see langword="true" /> if the element was successfully added to this;
        ///     <see langword="false" /> if this is already full and the element could not be added.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryEnqueue(TElement element, TPriority priority)
        {
            var size = _count;
            if (_capacity != size)
            {
                _count = size.WrappingAdd(1);
                MoveUp((element, priority), size);
                _version = _version.WrappingAdd(1);
                return true;
            }

            return false;
        }

        /// <summary>
        ///     Adds the specified element with the associated priority to this,
        ///     and immediately removes the minimal element, returning the result.
        /// </summary>
        /// <param name="element">The element to add to this.</param>
        /// <param name="priority">The priority with which to associate the new element.</param>
        /// <returns>The minimal element removed after the enqueue operation.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public TElement EnqueueDequeue(TElement element, TPriority priority)
        {
            if (_count != 0)
            {
                var node = Unsafe.AsRef<(TElement Element, TPriority Priority)>(_buffer);
                if (priority.CompareTo(node.Priority) > 0)
                {
                    MoveDown((element, priority), 0);
                    _version = _version.WrappingAdd(1);
                    return node.Element;
                }
            }

            return element;
        }

        /// <summary>
        ///     Attempts to add the specified element with the associated priority to
        ///     this, and immediately removes the minimal element, returning the result.
        /// </summary>
        /// <param name="element">The element to add to this.</param>
        /// <param name="priority">The priority with which to associate the new element.</param>
        /// <param name="result">
        ///     When this method returns, the minimal element removed by the operation if the method
        ///     returned <see langword="true" />; otherwise, the specified element.
        /// </param>
        /// <returns>
        ///     <see langword="true" /> if the specified element was added to this and the minimal element was removed;
        ///     <see langword="false" /> if this was empty or the specified priority is not greater than the
        ///     current minimal priority, in which case <paramref name="result" /> receives the specified element
        ///     and no element is removed.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryEnqueueDequeue(TElement element, TPriority priority, out TElement result)
        {
            if (_count != 0)
            {
                var node = Unsafe.AsRef<(TElement Element, TPriority Priority)>(_buffer);
                if (priority.CompareTo(node.Priority) > 0)
                {
                    MoveDown((element, priority), 0);
                    _version = _version.WrappingAdd(1);
                    result = node.Element;
                    return true;
                }
            }

            result = element;
            return false;
        }

        /// <summary>
        ///     Removes and returns the minimal element from this.
        /// </summary>
        /// <returns>The minimal element that is removed from this.</returns>
        /// <exception cref="InvalidOperationException">Thrown when this is empty.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public TElement Dequeue()
        {
            ThrowHelpers.ThrowIfEmptyQueue(_count);
            var element = Unsafe.AsRef<(TElement Element, TPriority Priority)>(_buffer).Element;
            RemoveRootNode();
            return element;
        }

        /// <summary>
        ///     Removes the minimal element from this and copies it to the <paramref name="element" />.
        /// </summary>
        /// <param name="element">
        ///     When this method returns <see langword="true" />, contains the removed element;
        ///     otherwise, the default value of <typeparamref name="TElement" />.
        /// </param>
        /// <returns>
        ///     <see langword="true" /> if the element is successfully
        ///     removed; <see langword="false" /> if this is empty.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryDequeue(out TElement element)
        {
            if (_count != 0)
            {
                element = Unsafe.AsRef<(TElement Element, TPriority Priority)>(_buffer).Element;
                RemoveRootNode();
                return true;
            }

            element = default;
            return false;
        }

        /// <summary>
        ///     Removes the minimal element from this, and copies it and its associated priority
        ///     to the <paramref name="element" /> and <paramref name="priority" /> arguments.
        /// </summary>
        /// <param name="element">
        ///     When this method returns <see langword="true" />, contains the removed element;
        ///     otherwise, the default value of <typeparamref name="TElement" />.
        /// </param>
        /// <param name="priority">
        ///     When this method returns <see langword="true" />, contains the priority associated with the removed element;
        ///     otherwise, the default value of <typeparamref name="TPriority" />.
        /// </param>
        /// <returns>
        ///     <see langword="true" /> if the element is successfully
        ///     removed; <see langword="false" /> if this is empty.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryDequeue(out TElement element, out TPriority priority)
        {
            if (_count != 0)
            {
                (element, priority) = Unsafe.AsRef<(TElement Element, TPriority Priority)>(_buffer);
                RemoveRootNode();
                return true;
            }

            element = default;
            priority = default;
            return false;
        }

        /// <summary>
        ///     Removes the minimal element and then immediately adds the
        ///     specified element with the associated priority to this.
        /// </summary>
        /// <param name="element">The element to add to this.</param>
        /// <param name="priority">The priority with which to associate the new element.</param>
        /// <returns>The minimal element removed before performing the enqueue operation.</returns>
        /// <exception cref="InvalidOperationException">Thrown when the queue is empty.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public TElement DequeueEnqueue(TElement element, TPriority priority)
        {
            ThrowHelpers.ThrowIfEmptyQueue(_count);
            var node = Unsafe.AsRef<(TElement Element, TPriority Priority)>(_buffer);
            if (priority.CompareTo(node.Priority) > 0)
                MoveDown((element, priority), 0);
            else
                Unsafe.AsRef<(TElement Element, TPriority Priority)>(_buffer) = (element, priority);

            _version = _version.WrappingAdd(1);
            return node.Element;
        }

        /// <summary>
        ///     Removes the minimal element and then immediately adds the
        ///     specified element with the associated priority to this.
        /// </summary>
        /// <param name="element">The element to add to this.</param>
        /// <param name="priority">The priority with which to associate the new element.</param>
        /// <param name="result">
        ///     When this method returns, the minimal element removed before inserting the specified element if
        ///     the method returned <see langword="true" />; otherwise, the default value of the element type if
        ///     the queue was empty.
        /// </param>
        /// <returns>
        ///     <see langword="true" /> if the minimal element was removed and the specified element was added
        ///     to this; <see langword="false" /> if this is empty and the specified element was not added.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryDequeueEnqueue(TElement element, TPriority priority, out TElement result)
        {
            if (_count == 0)
            {
                result = default;
                return false;
            }

            var node = Unsafe.AsRef<(TElement Element, TPriority Priority)>(_buffer);
            if (priority.CompareTo(node.Priority) > 0)
                MoveDown((element, priority), 0);
            else
                Unsafe.AsRef<(TElement Element, TPriority Priority)>(_buffer) = (element, priority);

            _version = _version.WrappingAdd(1);
            result = node.Element;
            return true;
        }

        /// <summary>
        ///     Returns the minimal element from this without removing it.
        /// </summary>
        /// <returns>The minimal element in this.</returns>
        /// <exception cref="InvalidOperationException">Thrown when this is empty.</exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly TElement Peek()
        {
            ThrowHelpers.ThrowIfEmptyQueue(_count);
            return Unsafe.AsRef<(TElement Element, TPriority Priority)>(_buffer).Element;
        }

        /// <summary>
        ///     Returns a value that indicates whether there is a minimal element in this, and if one
        ///     is present, copies it and its associated priority to the <paramref name="element" />
        ///     and <paramref name="priority" /> arguments. The element is not removed from this.
        /// </summary>
        /// <param name="element">
        ///     When this method returns <see langword="true" />, contains the minimal element;
        ///     otherwise, the default value of <typeparamref name="TElement" />.
        /// </param>
        /// <param name="priority">
        ///     When this method returns <see langword="true" />, contains the priority associated with the minimal element;
        ///     otherwise, the default value of <typeparamref name="TPriority" />.
        /// </param>
        /// <returns>
        ///     <see langword="true" /> if there is a minimal element; <see langword="false" /> if this is empty.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly bool TryPeek(out TElement element, out TPriority priority)
        {
            if (_count != 0)
            {
                (element, priority) = Unsafe.AsRef<(TElement Element, TPriority Priority)>(_buffer);
                return true;
            }

            element = default;
            priority = default;
            return false;
        }

        /// <summary>
        ///     Returns a read-only span over the entire contents of this.
        /// </summary>
        /// <returns>A read-only span over the entire contents of this.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public readonly ReadOnlySpan<(TElement Element, TPriority Priority)> AsReadOnlySpan() => MemoryMarshal.CreateReadOnlySpan(ref Unsafe.AsRef<(TElement Element, TPriority Priority)>(_buffer), _count);

        /// <summary>
        ///     Removes the root node (the minimum priority element) from the
        ///     heap, and rebalances the heap by moving the last element down.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void RemoveRootNode()
        {
            var index = _count = _count.WrappingSub(1);
            _version = _version.WrappingAdd(1);
            if (index > 0)
            {
                var node = Unsafe.Add(ref Unsafe.AsRef<(TElement Element, TPriority Priority)>(_buffer), Isize.FromI32Unchecked(index));
                MoveDown(node, 0);
            }
        }

        /// <summary>
        ///     Moves a node upward in the heap to restore heap order.
        /// </summary>
        /// <param name="node">The element and priority of the node to move through the heap.</param>
        /// <param name="nodeIndex">The zero-based index in the heap from which the node starts moving.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private readonly void MoveUp((TElement Element, TPriority Priority) node, int nodeIndex)
        {
            var nodes = _buffer;
            int parentIndex;
            for (; nodeIndex > 0; nodeIndex = parentIndex)
            {
                parentIndex = nodeIndex.WrappingSub(1) >> 2;
                var tuple = Unsafe.Add(ref Unsafe.AsRef<(TElement Element, TPriority Priority)>(nodes), Isize.FromI32Unchecked(parentIndex));
                if (node.Priority.CompareTo(tuple.Priority) < 0)
                    Unsafe.Add(ref Unsafe.AsRef<(TElement Element, TPriority Priority)>(nodes), Isize.FromI32Unchecked(nodeIndex)) = tuple;
                else
                    break;
            }

            Unsafe.Add(ref Unsafe.AsRef<(TElement Element, TPriority Priority)>(nodes), Isize.FromI32Unchecked(nodeIndex)) = node;
        }

        /// <summary>
        ///     Moves a node downward in the heap to restore heap order.
        /// </summary>
        /// <param name="node">The element and priority of the node to move through the heap.</param>
        /// <param name="nodeIndex">The zero-based index in the heap from which the node starts moving.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private readonly void MoveDown((TElement Element, TPriority Priority) node, int nodeIndex)
        {
            var nodes = _buffer;
            int firstChildIndex;
            int first;
            for (var size = _count; (firstChildIndex = (nodeIndex << 2).WrappingAdd(1)) < size; nodeIndex = first)
            {
                var valueTuple = Unsafe.Add(ref Unsafe.AsRef<(TElement Element, TPriority Priority)>(nodes), Isize.FromI32Unchecked(firstChildIndex));
                first = firstChildIndex;
                var minSize = firstChildIndex.WrappingAdd(4);
                var second = Math.Min(minSize, size);
                while ((firstChildIndex = firstChildIndex.WrappingAdd(1)) < second)
                {
                    var tuple = Unsafe.Add(ref Unsafe.AsRef<(TElement Element, TPriority Priority)>(nodes), Isize.FromI32Unchecked(firstChildIndex));
                    if (tuple.Priority.CompareTo(valueTuple.Priority) < 0)
                    {
                        valueTuple = tuple;
                        first = firstChildIndex;
                    }
                }

                if (node.Priority.CompareTo(valueTuple.Priority) > 0)
                    Unsafe.Add(ref Unsafe.AsRef<(TElement Element, TPriority Priority)>(nodes), Isize.FromI32Unchecked(nodeIndex)) = valueTuple;
                else
                    break;
            }

            Unsafe.Add(ref Unsafe.AsRef<(TElement Element, TPriority Priority)>(nodes), Isize.FromI32Unchecked(nodeIndex)) = node;
        }

        /// <summary>
        ///     Represents the collection of items, without any ordering guarantees.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public readonly struct UnorderedItemsCollection : IIsCreated, ICountableIterable<(TElement Element, TPriority Priority)>
        {
            /// <summary>
            ///     Gets the handle to the underlying object.
            /// </summary>
            private readonly StackallocPriorityQueue<TElement, TPriority>* _handle;

            /// <summary>
            ///     Gets a value that indicates whether this has been allocated or initialized.
            /// </summary>
            public bool IsCreated => _handle != null;

            /// <summary>
            ///     Gets the number of elements contained in this.
            /// </summary>
            public int Count => _handle->Count;

            /// <summary>
            ///     Initializes a new instance of this class.
            /// </summary>
            /// <param name="handle">The handle to the underlying object.</param>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private UnorderedItemsCollection(StackallocPriorityQueue<TElement, TPriority>* handle) => _handle = handle;

            /// <summary>
            ///     Creates a new instance of this class.
            /// </summary>
            /// <param name="handle">The handle to the underlying object.</param>
            /// <returns>A new instance of this class.</returns>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal static UnorderedItemsCollection From(StackallocPriorityQueue<TElement, TPriority>* handle) => new(handle);

            /// <summary>
            ///     Returns a read-only span over the entire contents of this.
            /// </summary>
            /// <returns>A read-only span over the entire contents of this.</returns>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public ReadOnlySpan<(TElement Element, TPriority Priority)> AsReadOnlySpan() => _handle->AsReadOnlySpan();

            /// <summary>
            ///     Returns an enumerator that iterates through the collection.
            /// </summary>
            /// <returns>An enumerator that iterates through the collection.</returns>
            public Enumerator GetEnumerator() => Enumerator.From(_handle);

            /// <summary>
            ///     Supports a simple iteration over a generic collection.
            /// </summary>
            [StructLayout(LayoutKind.Sequential)]
            public struct Enumerator : IIterator<(TElement Element, TPriority Priority)>
            {
                /// <summary>
                ///     Gets the handle to the underlying object.
                /// </summary>
                private readonly StackallocPriorityQueue<TElement, TPriority>* _handle;

                /// <summary>
                ///     Used to keep the enumerator synchronized with the collection.
                /// </summary>
                private readonly int _version;

                /// <summary>
                ///     The current index.
                /// </summary>
                private int _index;

                /// <summary>
                ///     The element in the collection at the current position of the enumerator.
                /// </summary>
                private (TElement Element, TPriority Priority) _current;

                /// <summary>
                ///     Initializes a new instance of this class.
                /// </summary>
                /// <param name="handle">The handle to the underlying object.</param>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private Enumerator(StackallocPriorityQueue<TElement, TPriority>* handle)
                {
                    _handle = handle;
                    _version = handle->_version;
                    _index = 0;
                    _current = default;
                }

                /// <summary>
                ///     Creates a new instance of this class.
                /// </summary>
                /// <param name="handle">The handle to the underlying object.</param>
                /// <returns>A new instance of this class.</returns>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                internal static Enumerator From(StackallocPriorityQueue<TElement, TPriority>* handle) => new(handle);

                /// <summary>
                ///     Advances the enumerator to the next element of the collection.
                /// </summary>
                /// <returns>
                ///     <see langword="true" /> if the enumerator was successfully advanced to the next element;
                ///     <see langword="false" /> if the enumerator has passed the end of the collection.
                /// </returns>
                /// <exception cref="InvalidOperationException">
                ///     Thrown when the collection version has changed after the enumerator was created.
                /// </exception>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                public bool MoveNext()
                {
                    var handle = _handle;
                    ThrowHelpers.ThrowIfEnumFailedVersion(_version, handle->_version);
                    if (U32.FromI32Unchecked(_index) >= U32.FromI32Unchecked(handle->_count))
                    {
                        _index = handle->_count.WrappingAdd(1);
                        _current = default;
                        return false;
                    }

                    _current = Unsafe.Add(ref Unsafe.AsRef<(TElement Element, TPriority Priority)>(handle->_buffer), Isize.FromI32Unchecked(_index));
                    _index = _index.WrappingAdd(1);
                    return true;
                }

                /// <summary>
                ///     Sets the enumerator to its initial position, which
                ///     is before the first element in the collection.
                /// </summary>
                public void Reset()
                {
                    _index = 0;
                    _current = default;
                }

                /// <summary>
                ///     Gets the element in the collection at the current position of the enumerator.
                /// </summary>
                /// <value>The element in the collection at the current position of the enumerator.</value>
                public readonly (TElement Element, TPriority Priority) Current
                {
                    [MethodImpl(MethodImplOptions.AggressiveInlining)]
                    get => _current;
                }
            }
        }
    }
}