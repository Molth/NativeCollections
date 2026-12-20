using System.Runtime.CompilerServices;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Provides conversions from signed and unsigned integer values to 32-bit signed integers.
    /// </summary>
    internal static class I32
    {
        /// <summary>
        ///     Converts an 8-bit signed integer to 32-bit signed integer using unchecked conversion.
        /// </summary>
        /// <param name="value">The value to convert.</param>
        /// <returns>The converted value.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int FromI8Unchecked(sbyte value) => unchecked(value);

        /// <summary>
        ///     Converts an 8-bit unsigned integer to 32-bit signed integer using unchecked conversion.
        /// </summary>
        /// <param name="value">The value to convert.</param>
        /// <returns>The converted value.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int FromU8Unchecked(byte value) => unchecked(value);

        /// <summary>
        ///     Converts a 16-bit signed integer to 32-bit signed integer using unchecked conversion.
        /// </summary>
        /// <param name="value">The value to convert.</param>
        /// <returns>The converted value.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int FromI16Unchecked(short value) => unchecked(value);

        /// <summary>
        ///     Converts a 16-bit unsigned integer to 32-bit signed integer using unchecked conversion.
        /// </summary>
        /// <param name="value">The value to convert.</param>
        /// <returns>The converted value.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int FromU16Unchecked(ushort value) => unchecked(value);

        /// <summary>
        ///     Converts a character to a 32-bit signed integer using an unchecked conversion.
        /// </summary>
        /// <param name="value">The value to convert.</param>
        /// <returns>The converted value.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int FromCharUnchecked(char value) => unchecked(value);
    }
}