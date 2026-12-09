using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Requires the <see langword="checked" /> and <see langword="unchecked" /> keywords to appear
    ///     only in the source of the arithmetic wrapper types and their extensions.
    /// </summary>
    /// <remarks>
    ///     The wrapper types are the single place that decides how an overflowing operation behaves, and
    ///     every other member states that decision by calling a helper. Allowing the keyword anywhere else
    ///     would let a member bypass the helper matrix and silently change the overflow policy of the
    ///     surrounding checked compilation. The exemption selects the <c>Types</c> and <c>Extensions</c>
    ///     folders below the <c>rust</c> or <c>Wrapping</c> folder of the repository, because the wrapper
    ///     helpers live there in both projects that consume this analyzer.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer038_CheckedKeywordScope : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The identifier of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "038";

        /// <summary>
        ///     The title of the rule.
        /// </summary>
        private static readonly LocalizableString Title = "Overflow keyword outside the wrapper types";

        /// <summary>
        ///     The message of the rule, formatted with the keyword that was found.
        /// </summary>
        private static readonly LocalizableString MessageFormat = "Call a wrapping helper instead of using the {0} keyword";

        /// <summary>
        ///     Flags a <see langword="checked" /> or <see langword="unchecked" /> keyword outside the wrapper source.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule = new(DIAGNOSTIC_ID, Title, MessageFormat, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Gets the rule reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        /// <summary>
        ///     Registers the callbacks of the four keyword forms.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        /// <remarks>
        ///     The keyword is written as an expression or as a statement, so both forms are analyzed.
        /// </remarks>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeKeyword, SyntaxKind.CheckedExpression, SyntaxKind.UncheckedExpression, SyntaxKind.CheckedStatement, SyntaxKind.UncheckedStatement);
        }

        /// <summary>
        ///     Reports the keyword when it appears outside the wrapper source.
        /// </summary>
        /// <param name="context">The syntax context of the keyword.</param>
        private static void AnalyzeKeyword(SyntaxNodeAnalysisContext context)
        {
            var keyword = context.Node switch
            {
                CheckedExpressionSyntax expression => expression.Keyword,
                CheckedStatementSyntax statement => statement.Keyword,
                _ => default
            };

            if (keyword.RawKind == 0 || IsWrapperSource(context.Node.SyntaxTree))
                return;

            context.ReportDiagnostic(Diagnostic.Create(Rule, keyword.GetLocation(), keyword.ValueText));
        }

        /// <summary>
        ///     Determines whether a syntax tree belongs to the source of the wrapper types or their extensions.
        /// </summary>
        /// <param name="tree">The syntax tree of the analyzed keyword.</param>
        /// <returns><see langword="true" /> when the tree is a wrapper source file; otherwise, <see langword="false" />.</returns>
        private static bool IsWrapperSource(SyntaxTree tree)
        {
            var segments = tree.FilePath.Replace('\\', '/').Split('/');
            for (var i = 1; i < segments.Length; i = i.WrappingAdd(1))
            {
                var folder = segments[i.WrappingSub(1)];
                if (folder != "rust" && folder != "Wrapping")
                    continue;

                var child = segments[i];
                if (child == "Types" || child == "Extensions")
                    return true;
            }

            return false;
        }
    }
}