using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Requires <c>while (true)</c> instead of <c>for (;;)</c>.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer048_InfiniteLoop : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The id of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "048";

        /// <summary>
        ///     Flags a for statement with an empty header.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule = new(DIAGNOSTIC_ID, "Infinite loop syntax", "Use 'while (true)' instead of 'for (;;)'", SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Gets the rule reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        /// <summary>
        ///     Registers the for statement callback.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeForStatement, SyntaxKind.ForStatement);
        }

        /// <summary>
        ///     Reports a loop with no initializer, condition, or iterator.
        /// </summary>
        /// <param name="context">The syntax context of the loop.</param>
        private static void AnalyzeForStatement(SyntaxNodeAnalysisContext context)
        {
            var loop = (ForStatementSyntax)context.Node;
            if (loop.Declaration is null && loop.Initializers.Count == 0 && loop.Condition is null && loop.Incrementors.Count == 0 && !loop.OpenParenToken.IsMissing && !loop.FirstSemicolonToken.IsMissing && !loop.SecondSemicolonToken.IsMissing && !loop.CloseParenToken.IsMissing)
                context.ReportDiagnostic(Diagnostic.Create(Rule, loop.ForKeyword.GetLocation()));
        }
    }
}