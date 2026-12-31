using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Requires local functions to follow the last non-local-function statement when that statement in
    ///     their statement list is a return.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer047_LocalFunctionPlacement : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The id of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "047";

        /// <summary>
        ///     Flags a local function followed by a final non-local-function statement that is a return.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule = new(DIAGNOSTIC_ID, "Local function placement", "Move local function '{0}' after the final return statement", SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Gets the rule reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        /// <summary>
        ///     Registers the local function callback.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeLocalFunction, SyntaxKind.LocalFunctionStatement);
        }

        /// <summary>
        ///     Checks the last statement other than a local function in the same statement list.
        /// </summary>
        /// <param name="context">The syntax context of the local function.</param>
        private static void AnalyzeLocalFunction(SyntaxNodeAnalysisContext context)
        {
            var function = (LocalFunctionStatementSyntax)context.Node;
            var scope = function.Parent is GlobalStatementSyntax global ? global.Parent : function.Parent;
            if (scope == null)
                return;

            foreach (var child in scope.ChildNodesAndTokens().Reverse())
            {
                if (child.SpanStart <= function.SpanStart)
                    return;

                var node = child.AsNode();
                var statement = node is GlobalStatementSyntax topLevel ? topLevel.Statement : node as StatementSyntax;
                if (statement is null or LocalFunctionStatementSyntax)
                    continue;

                while (statement is LabeledStatementSyntax labeled)
                    statement = labeled.Statement;

                if (statement is ReturnStatementSyntax)
                    context.ReportDiagnostic(Diagnostic.Create(Rule, function.Identifier.GetLocation(), function.Identifier.ValueText));

                return;
            }
        }
    }
}