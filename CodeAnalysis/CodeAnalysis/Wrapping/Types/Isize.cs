using System.Runtime.CompilerServices;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Provides conversions from 32-bit signed integers to native-sized signed integers.
    /// </summary>
    internal static class Isize
    {
        /// <summary>
        ///     Converts a 32-bit signed integer to a native-sized signed integer using an unchecked conversion.
        /// </summary>
        /// <param name="value">The value to convert.</param>
        /// <returns>The converted value.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static nint FromI32Unchecked(int value) => unchecked(value);
    }
}