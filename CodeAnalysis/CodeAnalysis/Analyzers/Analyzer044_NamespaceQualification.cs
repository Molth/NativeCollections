using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Requires member code to refer to namespace members through a using directive instead of a
    ///     namespace-qualified name.
    /// </summary>
    /// <remarks>
    ///     The rule applies only to code. Documentation comment crefs are checked by DESIGN037, while
    ///     using directives and namespace declarations necessarily contain qualified names of their own.
    ///     A qualification whose left side resolves to a type is retained because it names a nested type
    ///     or member rather than redundantly spelling a namespace.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer044_NamespaceQualification : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The id of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "044";

        /// <summary>
        ///     The title of the rule.
        /// </summary>
        private static readonly LocalizableString Title = "Use a using directive for namespace-qualified names";

        /// <summary>
        ///     The message of the rule; the placeholder is the qualified name that should be shortened.
        /// </summary>
        private static readonly LocalizableString MessageFormat = "Use a using directive instead of the namespace-qualified name '{0}'";

        /// <summary>
        ///     Flags a namespace-qualified name in member code.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule = new(DIAGNOSTIC_ID, Title, MessageFormat, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Gets the rule reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        /// <summary>
        ///     Registers the qualified-name callbacks.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeQualifiedName, SyntaxKind.QualifiedName, SyntaxKind.AliasQualifiedName, SyntaxKind.SimpleMemberAccessExpression);
        }

        /// <summary>
        ///     Reports the outermost qualified name when its qualifier resolves to a namespace.
        /// </summary>
        /// <param name="context">The syntax context of the qualified name.</param>
        private static void AnalyzeQualifiedName(SyntaxNodeAnalysisContext context)
        {
            if (context.Node is MemberAccessExpressionSyntax access)
            {
                if (access.Expression is not (NameSyntax or MemberAccessExpressionSyntax) || context.SemanticModel.GetSymbolInfo(access.Expression).Symbol is not INamespaceOrTypeSymbol || context.SemanticModel.GetSymbolInfo(access).Symbol is not INamedTypeSymbol)
                    return;

                if ((access.Parent is MemberAccessExpressionSyntax outer && context.SemanticModel.GetSymbolInfo(outer).Symbol is INamedTypeSymbol) || IsExcluded(access))
                    return;

                var left = access.Expression;
                while (left is MemberAccessExpressionSyntax member)
                    left = member.Expression;

                if (left is NameSyntax name && IsNamespaceQualifier(context.SemanticModel, name))
                    context.ReportDiagnostic(Diagnostic.Create(Rule, access.GetLocation(), access.ToString()));

                return;
            }

            if (IsExcluded(context.Node) || IsNestedQualifiedName(context.Node))
                return;

            if (context.Node is AliasQualifiedNameSyntax aliasQualifiedName)
            {
                if (aliasQualifiedName.Alias.Identifier.IsKind(SyntaxKind.GlobalKeyword) && (aliasQualifiedName.Parent is not MemberAccessExpressionSyntax memberAccess || (context.SemanticModel.GetSymbolInfo(aliasQualifiedName).Symbol is INamedTypeSymbol && context.SemanticModel.GetSymbolInfo(memberAccess).Symbol is not INamedTypeSymbol)))
                    context.ReportDiagnostic(Diagnostic.Create(Rule, aliasQualifiedName.GetLocation(), aliasQualifiedName.ToString()));

                return;
            }

            var qualifiedName = (QualifiedNameSyntax)context.Node;
            if (IsNamespaceQualifier(context.SemanticModel, qualifiedName.Left))
                context.ReportDiagnostic(Diagnostic.Create(Rule, qualifiedName.GetLocation(), qualifiedName.ToString()));
        }

        /// <summary>
        ///     Determines whether the leftmost name of a qualification resolves to a namespace.
        /// </summary>
        /// <param name="semanticModel">The semantic model that resolves the name.</param>
        /// <param name="left">The left side of the qualified name.</param>
        /// <returns>
        ///     <see langword="true" /> when the leftmost name resolves to a namespace; otherwise,
        ///     <see langword="false" />.
        /// </returns>
        private static bool IsNamespaceQualifier(SemanticModel semanticModel, NameSyntax left)
        {
            while (left is QualifiedNameSyntax qualifiedLeft)
                left = qualifiedLeft.Left;

            if (left is AliasQualifiedNameSyntax alias)
                return alias.Alias.Identifier.IsKind(SyntaxKind.GlobalKeyword);

            if (left is not IdentifierNameSyntax identifier)
                return false;

            foreach (var symbol in semanticModel.LookupNamespacesAndTypes(identifier.SpanStart, name: identifier.Identifier.ValueText))
            {
                if (symbol is INamespaceSymbol)
                    return true;
            }

            return false;
        }

        /// <summary>
        ///     Determines whether the name belongs to a declaration that owns its qualification syntax.
        /// </summary>
        /// <param name="node">The name to inspect.</param>
        /// <returns>
        ///     <see langword="true" /> when the name is in a using directive, namespace declaration or
        ///     documentation comment; otherwise, <see langword="false" />.
        /// </returns>
        private static bool IsExcluded(SyntaxNode node) => node.Parent is BaseNamespaceDeclarationSyntax || node.AncestorsAndSelf().Any(static ancestor => ancestor is UsingDirectiveSyntax or DocumentationCommentTriviaSyntax);

        /// <summary>
        ///     Determines whether a qualified name is an inner part of a larger qualified name.
        /// </summary>
        /// <param name="node">The name to inspect.</param>
        /// <returns>
        ///     <see langword="true" /> when an enclosing qualified-name node owns the complete spelling;
        ///     otherwise, <see langword="false" />.
        /// </returns>
        private static bool IsNestedQualifiedName(SyntaxNode node) => node.Parent is QualifiedNameSyntax or AliasQualifiedNameSyntax;
    }
}