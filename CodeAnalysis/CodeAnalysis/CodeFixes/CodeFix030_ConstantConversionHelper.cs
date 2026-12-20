using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Replaces a constant conversion helper with the suffixed literal of its target type.
    /// </summary>
    /// <remarks>
    ///     The fix is only offered for the diagnostics of <see cref="Analyzer030_ConstantConversionHelper" />,
    ///     whose argument is a numeric literal. The literal keeps the text of the original number, so a
    ///     decimal, hexadecimal or binary spelling is preserved and only the type suffix is added.
    /// </remarks>
    [ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(CodeFix030_ConstantConversionHelper))]
    [Shared]
    internal sealed class CodeFix030_ConstantConversionHelper : CodeFixProvider
    {
        /// <summary>
        ///     The ids of the diagnostics that this provider fixes.
        /// </summary>
        public override ImmutableArray<string> FixableDiagnosticIds => [Analyzer030_ConstantConversionHelper.DIAGNOSTIC_ID];

        /// <summary>
        ///     Gets the provider that checks replacements together within each document.
        /// </summary>
        /// <returns>The document fix-all provider with the scopes of the batch fixer.</returns>
        public override FixAllProvider GetFixAllProvider() => FixAllProvider.Create(FixDocumentAsync, [..WellKnownFixAllProviders.BatchFixer.GetSupportedFixAllScopes()]);

        /// <summary>
        ///     Registers the literal suffix code action.
        /// </summary>
        /// <param name="context">The context of the diagnostic the fix is offered for.</param>
        /// <returns>A task that represents the attempt to register the code action.</returns>
        public override async Task RegisterCodeFixesAsync(CodeFixContext context)
        {
            var document = context.Document;
            var root = await document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
            var semanticModel = await document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
            if (root?.FindNode(context.Span, getInnermostNodeForTie: true) is not InvocationExpressionSyntax invocation || semanticModel == null || !LiteralFacts.TryGetFix(invocation, semanticModel, out var replacement))
                return;

            context.RegisterCodeFix(CodeAction.Create("Use a suffixed literal", token => token.IsCancellationRequested ? Task.FromCanceled<Document>(token) : Task.FromResult(document.WithSyntaxRoot(root.ReplaceNode(invocation, replacement))), nameof(CodeFix030_ConstantConversionHelper)), context.Diagnostics);
        }

        /// <summary>
        ///     Applies the requested fixes in source order, keeping the original binding and runtime exceptions.
        /// </summary>
        /// <param name="context">The context of the fix-all operation.</param>
        /// <param name="document">The document that contains the diagnostics.</param>
        /// <param name="diagnostics">The diagnostics in the requested scope.</param>
        /// <returns>The rewritten document, or the original document when no replacement applies.</returns>
        private static async Task<Document?> FixDocumentAsync(FixAllContext context, Document document, ImmutableArray<Diagnostic> diagnostics)
        {
            var root = await document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
            var model = await document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
            if (root == null || model == null || context.CodeActionEquivalenceKey != nameof(CodeFix030_ConstantConversionHelper))
                return document;

            var edits = new Dictionary<InvocationExpressionSyntax, ExpressionSyntax>();
            foreach (var diagnostic in diagnostics.OrderBy(item => item.Location.SourceSpan.Start))
            {
                context.CancellationToken.ThrowIfCancellationRequested();
                if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is InvocationExpressionSyntax invocation)
                    LiteralFacts.TryGetFix(invocation, model, out _, edits);
            }

            return edits.Count == 0 ? document : document.WithSyntaxRoot(root.ReplaceNodes(edits.Keys, (node, _) => edits[node]));
        }
    }
}