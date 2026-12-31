using System;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Specifies that the decorated struct is a collection backed by a fixed buffer provided by the caller.
    /// </summary>
    [AttributeUsage(AttributeTargets.Struct)]
    internal sealed class StackallocCollectionAttribute : Attribute
    {
        /// <summary>
        ///     Initializes a new instance of this class.
        /// </summary>
        /// <param name="type">The origin type of the collection implementation.</param>
        public StackallocCollectionAttribute(FromType type)
        {
        }
    }
}