// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Atomic memory orderings.
    /// </summary>
    /// <remarks>
    ///     Memory orderings specify the way atomic operations synchronize memory. <see cref="Relaxed" /> requests atomicity
    ///     without additional ordering constraints.
    ///     On the other hand, a store-load pair of <see cref="SeqCst" /> operations synchronizes other
    ///     memory while additionally preserving a total order of such operations across all threads.
    ///     <br />
    ///     The ordering names correspond to
    ///     <see href="https://en.cppreference.com/w/cpp/atomic/memory_order">
    ///         C++20
    ///         memory orderings
    ///     </see>
    ///     .
    ///     The implementation can provide stronger ordering than requested: <see cref="Relaxed" /> loads and stores use
    ///     the same underlying volatile operations as <see cref="Acquire" /> loads and <see cref="Release" /> stores,
    ///     respectively.
    /// </remarks>
    public enum Ordering
    {
        /// <summary>
        ///     Requests atomicity without additional ordering constraints.
        /// </summary>
        /// <remarks>
        ///     Corresponds to <c>memory_order_relaxed</c> in C++20.
        /// </remarks>
        Relaxed,

        /// <summary>
        ///     When coupled with a store, all previous operations become ordered before an <see cref="Acquire" /> (or
        ///     stronger) load that observes that store.
        /// </summary>
        /// <remarks>
        ///     All previous writes become visible to a thread that performs an <see cref="Acquire" /> (or stronger)
        ///     load that observes that store.
        ///     <br />
        ///     This ordering is only applicable for operations that can perform a store.
        ///     <br />
        ///     Corresponds to <c>memory_order_release</c> in C++20.
        /// </remarks>
        Release,

        /// <summary>
        ///     When coupled with a load, if the loaded value was written by a
        ///     store operation with <see cref="Release" /> (or stronger) ordering,
        ///     then all subsequent operations become ordered after that store.
        /// </summary>
        /// <remarks>
        ///     In particular, all subsequent loads will see data written before the store.
        ///     <br />
        ///     This ordering is only applicable for operations that can perform a load.
        ///     <br />
        ///     Corresponds to <c>memory_order_acquire</c> in C++20.
        /// </remarks>
        Acquire,

        /// <summary>
        ///     Has the effects of both <see cref="Acquire" /> and <see cref="Release" /> together:
        /// </summary>
        /// <remarks>
        ///     For loads it uses <see cref="Acquire" /> ordering. For
        ///     stores it uses the <see cref="Release" /> ordering.
        ///     <br />
        ///     Corresponds to <c>memory_order_acq_rel</c> in C++20.
        /// </remarks>
        AcqRel,

        /// <summary>
        ///     Like <see cref="Acquire" />/<see cref="Release" />/<see cref="AcqRel" /> (for load,
        ///     store, and load-with-store operations, respectively) with the additional guarantee
        ///     that all threads see all sequentially consistent operations in the same order.
        /// </summary>
        /// <remarks>
        ///     Corresponds to <c>memory_order_seq_cst</c> in C++20.
        /// </remarks>
        SeqCst
    }
}