using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Converts a using declaration into a using statement whose block contains the following statements.
    /// </summary>
    /// <remarks>
    ///     A using declaration disposes its resource when the enclosing scope ends. Replacing it with a using
    ///     statement keeps the same lifetime because every following statement in the same block becomes the
    ///     body of the statement. The declaration is left unchanged if there are no following statements,
    ///     conversion would cross a preprocessor directive boundary, or an earlier statement refers to a
    ///     local function that would move into the new block.
    /// </remarks>
    internal sealed class Rewriter003_UsingDeclaration : CSharpSyntaxRewriter
    {
        /// <summary>
        ///     Converts a using declaration in a block.
        /// </summary>
        /// <param name="node">The block to rewrite.</param>
        /// <returns>The block with the using declaration converted to a using statement.</returns>
        public override SyntaxNode VisitBlock(BlockSyntax node)
        {
            var result = (BlockSyntax)base.VisitBlock(node)!;
            var statements = RewriteStatements(result.Statements, node);
            return statements == result.Statements ? result : result.WithStatements(statements);
        }

        /// <summary>
        ///     Converts a using declaration in a switch section.
        /// </summary>
        /// <param name="node">The switch section to rewrite.</param>
        /// <returns>The switch section with the using declaration converted to a using statement.</returns>
        public override SyntaxNode VisitSwitchSection(SwitchSectionSyntax node)
        {
            var result = (SwitchSectionSyntax)base.VisitSwitchSection(node)!;
            var statements = RewriteStatements(result.Statements, node);
            return statements == result.Statements ? result : result.WithStatements(statements);
        }

        /// <summary>
        ///     Replaces the first using declaration of the statement list with a using statement.
        /// </summary>
        /// <param name="statements">The statements of the block or switch section.</param>
        /// <param name="sourceNode">The original node whose layout supplies the indentation and line ending.</param>
        /// <returns>The rewritten statement list.</returns>
        /// <remarks>
        ///     Only the first using declaration has to be considered. The conversion moves every statement
        ///     after the declaration into the using statement, so a later declaration is processed as part of
        ///     that nested block during the recursive visit of the newly constructed using statement. A
        ///     labeled declaration is converted while keeping its label on the new statement.
        /// </remarks>
        private static SyntaxList<StatementSyntax> RewriteStatements(SyntaxList<StatementSyntax> statements, SyntaxNode sourceNode)
        {
            for (var index = 0; index < statements.Count; index = index.WrappingAdd(1))
            {
                var labeled = statements[index] as LabeledStatementSyntax;
                var declaration = statements[index] as LocalDeclarationStatementSyntax ?? labeled?.Statement as LocalDeclarationStatementSyntax;
                if (declaration is null || !declaration.UsingKeyword.IsKind(SyntaxKind.UsingKeyword))
                    continue;

                var body = statements.Skip(index.WrappingAdd(1)).ToArray();
                if (body.Length == 0)
                    return statements;

                if (declaration.ContainsDirectives)
                    return statements;

                if (sourceNode.ContainsDirectives)
                {
                    foreach (var trivia in body.SelectMany(static statement => statement.DescendantTrivia()))
                    {
                        if (trivia.IsDirective && trivia.GetStructure() is DirectiveTriviaSyntax directive && directive.GetRelatedDirectives().Any(item => item.SpanStart < body[0].FullSpan.Start || item.Span.End > body[body.Length - 1].FullSpan.End))
                            return statements;
                    }
                }

                foreach (var function in body.OfType<LocalFunctionStatementSyntax>())
                {
                    var name = function.Identifier.ValueText;
                    foreach (var statement in statements.Take(index.WrappingAdd(1)))
                    {
                        if (statement.DescendantNodes().OfType<SimpleNameSyntax>().Any(item => item.Identifier.ValueText == name))
                            return statements;

                        if (statement.ContainsDirectives && statement.DescendantTrivia().Any(trivia => ReferencesFunction(trivia, name)))
                            return statements;
                    }
                }

                var usingStatement = CreateUsingStatement(declaration, body, sourceNode);
                var replacement = labeled is not null ? (StatementSyntax)labeled.WithStatement(usingStatement) : usingStatement;
                return SyntaxFactory.List(statements.Take(index).Append(replacement));
            }

            return statements;

            static bool ReferencesFunction(SyntaxTrivia trivia, string name)
            {
                if (!trivia.IsKind(SyntaxKind.DisabledTextTrivia))
                    return false;

                foreach (var item in SyntaxFactory.ParseCompilationUnit(trivia.ToString()).DescendantNodes().OfType<SimpleNameSyntax>())
                {
                    if (item.Identifier.ValueText == name && item.Parent is not (NameColonSyntax or MemberBindingExpressionSyntax) && (item.Parent is not MemberAccessExpressionSyntax member || member.Name != item))
                        return true;
                }

                return false;
            }
        }

        /// <summary>
        ///     Builds the using statement that contains the declaration and the following statements.
        /// </summary>
        /// <param name="declaration">The using declaration to convert.</param>
        /// <param name="body">The statements that become the body of the using statement.</param>
        /// <param name="sourceNode">The original node whose layout supplies the indentation and line ending.</param>
        /// <returns>The using statement.</returns>
        /// <remarks>
        ///     Reusing the declaration and statement nodes keeps the original token contents, comments and
        ///     active preprocessor branches. An asynchronous declaration keeps its await keyword.
        /// </remarks>
        private static UsingStatementSyntax CreateUsingStatement(LocalDeclarationStatementSyntax declaration, StatementSyntax[] body, SyntaxNode sourceNode)
        {
            var lineEnding = TriviaHelpers.GetLineEnding(sourceNode);
            var ownerIndent = TriviaHelpers.GetLineIndentation(sourceNode, declaration.GetFirstToken());
            var indent = SyntaxFactory.Whitespace(ownerIndent + "    ");
            var newline = SyntaxFactory.EndOfLine(lineEnding);
            for (var index = 0; index < body.Length; index = index.WrappingAdd(1))
            {
                var statement = body[index];
                if (statement.GetLeadingTrivia().All(static trivia => trivia.IsKind(SyntaxKind.WhitespaceTrivia)))
                {
                    var leading = SyntaxFactory.TriviaList(indent);
                    if (index > 0 && !body[index.WrappingSub(1)].GetTrailingTrivia().Any(static trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia)))
                        leading = leading.Insert(0, newline);

                    body[index] = statement.WithLeadingTrivia(leading);
                }
            }

            var block = SyntaxFactory.Block(body);
            var trailing = declaration.SemicolonToken.TrailingTrivia;
            if (!trailing.Any(static item => item.IsKind(SyntaxKind.EndOfLineTrivia)))
                trailing = trailing.Add(newline);

            var open = block.OpenBraceToken.WithLeadingTrivia(SyntaxFactory.Whitespace(ownerIndent)).WithTrailingTrivia(newline);
            var close = block.CloseBraceToken.WithLeadingTrivia(SyntaxFactory.Whitespace(ownerIndent));
            if (!body[body.Length - 1].GetTrailingTrivia().Any(static item => item.IsKind(SyntaxKind.EndOfLineTrivia)))
                close = close.WithLeadingTrivia(newline, SyntaxFactory.Whitespace(ownerIndent));

            block = block.WithOpenBraceToken(open).WithCloseBraceToken(close.WithTrailingTrivia(newline));
            var statementNode = SyntaxFactory.UsingStatement(declaration.Declaration, null, block).WithAwaitKeyword(declaration.AwaitKeyword).WithUsingKeyword(declaration.UsingKeyword).WithCloseParenToken(SyntaxFactory.Token(SyntaxKind.CloseParenToken).WithLeadingTrivia(declaration.SemicolonToken.LeadingTrivia).WithTrailingTrivia(trailing));
            return (UsingStatementSyntax)new Rewriter003_UsingDeclaration().Visit(statementNode)!;
        }
    }
}