using System;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Identifies a native collection type and the origin of its implementation.
    /// </summary>
    [AttributeUsage(AttributeTargets.Struct | AttributeTargets.Class)]
    internal sealed class NativeCollectionAttribute : Attribute
    {
        /// <summary>
        ///     Gets the origin type of the collection implementation.
        /// </summary>
        public readonly FromType Type;

        /// <summary>
        ///     Initializes a new instance of this class.
        /// </summary>
        /// <param name="type">The origin type of the collection implementation.</param>
        public NativeCollectionAttribute(FromType type) => Type = type;
    }
}