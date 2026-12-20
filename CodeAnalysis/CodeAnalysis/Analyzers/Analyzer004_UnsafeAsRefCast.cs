#pragma warning disable CS8019
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Prohibits an explicit cast in the argument of <see cref="Unsafe.AsRef{T}(void*)" />
    ///     .
    /// </summary>
    /// <remarks>
    ///     A pointer can be passed directly, but a native integer requires conversion to a pointer
    ///     before the call. The type argument identifies the result type, and a genuine
    ///     reinterpretation must use <see cref="Unsafe.As{TFrom, TTo}(ref TFrom)" /> so that
    ///     both types stay visible.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer004_UnsafeAsRefCast : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The id of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_PTR + "004";

        /// <summary>
        ///     The title of the rule.
        /// </summary>
        private static readonly LocalizableString Title = "Explicit cast is prohibited in Unsafe.AsRef<T>() argument";

        /// <summary>
        ///     The message of the rule; the placeholder is the type argument of
        ///     <see cref="Unsafe.AsRef{T}(void*)" />.
        /// </summary>
        private static readonly LocalizableString MessageFormat = "Unsafe.AsRef<{0}> does not allow explicit casts in its argument";

        /// <summary>
        ///     Flags a cast expression passed to the pointer overload of
        ///     <see cref="Unsafe.AsRef{T}(void*)" />.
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
        ///     Reports a cast expression used as the argument of
        ///     <see cref="Unsafe.AsRef{T}(void*)" />.
        /// </summary>
        /// <param name="context">The syntax context of the invocation.</param>
        /// <remarks>
        ///     The invocation is resolved semantically, so a user-declared type named
        ///     <see cref="Unsafe" />
        ///     is ignored. Redundant parentheses around the cast are unwrapped before the check.
        /// </remarks>
        private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
        {
            var invocation = (InvocationExpressionSyntax)context.Node;
            if (context.SemanticModel.GetSymbolInfo(invocation).Symbol is not IMethodSymbol { Name: "AsRef", TypeArguments.Length: 1, Parameters.Length: 1 } method || !HelperFacts.IsFrameworkType(method.ContainingType, SR.UNSAFE_TYPE_NAME))
                return;

            if (method.Parameters[0].Type is not IPointerTypeSymbol { PointedAtType.SpecialType: SpecialType.System_Void } || invocation.ArgumentList.Arguments.Count != 1)
                return;

            var argument = invocation.ArgumentList.Arguments[0].Expression;
            if (SyntaxHelpers.UnwrapContext(argument) is CastExpressionSyntax)
                context.ReportDiagnostic(Diagnostic.Create(Rule, argument.GetLocation(), method.TypeArguments[0].ToDisplayString()));
        }
    }
}