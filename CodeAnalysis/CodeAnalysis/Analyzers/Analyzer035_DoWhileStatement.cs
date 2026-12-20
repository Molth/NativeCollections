using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Requires a loop with a trailing condition to be written as an unconditional loop with an explicit exit.
    /// </summary>
    /// <remarks>
    ///     A <see langword="do" />-<see langword="while" /> statement keeps its condition at the bottom, away from the loop
    ///     header that the
    ///     reader checks first, and the single-pass guarantee is easy to miss. A <c>while (true)</c> loop states
    ///     at the top that the loop runs until a branch leaves it, so every exit is written as a <see langword="break" /> next
    ///     to the branch that reaches it.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer035_DoWhileStatement : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The prefix of the rule of this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "035";

        /// <summary>
        ///     The title of <c>DESIGN035_1</c>.
        /// </summary>
        private static readonly LocalizableString Title001 = "Do-while statement is not allowed";

        /// <summary>
        ///     The message of <c>DESIGN035_1</c>.
        /// </summary>
        private static readonly LocalizableString MessageFormat001 = "Replace the do-while loop with a while (true) loop";

        /// <summary>
        ///     Flags a <see langword="do" />-<see langword="while" /> statement.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule001 = new(DIAGNOSTIC_ID + "_1", Title001, MessageFormat001, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Gets the rule reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule001];

        /// <summary>
        ///     Registers the loop callback.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeDoStatement, SyntaxKind.DoStatement);
        }

        /// <summary>
        ///     Reports a <see langword="do" />-<see langword="while" /> statement at its keyword.
        /// </summary>
        /// <param name="context">The syntax context of the loop statement.</param>
        private static void AnalyzeDoStatement(SyntaxNodeAnalysisContext context)
        {
            var statement = (DoStatementSyntax)context.Node;
            context.ReportDiagnostic(Diagnostic.Create(Rule001, statement.DoKeyword.GetLocation()));
        }
    }
}