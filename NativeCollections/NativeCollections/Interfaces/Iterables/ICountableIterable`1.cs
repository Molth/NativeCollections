using System.Collections.Generic;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Marks an enumerable type that also exposes its element count.
    /// </summary>
    /// <typeparam name="T">The type of the elements.</typeparam>
    /// <remarks>
    ///     The interface replaces <see cref="IReadOnlyCollection{T}" /> for the
    ///     collections of this library. It keeps the <see cref="Count" /> property, but inherits only the memberless
    ///     <see cref="IIterable{T}" /> instead of the framework enumerable interfaces, so an implementation does not
    ///     need the unsupported boxing <see cref="IEnumerable{T}.GetEnumerator" /> members and
    ///     does not expose the LINQ extension methods.
    /// </remarks>
    internal interface ICountableIterable<out T> : IIterable<T>
#if NET9_0_OR_GREATER
        where T : allows ref struct
#endif
    {
        /// <summary>
        ///     Gets the number of elements contained in this.
        /// </summary>
        int Count { get; }
    }
}