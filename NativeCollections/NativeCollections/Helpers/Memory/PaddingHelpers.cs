using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Provides the assumed cache line size and the padding type used to separate values in memory.
    /// </summary>
    internal static class PaddingHelpers
    {
        /// <summary>
        ///     Cache lines are assumed to be 128 bytes long.
        /// </summary>
        /// <remarks>
        ///     This is a reasonable guess and is not guaranteed to match the actual cache line length
        ///     of the machine on which the program is running. On modern Intel architectures,
        ///     the spatial prefetcher pulls pairs of 64-byte cache lines at a time, so this
        ///     implementation pessimistically assumes that cache lines are 128 bytes long.
        /// </remarks>
        public const int CACHE_LINE_SIZE = 128;

        /// <summary>
        ///     Provides padding based on the assumed cache line size.
        /// </summary>
        /// <remarks>
        ///     In concurrent programming, sometimes it is desirable to make sure commonly accessed pieces of data are
        ///     not placed into the same cache line. Updating an atomic value invalidates the whole cache line it
        ///     belongs to, which makes the next access to the same cache line slower for other CPU cores. Use
        ///     <see cref="CachePadding" /> to reduce the chance that independently accessed data shares a cache line.
        /// </remarks>
        [StructLayout(LayoutKind.Sequential, Size = CACHE_LINE_SIZE)]
        public readonly struct CachePadding
        {
            /// <summary>
            ///     Padding byte used for alignment calculation.
            /// </summary>
            private readonly byte _dummy;
        }
    }
}