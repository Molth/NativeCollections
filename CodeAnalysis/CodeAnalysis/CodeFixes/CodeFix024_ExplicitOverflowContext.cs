using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Rewrites the diagnostics of the overflow and numeric conversion rules with the
    ///     wrapping helpers and the unchecked conversion helpers of the analyzed library.
    /// </summary>
    /// <remarks>
    ///     The fix rewrites the whole document instead of replacing a single node, because one expression can
    ///     need several coordinated conversions: an operand has to be converted to the arithmetic type of the
    ///     operation, the result has to be converted back to the type of the assignment target, and a postfix
    ///     increment has to reproduce the value before the update. Every replacement is only made when it is
    ///     provably equivalent, so an expression that cannot be duplicated, that has to stay a compile-time
    ///     constant, that is already written with a helper, or that has no helper available is left untouched.
    /// </remarks>
    [ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(CodeFix024_ExplicitOverflowContext))]
    [Shared]
    internal sealed class CodeFix024_ExplicitOverflowContext : CodeFixProvider
    {
        /// <summary>
        ///     The ids of the diagnostics that this provider fixes.
        /// </summary>
        public override ImmutableArray<string> FixableDiagnosticIds => [Analyzer024_ExplicitOverflowContext.DIAGNOSTIC_ID, Analyzer025_DefaultUncheckedArithmetic.DIAGNOSTIC_ID, Analyzer028_NumericConversions.DIAGNOSTIC_ID];

        /// <summary>
        ///     Gets the provider that fixes the supported diagnostics in the request in a single pass.
        /// </summary>
        /// <returns>The fix-all provider backed by the whole-document rewrite.</returns>
        public override FixAllProvider GetFixAllProvider() => FixAllProvider.Create(FixDocumentAsync);

        /// <summary>
        ///     Registers a single code action, because the rewrite is document
        ///     wide and therefore identical for every diagnostic of this provider.
        /// </summary>
        /// <param name="context">The context of the diagnostic the fix is offered for.</param>
        /// <returns>A task that represents the attempt to register the code action.</returns>
        public override async Task RegisterCodeFixesAsync(CodeFixContext context)
        {
            var (document, fixes) = await ApplyDocumentFixAsync(context.Document, context.Diagnostics, context.CancellationToken).ConfigureAwait(false);
            if (fixes.Length != 0)
                context.RegisterCodeFix(CodeAction.Create("Use the wrapping and unchecked conversion helpers", token => token.IsCancellationRequested ? Task.FromCanceled<Document>(token) : Task.FromResult(document), nameof(CodeFix024_ExplicitOverflowContext)), fixes);
        }

        /// <summary>
        ///     Applies the whole-document rewrite for a fix-all operation.
        /// </summary>
        /// <param name="context">The context of the fix-all operation.</param>
        /// <param name="document">The document that contains the diagnostics.</param>
        /// <param name="diagnostics">
        ///     The diagnostics that can initiate the whole-document rewrite.
        /// </param>
        /// <returns>
        ///     The rewritten document, or the original document when it cannot be analyzed or none of the
        ///     requested diagnostics can be fixed.
        /// </returns>
        private static async Task<Document?> FixDocumentAsync(FixAllContext context, Document document, ImmutableArray<Diagnostic> diagnostics) => (await ApplyDocumentFixAsync(document, diagnostics, context.CancellationToken).ConfigureAwait(false)).Document;

        /// <summary>
        ///     Rewrites the document with the wrapping expression rewriter.
        /// </summary>
        /// <param name="document">The document to rewrite.</param>
        /// <param name="diagnostics">The requested diagnostics.</param>
        /// <param name="cancellationToken">The token that cancels the operation.</param>
        /// <returns>
        ///     The document and the subset of requested diagnostics resolved by the rewrite.
        /// </returns>
        private static async Task<(Document Document, ImmutableArray<Diagnostic> Fixes)> ApplyDocumentFixAsync(Document document, ImmutableArray<Diagnostic> diagnostics, CancellationToken cancellationToken)
        {
            var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
            var semanticModel = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
            if (root == null || semanticModel == null)
                return (document, []);

            var rewriter = new Rewriter011_WrappingExpression(semanticModel);
            var rewrittenRoot = rewriter.Visit(root);
            var fixes = diagnostics.Where(rewriter.Fixes).ToImmutableArray();
            return rewrittenRoot == null || fixes.Length == 0 ? (document, []) : (document.WithSyntaxRoot(rewrittenRoot), fixes);
        }
    }
}