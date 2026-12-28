using System;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Indicates that the storage referenced by the decorated parameter must not overlap
    ///     the storage of the receiver. For static methods without a receiver, the source and
    ///     destination ranges must not overlap.
    /// </summary>
    [AttributeUsage(AttributeTargets.Parameter)]
    internal sealed class MustNotSelfAliasAttribute : Attribute
    {
    }
}