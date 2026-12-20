#pragma warning disable CS8019
using System.Runtime.CompilerServices;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Provides the strings shared by the analyzers and code fixes of this project.
    /// </summary>
    internal static class SR
    {
        /// <summary>
        ///     The prefix of the diagnostics that guard raw pointer usage.
        /// </summary>
        public const string DIAGNOSTIC_ID_PTR = "PTR";

        /// <summary>
        ///     The prefix of the diagnostics that guard the public API shape and overflow-aware arithmetic.
        /// </summary>
        public const string DIAGNOSTIC_ID_DESIGN = "DESIGN";

        /// <summary>
        ///     The category reported for every diagnostic of this project.
        /// </summary>
        public const string CATEGORY_SAFETY = "Safety";

        /// <summary>
        ///     The metadata name of the <c>System.Runtime.CompilerServices.Unsafe</c> helper type.
        /// </summary>
        /// <remarks>
        ///     Matching is done on the resolved symbol, never on syntax, so a
        ///     user-declared type named <see cref="Unsafe" /> is not mistaken for the BCL helper.
        /// </remarks>
        public const string UNSAFE_TYPE_NAME = "System.Runtime.CompilerServices.Unsafe";

        /// <summary>
        ///     The metadata name of the <c>UnsafeHelpers</c> wrapper that forwards to
        ///     <see cref="Unsafe" />.
        /// </summary>
        /// <remarks>
        ///     The wrapper forwards the element-offset helpers to the BCL type, so the rules that
        ///     constrain those helpers apply to both names.
        /// </remarks>
        public const string UNSAFE_HELPERS_TYPE_NAME = NATIVE_COLLECTIONS_NAMESPACE + ".UnsafeHelpers";

        /// <summary>
        ///     The metadata name of the <c>System.Buffer</c> type.
        /// </summary>
        public const string MEMORY_TYPE_NAME = "System.Buffer";

        /// <summary>
        ///     The metadata name of the <c>System.Runtime.InteropServices.NativeMemory</c> type.
        /// </summary>
        public const string NATIVE_MEMORY_TYPE_NAME = "System.Runtime.InteropServices.NativeMemory";

        /// <summary>
        ///     The root namespace of the analyzer project, which declares its own copies of
        ///     the arithmetic helpers used to validate the analyzer sources themselves.
        /// </summary>
        public const string CODE_ANALYSIS_NAMESPACE = "Roslyn";

        /// <summary>
        ///     The root namespace of the analyzed library.
        /// </summary>
        /// <remarks>
        ///     Numeric helper exemptions also cover the analyzer's copies in <c>Roslyn</c>.
        /// </remarks>
        public const string NATIVE_COLLECTIONS_NAMESPACE = "NativeCollections";

        /// <summary>
        ///     The metadata name of the <c>UnsafeUtilities</c> type that implements the
        ///     low-level memory helpers of the analyzed library.
        /// </summary>
        /// <remarks>
        ///     The type is the only exemption of the raw memory helper rule, because its members
        ///     are the implementations that the rule redirects the rest of the library to.
        /// </remarks>
        public const string UNSAFE_UTILITIES_TYPE_NAME = NATIVE_COLLECTIONS_NAMESPACE + ".UnsafeUtilities";

        /// <summary>
        ///     The name of the wrapper type of <see cref="int" />, used for the unit step of an increment or decrement.
        /// </summary>
        public const string INT32_TYPE_NAME = "I32";

        /// <summary>
        ///     The name of the native-sized signed wrapper type of the analyzed library.
        /// </summary>
        public const string ISIZE_TYPE_NAME = "Isize";

        /// <summary>
        ///     The name of the native-sized unsigned wrapper used for pointer addresses.
        /// </summary>
        public const string USIZE_TYPE_NAME = "Usize";

        /// <summary>
        ///     The name that the pointer diagnostics use for a value that converts from a pointer.
        /// </summary>
        /// <remarks>
        ///     The analyzed library has no pointer wrapper type, so the name is used
        ///     for the message and for the pointer conversion helper lookup only.
        /// </remarks>
        public const string PTR_TYPE_NAME = "Ptr";
    }
}