using System.Runtime.CompilerServices;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Provides conversions from signed and unsigned integer values to 64-bit unsigned integers.
    /// </summary>
    internal static class U64
    {
        /// <summary>
        ///     Converts a 64-bit signed integer to 64-bit unsigned integer using unchecked conversion.
        /// </summary>
        /// <param name="value">The value to convert.</param>
        /// <returns>The converted value.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong FromI64Unchecked(long value) => unchecked((ulong)value);
    }
}