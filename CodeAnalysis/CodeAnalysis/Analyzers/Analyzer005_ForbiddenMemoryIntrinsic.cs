using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Requires the raw byte-copy and byte-fill helpers of the BCL to be replaced by the
    ///     equivalent members of <c>UnsafeUtilities</c>.
    /// </summary>
    /// <remarks>
    ///     The BCL exposes the same low-level operations through several types whose names differ
    ///     only by the argument kind, which makes the intent of a call hard to review. Restricting
    ///     these operations to <c>UnsafeUtilities</c> keeps the byte-level primitives in one place,
    ///     where their contracts are documented. <c>UnsafeUtilities</c> itself is exempt, because it
    ///     is the implementation of those operations.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer005_ForbiddenMemoryIntrinsic : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The id of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_PTR + "005";

        /// <summary>
        ///     The title of the rule.
        /// </summary>
        private static readonly LocalizableString Title = "Use UnsafeUtilities memory helpers";

        /// <summary>
        ///     The message of the rule; the placeholders are the invoked member and its replacement.
        /// </summary>
        private static readonly LocalizableString MessageFormat = "Replace {0} with {1}";

        /// <summary>
        ///     Flags a raw memory helper that has an equivalent in <c>UnsafeUtilities</c>.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule = new(DIAGNOSTIC_ID, Title, MessageFormat, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Gets the rule reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        /// <summary>
        ///     Registers the invocation callback.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
        }

        /// <summary>
        ///     Reports a call to a raw memory copy or fill helper outside <c>UnsafeUtilities</c>.
        /// </summary>
        /// <param name="context">The syntax context of the invocation.</param>
        /// <remarks>
        ///     The invoked member is identified by its resolved symbol rather than by its syntax,
        ///     so an alias or a <c>using static</c> directive is reported as well, and a member with
        ///     the same name from another type is not. The call site is exempt when it is declared
        ///     inside <c>UnsafeUtilities</c>, including its nested types.
        /// </remarks>
        private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
        {
            if (IsInsideUnsafeUtilities(context.ContainingSymbol))
                return;

            var invocation = (InvocationExpressionSyntax)context.Node;
            if (context.SemanticModel.GetSymbolInfo(invocation).Symbol is not IMethodSymbol method)
                return;

            var replacement = GetReplacement(method);
            if (replacement == null)
                return;

            context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.GetLocation(), $"{method.ContainingType.Name}.{method.Name}", replacement));
        }

        /// <summary>
        ///     Determines whether the symbol is declared inside <c>UnsafeUtilities</c>.
        /// </summary>
        /// <param name="symbol">The symbol of the declaration that contains the call site.</param>
        /// <returns>
        ///     <see langword="true" /> when the containing type or one of its enclosing types
        ///     is <c>UnsafeUtilities</c>; otherwise, <see langword="false" />.
        /// </returns>
        private static bool IsInsideUnsafeUtilities(ISymbol? symbol)
        {
            for (var type = symbol?.ContainingType; type != null; type = type.ContainingType)
            {
                if (type.ToDisplayString() == SR.UNSAFE_UTILITIES_TYPE_NAME)
                    return true;
            }

            return false;
        }

        /// <summary>
        ///     Gets the <c>UnsafeUtilities</c> member that replaces the invoked helper.
        /// </summary>
        /// <param name="method">The resolved invocation method.</param>
        /// <returns>
        ///     The replacement member, or <see langword="null" /> when the method is not a forbidden helper.
        /// </returns>
        /// <remarks>
        ///     Buffer and NativeMemory copies list both Copy and Move to account for overlapping
        ///     ranges. The Unsafe block-copy methods require non-overlapping ranges.
        /// </remarks>
        private static string? GetReplacement(IMethodSymbol method)
        {
            var containingType = method.ContainingType;
            if (HelperFacts.IsFrameworkType(containingType, SR.UNSAFE_TYPE_NAME))
            {
                switch (method.Name)
                {
                    case "CopyBlock":
                    case "CopyBlockUnaligned":
                        return "UnsafeUtilities.Copy";

                    case "InitBlock":
                    case "InitBlockUnaligned":
                        return "UnsafeUtilities.Set";
                }

                return null;
            }

            if (HelperFacts.IsFrameworkType(containingType, SR.MEMORY_TYPE_NAME) && method.Name == "MemoryCopy")
                return "UnsafeUtilities.Copy or UnsafeUtilities.Move";

            if (!HelperFacts.IsFrameworkType(containingType, SR.NATIVE_MEMORY_TYPE_NAME))
                return null;

            switch (method.Name)
            {
                case "Copy":
                    return "UnsafeUtilities.Copy or UnsafeUtilities.Move";

                case "Fill":
                    return "UnsafeUtilities.Set";

                default:
                    return null;
            }
        }
    }
}