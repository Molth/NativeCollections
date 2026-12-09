using System.Runtime.CompilerServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Provides arithmetic helpers for characters.
    /// </summary>
    internal static class CharExtensions
    {
        /// <summary>
        ///     Subtracts one character value from another using unchecked arithmetic.
        /// </summary>
        /// <param name="value">The value from which to subtract.</param>
        /// <param name="other">The value to subtract.</param>
        /// <returns>The wrapped difference as a character.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static char WrappingSub(this char value, char other) => Char.FromI32Unchecked(I32.FromCharUnchecked(value).WrappingSub(I32.FromCharUnchecked(other)));
    }
}