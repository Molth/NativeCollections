using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// ReSharper disable ALL

namespace NativeCollections
{
    /// <summary>
    ///     This class contains methods that are mainly used to manage native memory.
    /// </summary>
    [Customizable("public static void* AlignedAlloc(nuint byteCount, nuint alignment)", "public static void* AlignedAllocZeroed(nuint byteCount, nuint alignment)", "public static void AlignedFree(void* ptr)")]
#if NET6_0_OR_GREATER
    [BindingType(typeof(NativeMemory))]
#else
    [BindingType(typeof(Marshal))]
#endif
    public static unsafe class NativeMemoryAllocator
    {
        /// <summary>
        ///     The process exit code reported by the default abort callback.
        /// </summary>
        private const int ERROR_OUTOFMEMORY = 8;

        /// <summary>
        ///     Allocates an aligned block of memory of the specified size and alignment, in bytes.
        /// </summary>
        private static delegate* managed<nuint, nuint, void*> _alignedAlloc;

        /// <summary>
        ///     Allocates and zeroes an aligned block of memory of the specified size and alignment, in bytes.
        /// </summary>
        private static delegate* managed<nuint, nuint, void*> _alignedAllocZeroed;

        /// <summary>
        ///     Frees an aligned block of memory.
        /// </summary>
        private static delegate* managed<void*, void> _alignedFree;

        /// <summary>
        ///     Abort callback invoked when memory allocation fails.
        /// </summary>
        /// <remarks>
        ///     The callback runs before the failure is reported to the caller. The default callback
        ///     terminates the process with <see cref="ERROR_OUTOFMEMORY" />. A callback installed with
        ///     <see cref="Custom" /> may return instead, but the allocation still fails: once the callback
        ///     returns, the allocating method throws <see cref="OutOfMemoryException" />.
        /// </remarks>
        private static delegate* managed<void> _abort;

        /// <summary>
        ///     Installs the default allocation-failure callback.
        /// </summary>
        /// <remarks>
        ///     The default callback terminates the process with <see cref="ERROR_OUTOFMEMORY" />, so an
        ///     exhausted heap is reported as a fatal condition instead of a recoverable exception.
        ///     <see cref="Custom" /> replaces it.
        /// </remarks>
        static NativeMemoryAllocator() => _abort = &OutOfMemory;

        /// <summary>
        ///     Terminates the process with <see cref="ERROR_OUTOFMEMORY" />.
        /// </summary>
        /// <remarks>This is the default <see cref="_abort" /> callback.</remarks>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void OutOfMemory() => Environment.Exit(ERROR_OUTOFMEMORY);

        /// <summary>
        ///     Configures custom memory allocation handlers.
        /// </summary>
        /// <param name="alignedAlloc">
        ///     The callback used to allocate aligned memory, or <see langword="null" /> to use the built-in allocation
        ///     path.
        /// </param>
        /// <param name="alignedAllocZeroed">
        ///     The callback used to allocate zeroed aligned memory, or <see langword="null" /> to allocate through
        ///     <see cref="AlignedAlloc(nuint, nuint)" /> and zero the requested bytes.
        /// </param>
        /// <param name="alignedFree">
        ///     The callback used to free aligned memory. It receives the pointer passed to <see cref="AlignedFree" />,
        ///     including null. If the callback is <see langword="null" />, the built-in free path is used.
        /// </param>
        /// <param name="abort">
        ///     The callback invoked when the built-in allocator throws <see cref="OutOfMemoryException" /> or a
        ///     configured allocation callback returns <see langword="null" />. A <see langword="null" /> callback
        ///     selects the default behavior that terminates the process with <see cref="ERROR_OUTOFMEMORY" />.
        /// </param>
        /// <remarks>
        ///     When the abort callback returns, the allocating method throws <see cref="OutOfMemoryException" />.
        /// </remarks>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Custom(delegate* managed<nuint, nuint, void*> alignedAlloc, delegate* managed<nuint, nuint, void*> alignedAllocZeroed, delegate* managed<void*, void> alignedFree, delegate* managed<void> abort = null)
        {
            _alignedAlloc = alignedAlloc;
            _alignedAllocZeroed = alignedAllocZeroed;
            _alignedFree = alignedFree;
            _abort = abort != null ? abort : &OutOfMemory;
        }

        /// <summary>
        ///     Allocates aligned storage for unmanaged elements.
        /// </summary>
        /// <param name="elementCount">The count, in elements, of the block to allocate.</param>
        /// <typeparam name="T">The unmanaged element type of the block to allocate.</typeparam>
        /// <returns>A pointer to the allocated aligned block of memory.</returns>
        /// <exception cref="OverflowException">
        ///     Thrown when the byte count required for <paramref name="elementCount" /> elements exceeds the maximum native-sized
        ///     unsigned value.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required byte count plus alignment and allocation metadata exceeds the maximum
        ///     native-sized unsigned value when using the built-in native allocator in the .NET Standard 2.1
        ///     or .NET 5 builds.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed value when using the built-in native allocator in the .NET Standard 2.1
        ///     or .NET 5 builds.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when the built-in allocator reports insufficient memory and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when a configured allocation callback returns <see langword="null" /> and the configured abort callback
        ///     returns.
        /// </exception>
        /// <remarks>
        ///     The default abort callback terminates the process.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static T* AlignedAlloc<T>(nuint elementCount) where T : unmanaged
        {
            var byteCount = elementCount * Usize.FromI32Unchecked(Unsafe.SizeOf<T>());
            return (T*)AlignedAlloc(byteCount, UnsafeUtilities.AlignOf<T>());
        }

        /// <summary>
        ///     Allocates aligned storage for unmanaged elements and clears the requested bytes.
        /// </summary>
        /// <param name="elementCount">The count, in elements, of the block to allocate.</param>
        /// <typeparam name="T">The unmanaged element type of the block to allocate.</typeparam>
        /// <returns>A pointer to the allocated and zeroed aligned block of memory.</returns>
        /// <exception cref="OverflowException">
        ///     Thrown when the byte count required for <paramref name="elementCount" /> elements exceeds the maximum native-sized
        ///     unsigned value.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required byte count plus alignment and allocation metadata exceeds the maximum
        ///     native-sized unsigned value when using the built-in native allocator in the .NET Standard 2.1
        ///     or .NET 5 builds.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed value when using the built-in native allocator in the .NET Standard 2.1
        ///     or .NET 5 builds.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when the built-in allocator reports insufficient memory and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when a configured allocation callback returns <see langword="null" /> and the configured abort callback
        ///     returns.
        /// </exception>
        /// <remarks>
        ///     The default abort callback terminates the process.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static T* AlignedAllocZeroed<T>(nuint elementCount) where T : unmanaged
        {
            var byteCount = elementCount * Usize.FromI32Unchecked(Unsafe.SizeOf<T>());
            return (T*)AlignedAllocZeroed(byteCount, UnsafeUtilities.AlignOf<T>());
        }

        /// <summary>
        ///     Allocates an aligned block of memory of the specified size and alignment, in bytes.
        /// </summary>
        /// <param name="byteCount">The size, in bytes, of the block to allocate.</param>
        /// <param name="alignment">
        ///     The alignment, in bytes, of the block to allocate. This must be a power of <c>2</c>.
        /// </param>
        /// <returns>A pointer to the allocated aligned block of memory.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown when <paramref name="alignment" /> is not a power of two.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required byte count plus alignment and allocation metadata exceeds the maximum
        ///     native-sized unsigned value when using the built-in native allocator in the .NET Standard 2.1
        ///     or .NET 5 builds.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed value when using the built-in native allocator in the .NET Standard 2.1
        ///     or .NET 5 builds.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when the built-in allocator reports insufficient memory and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when a configured allocation callback returns <see langword="null" /> and the configured abort callback
        ///     returns.
        /// </exception>
        /// <remarks>
        ///     The default abort callback terminates the process.
        /// </remarks>
        [Customizable]
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void* AlignedAlloc(nuint byteCount, nuint alignment)
        {
            void* ptr;
            var alignedAlloc = _alignedAlloc;
            if (alignedAlloc != null)
            {
                ThrowHelpers.ThrowIfAlignmentNotBePow2(alignment, ExceptionArgument.alignment);
                ptr = alignedAlloc(byteCount, alignment);
                if (ptr == null)
                {
                    var abort = _abort;
                    if (abort != null)
                        abort();

                    ThrowHelpers.ThrowOutOfMemoryException();
                }

                return ptr;
            }

#if NET6_0_OR_GREATER
            try
            {
                return NativeMemory.AlignedAlloc(byteCount, alignment);
            }
            catch (OutOfMemoryException)
            {
                var abort = _abort;
                if (abort != null)
                    abort();

                throw;
            }
#else
            ThrowHelpers.ThrowIfAlignmentNotBePow2(alignment, ExceptionArgument.alignment);
            var byteOffset = alignment.WrappingAdd(Usize.FromI32Unchecked(Unsafe.SizeOf<nuint>()).WrappingSub(Usize.FromI32Unchecked(1)));
            try
            {
                var allocationSize = Isize.FromUsize(byteCount + byteOffset);
                ptr = (void*)Usize.FromIsizeUnchecked(Marshal.AllocHGlobal(allocationSize));
            }
            catch (OutOfMemoryException)
            {
                var abort = _abort;
                if (abort != null)
                    abort();

                throw;
            }

            var result = (void*)(Usize.FromPtrUnchecked(ptr).WrappingAdd(byteOffset) & ~alignment.WrappingSub(Usize.FromI32Unchecked(1)));
            Unsafe.Subtract(ref Unsafe.AsRef<nuint>(result), 1) = Usize.FromPtrUnchecked(ptr);
            return result;
#endif
        }

        /// <summary>
        ///     Allocates and zeroes an aligned block of memory of the specified size and alignment, in bytes.
        /// </summary>
        /// <param name="byteCount">The size, in bytes, of the block to allocate.</param>
        /// <param name="alignment">
        ///     The alignment, in bytes, of the block to allocate. This must be a power of <c>2</c>.
        /// </param>
        /// <returns>A pointer to the allocated and zeroed aligned block of memory.</returns>
        /// <exception cref="ArgumentException">
        ///     Thrown when <paramref name="alignment" /> is not a power of two.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required byte count plus alignment and allocation metadata exceeds the maximum
        ///     native-sized unsigned value when using the built-in native allocator in the .NET Standard 2.1
        ///     or .NET 5 builds.
        /// </exception>
        /// <exception cref="OverflowException">
        ///     Thrown when the required allocation size is representable as a native-sized unsigned value but exceeds
        ///     the maximum native-sized signed value when using the built-in native allocator in the .NET Standard 2.1
        ///     or .NET 5 builds.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when the built-in allocator reports insufficient memory and the configured abort callback returns.
        /// </exception>
        /// <exception cref="OutOfMemoryException">
        ///     Thrown when a configured allocation callback returns <see langword="null" /> and the configured abort callback
        ///     returns.
        /// </exception>
        /// <remarks>
        ///     The default abort callback terminates the process.
        /// </remarks>
        [Customizable]
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void* AlignedAllocZeroed(nuint byteCount, nuint alignment)
        {
            var alignedAllocZeroed = _alignedAllocZeroed;
            if (alignedAllocZeroed != null)
            {
                ThrowHelpers.ThrowIfAlignmentNotBePow2(alignment, ExceptionArgument.alignment);
                var ptr = alignedAllocZeroed(byteCount, alignment);
                if (ptr == null)
                {
                    var abort = _abort;
                    if (abort != null)
                        abort();

                    ThrowHelpers.ThrowOutOfMemoryException();
                }

                return ptr;
            }

            var result = AlignedAlloc(byteCount, alignment);
            UnsafeUtilities.Set(ref Unsafe.AsRef<byte>(result), U8.FromI32Unchecked(0), byteCount);
            return result;
        }

        /// <summary>
        ///     Frees an aligned block of memory.
        /// </summary>
        /// <param name="ptr">A pointer to the aligned block of memory that should be freed.</param>
        [Customizable]
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void AlignedFree(void* ptr)
        {
            var alignedFree = _alignedFree;
            if (alignedFree != null)
            {
                alignedFree(ptr);
                return;
            }

#if NET6_0_OR_GREATER
            NativeMemory.AlignedFree(ptr);
#else
            if (ptr == null)
                return;

            Marshal.FreeHGlobal(Isize.FromUsizeUnchecked(Unsafe.Subtract(ref Unsafe.AsRef<nuint>(ptr), 1)));
#endif
        }
    }
}