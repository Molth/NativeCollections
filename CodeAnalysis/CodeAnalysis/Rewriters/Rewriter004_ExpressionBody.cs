using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Converts a callable whose block body contains a single expression into an expression body.
    /// </summary>
    /// <remarks>
    ///     The conversion is only applied when the body contains exactly one expression, return,
    ///     or throw statement and the statement occupies one line. A body with directives, local
    ///     declarations, or several statements is preserved. The parameter list is kept, and a space
    ///     separates the end of the declaration header from the arrow unless a comment intervenes.
    /// </remarks>
    internal sealed class Rewriter004_ExpressionBody : CSharpSyntaxRewriter
    {
        /// <summary>
        ///     Gets or sets the original language version when subsequent pipeline steps flatten expressions.
        /// </summary>
        public LanguageVersion? PipelineLanguage { get; set; }

        /// <summary>
        ///     Rewrites a method declaration into an expression body when possible.
        /// </summary>
        /// <param name="node">The method declaration to rewrite.</param>
        /// <returns>The rewritten method declaration.</returns>
        public override SyntaxNode VisitMethodDeclaration(MethodDeclarationSyntax node) => RewriteMethod((MethodDeclarationSyntax)base.VisitMethodDeclaration(node)!);

        /// <summary>
        ///     Rewrites a constructor declaration into an expression body when possible.
        /// </summary>
        /// <param name="node">The constructor declaration to rewrite.</param>
        /// <returns>The rewritten constructor declaration.</returns>
        public override SyntaxNode VisitConstructorDeclaration(ConstructorDeclarationSyntax node) => RewriteConstructor((ConstructorDeclarationSyntax)base.VisitConstructorDeclaration(node)!);

        /// <summary>
        ///     Rewrites a destructor declaration into an expression body when possible.
        /// </summary>
        /// <param name="node">The destructor declaration to rewrite.</param>
        /// <returns>The rewritten destructor declaration.</returns>
        public override SyntaxNode VisitDestructorDeclaration(DestructorDeclarationSyntax node) => RewriteDestructor((DestructorDeclarationSyntax)base.VisitDestructorDeclaration(node)!);

        /// <summary>
        ///     Rewrites an operator declaration into an expression body when possible.
        /// </summary>
        /// <param name="node">The operator declaration to rewrite.</param>
        /// <returns>The rewritten operator declaration.</returns>
        public override SyntaxNode VisitOperatorDeclaration(OperatorDeclarationSyntax node) => RewriteOperator((OperatorDeclarationSyntax)base.VisitOperatorDeclaration(node)!);

        /// <summary>
        ///     Rewrites a conversion operator declaration into an expression body when possible.
        /// </summary>
        /// <param name="node">The conversion operator declaration to rewrite.</param>
        /// <returns>The rewritten conversion operator declaration.</returns>
        public override SyntaxNode VisitConversionOperatorDeclaration(ConversionOperatorDeclarationSyntax node) => RewriteConversionOperator((ConversionOperatorDeclarationSyntax)base.VisitConversionOperatorDeclaration(node)!);

        /// <summary>
        ///     Rewrites a local function declaration into an expression body when possible.
        /// </summary>
        /// <param name="node">The local function declaration to rewrite.</param>
        /// <returns>The rewritten local function declaration.</returns>
        public override SyntaxNode VisitLocalFunctionStatement(LocalFunctionStatementSyntax node) => RewriteLocalFunction((LocalFunctionStatementSyntax)base.VisitLocalFunctionStatement(node)!);

        /// <summary>
        ///     Converts the body of a method declaration when it contains a single expression.
        /// </summary>
        /// <param name="node">The method declaration to rewrite.</param>
        /// <returns>The rewritten method declaration.</returns>
        private MethodDeclarationSyntax RewriteMethod(MethodDeclarationSyntax node) => node.Body is BlockSyntax body && TryGetExpression(body, out var expression) ? WithInlineHeader(node, body).WithBody(null).WithExpressionBody(CreateArrow(expression)).WithSemicolonToken(CreateSemicolon(body)) : node;

        /// <summary>
        ///     Converts the body of a constructor declaration when it contains a single expression.
        /// </summary>
        /// <param name="node">The constructor declaration to rewrite.</param>
        /// <returns>The rewritten constructor declaration.</returns>
        private ConstructorDeclarationSyntax RewriteConstructor(ConstructorDeclarationSyntax node) => node.Body is BlockSyntax body && TryGetExpression(body, out var expression) ? WithInlineHeader(node, body).WithBody(null).WithExpressionBody(CreateArrow(expression)).WithSemicolonToken(CreateSemicolon(body)) : node;

        /// <summary>
        ///     Converts the body of a destructor declaration when it contains a single expression.
        /// </summary>
        /// <param name="node">The destructor declaration to rewrite.</param>
        /// <returns>The rewritten destructor declaration.</returns>
        private DestructorDeclarationSyntax RewriteDestructor(DestructorDeclarationSyntax node) => node.Body is BlockSyntax body && TryGetExpression(body, out var expression) ? WithInlineHeader(node, body).WithBody(null).WithExpressionBody(CreateArrow(expression)).WithSemicolonToken(CreateSemicolon(body)) : node;

        /// <summary>
        ///     Converts the body of an operator declaration when it contains a single expression.
        /// </summary>
        /// <param name="node">The operator declaration to rewrite.</param>
        /// <returns>The rewritten operator declaration.</returns>
        private OperatorDeclarationSyntax RewriteOperator(OperatorDeclarationSyntax node) => node.Body is BlockSyntax body && TryGetExpression(body, out var expression) ? WithInlineHeader(node, body).WithBody(null).WithExpressionBody(CreateArrow(expression)).WithSemicolonToken(CreateSemicolon(body)) : node;

        /// <summary>
        ///     Converts the body of a conversion operator declaration when it contains a single expression.
        /// </summary>
        /// <param name="node">The conversion operator declaration to rewrite.</param>
        /// <returns>The rewritten conversion operator declaration.</returns>
        private ConversionOperatorDeclarationSyntax RewriteConversionOperator(ConversionOperatorDeclarationSyntax node) => node.Body is BlockSyntax body && TryGetExpression(body, out var expression) ? WithInlineHeader(node, body).WithBody(null).WithExpressionBody(CreateArrow(expression)).WithSemicolonToken(CreateSemicolon(body)) : node;

        /// <summary>
        ///     Converts the body of a local function declaration when it contains a single expression.
        /// </summary>
        /// <param name="node">The local function declaration to rewrite.</param>
        /// <returns>The rewritten local function declaration.</returns>
        private LocalFunctionStatementSyntax RewriteLocalFunction(LocalFunctionStatementSyntax node) => node.Body is BlockSyntax body && TryGetExpression(body, out var expression) ? WithInlineHeader(node, body).WithBody(null).WithExpressionBody(CreateArrow(expression)).WithSemicolonToken(CreateSemicolon(body)) : node;

        /// <summary>
        ///     Separates the arrow from the last token of the header, including an initializer or constraints.
        /// </summary>
        /// <param name="node">The declaration to adjust.</param>
        /// <param name="body">The block to replace.</param>
        /// <typeparam name="T">The declaration type.</typeparam>
        /// <returns>The declaration with the spacing for its arrow.</returns>
        private static T WithInlineHeader<T>(T node, BlockSyntax body) where T : SyntaxNode
        {
            var last = body.OpenBraceToken.GetPreviousToken();
            var trailing = last.TrailingTrivia.Any(static trivia => trivia.IsDirective || TriviaHelpers.IsComment(trivia))
                ? last.TrailingTrivia.AddRange(body.OpenBraceToken.LeadingTrivia)
                : SyntaxFactory.TriviaList(SyntaxFactory.Space);
            var result = node.ReplaceToken(last, last.WithTrailingTrivia(trailing));
            if (last.Parent is ParameterListSyntax || result.ChildNodes().FirstOrDefault(static child => child is ConstructorInitializerSyntax or TypeParameterConstraintClauseSyntax) is not { } suffix)
                return result;

            var first = suffix.GetFirstToken();
            var close = first.GetPreviousToken();
            if (!close.IsKind(SyntaxKind.CloseParenToken) || close.TrailingTrivia.Concat(first.LeadingTrivia).Any(static trivia => trivia.Kind() is not (SyntaxKind.WhitespaceTrivia or SyntaxKind.EndOfLineTrivia)))
                return result;

            return result.ReplaceTokens([close, first], (token, _) => token == close ? token.WithTrailingTrivia(SyntaxFactory.Space) : token.WithLeadingTrivia(default(SyntaxTriviaList)));
        }

        /// <summary>
        ///     Creates the arrow clause that replaces the block body.
        /// </summary>
        /// <param name="expression">The expression of the original statement.</param>
        /// <returns>The arrow clause for the expression.</returns>
        /// <remarks>
        ///     The expression loses its trivia so that the arrow and the expression are separated
        ///     by exactly one space and no line break is inherited from the original statement.
        /// </remarks>
        private static ArrowExpressionClauseSyntax CreateArrow(ExpressionSyntax expression) => SyntaxFactory.ArrowExpressionClause(SyntaxFactory.Token(SyntaxKind.EqualsGreaterThanToken).WithTrailingTrivia(SyntaxFactory.Whitespace(" ")), expression.WithoutTrivia());

        /// <summary>
        ///     Creates the semicolon that terminates the expression body.
        /// </summary>
        /// <param name="body">The block body that is replaced.</param>
        /// <returns>The terminating semicolon token.</returns>
        /// <remarks>
        ///     The trailing trivia of the original closing brace is moved to the
        ///     semicolon, so comments and line breaks that followed the body are preserved.
        /// </remarks>
        private static SyntaxToken CreateSemicolon(BlockSyntax body) => SyntaxFactory.Token(SyntaxKind.SemicolonToken).WithTrailingTrivia(body.CloseBraceToken.TrailingTrivia);

        /// <summary>
        ///     Extracts the expression that can replace the block body.
        /// </summary>
        /// <param name="body">The block body to inspect.</param>
        /// <param name="expression">
        ///     The expression that can form the body; unused when the method returns <see langword="false" />.
        /// </param>
        /// <returns>
        ///     <see langword="true" /> when the body can be converted; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     Only one statement is accepted, and it has to occupy one line. Directives are rejected because
        ///     moving the expression around a directive would change which code the directive applies to.
        /// </remarks>
        private bool TryGetExpression(BlockSyntax body, out ExpressionSyntax expression)
        {
            expression = null!;
            if (body.Statements.Count != 1 || TriviaHelpers.HasCommentOrDirective(body))
                return false;

            var statement = body.Statements[0];
            var language = PipelineLanguage ?? ((CSharpParseOptions)body.SyntaxTree.Options).LanguageVersion;
            if (language < LanguageVersion.CSharp6 || (language < LanguageVersion.CSharp7 && (statement is ThrowStatementSyntax || body.Parent is ConstructorDeclarationSyntax or DestructorDeclarationSyntax or LocalFunctionStatementSyntax)) || !TriviaHelpers.IsSingleLine(statement, PipelineLanguage.HasValue))
                return false;

            switch (statement)
            {
                case ExpressionStatementSyntax expressionStatement:
                    expression = expressionStatement.Expression;
                    return true;

                case ReturnStatementSyntax { Expression: not null } returnStatement:
                    expression = returnStatement.Expression;
                    return true;

                case ThrowStatementSyntax { Expression: not null } throwStatement:
                    expression = SyntaxFactory.ThrowExpression(throwStatement.ThrowKeyword.WithoutTrivia().WithTrailingTrivia(SyntaxFactory.Space), throwStatement.Expression is ConditionalExpressionSyntax or AssignmentExpressionSyntax ? SyntaxFactory.ParenthesizedExpression(throwStatement.Expression) : throwStatement.Expression);
                    return true;

                default:
                    return false;
            }
        }
    }
}