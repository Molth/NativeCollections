using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Requires direct throws with an operand to appear inside <c>ThrowHelpers</c> or a nested type.
    /// </summary>
    /// <remarks>
    ///     Exception creation is centralized so that the messages, the parameter names and the exception types
    ///     stay consistent across the library, and so that a throw site cannot skip the helper that formats the
    ///     message. Both a <see langword="throw" /> statement and a <see langword="throw" /> expression are checked, while a
    ///     bare
    ///     <c>throw;</c> is still allowed, because it rethrows the original exception from a <see langword="catch" /> block
    ///     without creating a new one.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer036_ThrowExpression : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The id of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "036";

        /// <summary>
        ///     The title of the rule.
        /// </summary>
        private static readonly LocalizableString Title = "Throw expression is only allowed in ThrowHelpers";

        /// <summary>
        ///     The message of the rule.
        /// </summary>
        private static readonly LocalizableString MessageFormat = "Move the thrown exception into ThrowHelpers; only a bare throw is allowed elsewhere";

        /// <summary>
        ///     Flags throws with an operand outside <c>ThrowHelpers</c> and its nested types.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule = new(DIAGNOSTIC_ID, Title, MessageFormat, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Gets the rule reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        /// <summary>
        ///     Registers the throw-statement and throw-expression callbacks.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(static compilationContext =>
            {
                var throwHelpersType = compilationContext.Compilation.GetTypeByMetadataName(SR.NATIVE_COLLECTIONS_NAMESPACE + ".ThrowHelpers");
                compilationContext.RegisterSyntaxNodeAction(nodeContext => AnalyzeThrowStatement(nodeContext, throwHelpersType), SyntaxKind.ThrowStatement);
                compilationContext.RegisterSyntaxNodeAction(nodeContext => AnalyzeThrowExpression(nodeContext, throwHelpersType), SyntaxKind.ThrowExpression);
            });
        }

        /// <summary>
        ///     Reports a <see langword="throw" /> statement with an expression that is not written inside <c>ThrowHelpers</c>.
        /// </summary>
        /// <param name="context">The syntax context of the throw statement.</param>
        /// <param name="throwHelpersType">
        ///     The symbol of <c>NativeCollections.ThrowHelpers</c>,
        ///     or <see langword="null" /> when it is absent.
        /// </param>
        private static void AnalyzeThrowStatement(SyntaxNodeAnalysisContext context, INamedTypeSymbol? throwHelpersType)
        {
            var statement = (ThrowStatementSyntax)context.Node;
            if (statement.Expression == null)
                return;

            if (IsInsideThrowHelpers(context, statement.SpanStart, throwHelpersType))
                return;

            context.ReportDiagnostic(Diagnostic.Create(Rule, statement.ThrowKeyword.GetLocation()));
        }

        /// <summary>
        ///     Reports a <see langword="throw" /> expression that is not written inside <c>ThrowHelpers</c>.
        /// </summary>
        /// <param name="context">The syntax context of the throw expression.</param>
        /// <param name="throwHelpersType">
        ///     The symbol of <c>NativeCollections.ThrowHelpers</c>,
        ///     or <see langword="null" /> when it is absent.
        /// </param>
        private static void AnalyzeThrowExpression(SyntaxNodeAnalysisContext context, INamedTypeSymbol? throwHelpersType)
        {
            var expression = (ThrowExpressionSyntax)context.Node;
            if (IsInsideThrowHelpers(context, expression.SpanStart, throwHelpersType))
                return;

            context.ReportDiagnostic(Diagnostic.Create(Rule, expression.ThrowKeyword.GetLocation()));
        }

        /// <summary>
        ///     Determines whether the position is written inside <c>ThrowHelpers</c> or one of its nested types.
        /// </summary>
        /// <param name="context">The syntax context of the throw node.</param>
        /// <param name="position">The position of the throw node.</param>
        /// <param name="throwHelpersType">
        ///     The symbol of <c>NativeCollections.ThrowHelpers</c>,
        ///     or <see langword="null" /> when it is absent.
        /// </param>
        /// <returns>
        ///     <see langword="true" /> when the code belongs to <c>ThrowHelpers</c>;
        ///     otherwise, <see langword="false" />.
        /// </returns>
        private static bool IsInsideThrowHelpers(SyntaxNodeAnalysisContext context, int position, INamedTypeSymbol? throwHelpersType)
        {
            if (throwHelpersType == null)
                return false;

            var enclosingSymbol = context.SemanticModel.GetEnclosingSymbol(position, context.CancellationToken);
            for (var type = enclosingSymbol?.ContainingType; type != null; type = type.ContainingType)
            {
                if (SymbolEqualityComparer.Default.Equals(type, throwHelpersType))
                    return true;
            }

            return false;
        }
    }
}