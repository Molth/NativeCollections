using System;
using System.Runtime.CompilerServices;

#if !NET7_0_OR_GREATER
using System.Runtime.InteropServices;
#endif

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     Provides low-level memory manipulation utilities for spans.
    /// </summary>
    internal static class SpanHelpers
    {
        /// <summary>
        ///     Searches for any value other than the specified <paramref name="value" />.
        /// </summary>
        /// <param name="buffer">The span to search.</param>
        /// <param name="value">The value to exclude from the search.</param>
        /// <typeparam name="T">The type of the values in the span.</typeparam>
        /// <returns>
        ///     <see langword="true" /> if any value other than <paramref name="value" /> is present in the
        ///     span. If all of the values are <paramref name="value" />, returns <see langword="false" />.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool ContainsAnyExcept<T>(ReadOnlySpan<T> buffer, T value) where T : unmanaged, IEquatable<T>
        {
#if NET8_0_OR_GREATER
            return buffer.ContainsAnyExcept(value);
#elif NET7_0_OR_GREATER
            return buffer.IndexOfAnyExcept(value) >= 0;
#else
            ref var reference = ref MemoryMarshal.GetReference(buffer);
            for (var i = 0; i < buffer.Length; i = i.WrappingAdd(1))
            {
                if (!Unsafe.Add(ref reference, Isize.FromI32Unchecked(i)).Equals(value))
                    return true;
            }

            return false;
#endif
        }

        /// <summary>
        ///     Searches for the specified value and returns <see langword="true" /> if found. If not
        ///     found, returns <see langword="false" />. Values are compared using IEquatable{T}.Equals(T).
        /// </summary>
        /// <param name="buffer">The span to search.</param>
        /// <param name="value">The value to search for.</param>
        /// <typeparam name="T">The type of the values in the span.</typeparam>
        /// <returns>
        ///     <see langword="true" /> if <paramref name="value" /> is found in
        ///     <paramref name="buffer" />; otherwise, <see langword="false" />.
        /// </returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool Contains<T>(ReadOnlySpan<T> buffer, T value) where T : unmanaged, IEquatable<T>
        {
#if NET6_0_OR_GREATER
            return buffer.Contains(value);
#else
            return buffer.IndexOf(value) >= 0;
#endif
        }
    }
}