using System.Collections.Generic;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Marks a type as enumerable through a pattern-based <see cref="IEnumerable{T}.GetEnumerator" /> method.
    /// </summary>
    /// <typeparam name="T">The type of the elements.</typeparam>
    /// <remarks>
    ///     The interface declares no members. It exists so that generic code can require an enumerable element type
    ///     without binding to <see cref="IEnumerable{T}" />, which would add a boxing
    ///     <see cref="IEnumerable{T}.GetEnumerator" /> to every implementation and expose the LINQ extension methods to them.
    ///     A type that implements this interface is enumerated by
    ///     the <see cref="IEnumerable{T}.GetEnumerator" /> method it declares  itself.
    /// </remarks>
    internal interface IIterable<out T>
#if NET9_0_OR_GREATER
        where T : allows ref struct
#endif
    {
    }
}