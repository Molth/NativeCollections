using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Inserts the blank lines used to separate early exits, control-flow
    ///     blocks, switch sections, and the final exit of a <c>while (true)</c> loop.
    /// </summary>
    /// <remarks>
    ///     The rewriter changes trivia only. It never changes the statement structure, and it inserts at
    ///     most one blank line at a boundary even when more than one rule selects the same boundary. A
    ///     directive or an existing blank line immediately before the target statement is preserved as-is.
    /// </remarks>
    internal sealed class Rewriter009_BlankLine : CSharpSyntaxRewriter
    {
        /// <summary>
        ///     Rewrites the complete compilation unit after all structural rewriters have run.
        /// </summary>
        /// <param name="node">The compilation unit to rewrite.</param>
        /// <returns>The compilation unit with the requested blank lines.</returns>
        public override SyntaxNode VisitCompilationUnit(CompilationUnitSyntax node)
        {
            var result = (CompilationUnitSyntax)base.VisitCompilationUnit(node)!;
            var source = SourceText.From(result.ToFullString());
            var targets = new HashSet<int>();
            var lineEnding = TriviaHelpers.GetLineEnding(result.ToFullString());

            AddEarlyReturnTargets(result, source, targets);
            AddSwitchSectionTargets(result, source, targets);
            AddControlFlowTargets(result, source, targets);
            AddWhileExitTargets(result, source, targets);

            if (targets.Count == 0)
                return result;

            var tokens = result.DescendantTokens().Where(token => targets.Contains(token.SpanStart)).ToArray();
            return result.ReplaceTokens(tokens, (_, token) => InsertBlankLine(token, lineEnding));
        }

        /// <summary>
        ///     Selects the statement after each return that has a following sibling in the same statement list.
        /// </summary>
        /// <param name="root">The root to inspect.</param>
        /// <param name="source">The source text of the root.</param>
        /// <param name="targets">The target token positions.</param>
        private static void AddEarlyReturnTargets(SyntaxNode root, SourceText source, ISet<int> targets)
        {
            foreach (var returnStatement in root.DescendantNodes().OfType<ReturnStatementSyntax>())
            {
                if (TryGetFollowingSibling(returnStatement, out var nextStatement))
                    AddTarget(nextStatement, returnStatement, source, targets);
            }
        }

        /// <summary>
        ///     Selects the first label of each non-empty switch section after a non-empty preceding section.
        /// </summary>
        /// <param name="root">The root to inspect.</param>
        /// <param name="source">The source text of the root.</param>
        /// <param name="targets">The target token positions.</param>
        private static void AddSwitchSectionTargets(SyntaxNode root, SourceText source, ISet<int> targets)
        {
            foreach (var switchStatement in root.DescendantNodes().OfType<SwitchStatementSyntax>())
            {
                for (var index = 1; index < switchStatement.Sections.Count; index = index.WrappingAdd(1))
                {
                    var previous = switchStatement.Sections[index.WrappingSub(1)];
                    var current = switchStatement.Sections[index];
                    if (previous.Statements.Count > 0 && current.Statements.Count > 0)
                        AddTarget(current.GetFirstToken(), previous.GetLastToken(), source, targets);
                }
            }
        }

        /// <summary>
        ///     Selects the statement after a control-flow block when another statement follows it in the same block.
        /// </summary>
        /// <param name="root">The root to inspect.</param>
        /// <param name="source">The source text of the root.</param>
        /// <param name="targets">The target token positions.</param>
        private static void AddControlFlowTargets(SyntaxNode root, SourceText source, ISet<int> targets)
        {
            foreach (var block in root.DescendantNodes().OfType<BlockSyntax>())
            {
                for (var index = 0; index.WrappingAdd(1) < block.Statements.Count; index = index.WrappingAdd(1))
                {
                    var previous = block.Statements[index];
                    if (IsControlFlowStatement(previous))
                        AddTarget(block.Statements[index.WrappingAdd(1)], previous, source, targets);
                }
            }
        }

        /// <summary>
        ///     Selects the final exit of a <c>while (true)</c> block when another statement precedes it.
        /// </summary>
        /// <param name="root">The root to inspect.</param>
        /// <param name="source">The source text of the root.</param>
        /// <param name="targets">The target token positions.</param>
        private static void AddWhileExitTargets(SyntaxNode root, SourceText source, ISet<int> targets)
        {
            foreach (var whileStatement in root.DescendantNodes().OfType<WhileStatementSyntax>())
            {
                if (!IsTrueExpression(whileStatement.Condition) || whileStatement.Statement is not BlockSyntax block || block.Statements.Count < 2)
                    continue;

                var exit = block.Statements[block.Statements.Count.WrappingSub(1)];
                if (IsExitStatement(exit))
                    AddTarget(exit, block.Statements[block.Statements.Count.WrappingSub(2)], source, targets);
            }
        }

        /// <summary>
        ///     Adds the position of the statement to the target set when it starts on a later line and is not
        ///     immediately preceded by a blank line or a directive.
        /// </summary>
        /// <param name="next">The statement before which the blank line is inserted.</param>
        /// <param name="previous">The statement on the preceding side of the boundary.</param>
        /// <param name="source">The source text of the root.</param>
        /// <param name="targets">The target token positions.</param>
        private static void AddTarget(StatementSyntax next, StatementSyntax previous, SourceText source, ISet<int> targets) => AddTarget(next.GetFirstToken(), previous.GetLastToken(), source, targets);

        /// <summary>
        ///     Adds the position of the token to the target set when it starts on a later line and is not
        ///     immediately preceded by a blank line or a directive.
        /// </summary>
        /// <param name="nextToken">The token before which the blank line is inserted.</param>
        /// <param name="previousToken">The token on the preceding side of the boundary.</param>
        /// <param name="source">The source text of the root.</param>
        /// <param name="targets">The target token positions.</param>
        private static void AddTarget(SyntaxToken nextToken, SyntaxToken previousToken, SourceText source, ISet<int> targets)
        {
            var previousLine = source.Lines.GetLineFromPosition(Math.Min(previousToken.Span.End, source.Length));
            var nextLine = source.Lines.GetLineFromPosition(Math.Min(nextToken.SpanStart, source.Length));
            foreach (var trivia in nextToken.LeadingTrivia.Reverse())
            {
                if (trivia.IsKind(SyntaxKind.EndOfLineTrivia))
                    break;

                if (trivia.Kind() is SyntaxKind.MultiLineCommentTrivia or SyntaxKind.SingleLineDocumentationCommentTrivia or SyntaxKind.MultiLineDocumentationCommentTrivia && trivia.FullSpan.Start < nextLine.Start)
                    nextLine = source.Lines.GetLineFromPosition(trivia.FullSpan.Start);
            }

            if (nextLine.LineNumber <= previousLine.LineNumber || nextLine.LineNumber == 0)
                return;

            var lineBeforeNext = source.Lines[nextLine.LineNumber.WrappingSub(1)].ToString();
            if (string.IsNullOrWhiteSpace(lineBeforeNext) || lineBeforeNext.TrimStart().StartsWith("#", StringComparison.Ordinal))
                return;

            targets.Add(nextToken.SpanStart);
        }

        /// <summary>
        ///     Inserts one line ending after the last existing line ending in the target token's leading trivia.
        /// </summary>
        /// <param name="token">The token that starts the selected statement.</param>
        /// <param name="lineEnding">The line ending used by the source.</param>
        /// <returns>The token with one additional blank line.</returns>
        private static SyntaxToken InsertBlankLine(SyntaxToken token, string lineEnding)
        {
            var leading = token.LeadingTrivia;
            var lastLineBreak = -1;
            for (var index = 0; index < leading.Count; index = index.WrappingAdd(1))
            {
                if (leading[index].IsKind(SyntaxKind.EndOfLineTrivia))
                    lastLineBreak = index;
            }

            var insertion = lastLineBreak.WrappingAdd(1);
            return token.WithLeadingTrivia(leading.Insert(insertion, SyntaxFactory.EndOfLine(lineEnding)));
        }

        /// <summary>
        ///     Finds a following sibling in a block or switch section.
        /// </summary>
        /// <param name="returnStatement">The return statement to inspect.</param>
        /// <param name="nextStatement">The following sibling, when one exists.</param>
        /// <returns><see langword="true" /> when a sibling was found; otherwise, <see langword="false" />.</returns>
        private static bool TryGetFollowingSibling(ReturnStatementSyntax returnStatement, out StatementSyntax nextStatement)
        {
            if (returnStatement.Parent is BlockSyntax block && block.Statements.IndexOf(returnStatement) is var blockIndex && blockIndex >= 0 && blockIndex.WrappingAdd(1) < block.Statements.Count)
            {
                nextStatement = block.Statements[blockIndex.WrappingAdd(1)];
                return true;
            }

            if (returnStatement.Parent is SwitchSectionSyntax section && section.Statements.IndexOf(returnStatement) is var sectionIndex && sectionIndex >= 0 && sectionIndex.WrappingAdd(1) < section.Statements.Count)
            {
                nextStatement = section.Statements[sectionIndex.WrappingAdd(1)];
                return true;
            }

            nextStatement = null!;
            return false;
        }

        /// <summary>
        ///     Determines whether the statement is one of the structural control-flow
        ///     statements that separates the surrounding block into visual sections.
        /// </summary>
        /// <param name="statement">The statement to inspect.</param>
        /// <returns>
        ///     <see langword="true" /> when the statement is structural; otherwise, <see langword="false" />.
        /// </returns>
        private static bool IsControlFlowStatement(StatementSyntax statement)
        {
            while (statement is LabeledStatementSyntax labeled)
                statement = labeled.Statement;

            return statement is IfStatementSyntax or SwitchStatementSyntax or ForStatementSyntax or ForEachStatementSyntax or ForEachVariableStatementSyntax or WhileStatementSyntax or DoStatementSyntax or UsingStatementSyntax or FixedStatementSyntax or LockStatementSyntax or TryStatementSyntax or CheckedStatementSyntax or UnsafeStatementSyntax;
        }

        /// <summary>
        ///     Determines whether an expression is the literal <see langword="true" />.
        /// </summary>
        /// <param name="expression">The expression to inspect.</param>
        /// <returns>
        ///     <see langword="true" /> when the expression is the literal; otherwise, <see langword="false" />.
        /// </returns>
        private static bool IsTrueExpression(ExpressionSyntax expression) => expression is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.TrueLiteralExpression);

        /// <summary>
        ///     Determines whether a statement always exits the current loop body.
        /// </summary>
        /// <param name="statement">The statement to inspect.</param>
        /// <returns><see langword="true" /> when every path exits; otherwise, <see langword="false" />.</returns>
        /// <remarks>
        ///     An if statement is expanded into its branches, so a branch that falls through
        ///     anywhere in the nesting makes the whole statement fall through.
        /// </remarks>
        private static bool IsExitStatement(StatementSyntax statement)
        {
            var pending = new Stack<StatementSyntax>();
            pending.Push(statement);
            while (pending.Count > 0)
            {
                switch (pending.Pop())
                {
                    case BreakStatementSyntax or ReturnStatementSyntax or ThrowStatementSyntax:
                        continue;

                    case BlockSyntax { Statements.Count: > 0 } block:
                        pending.Push(block.Statements[block.Statements.Count.WrappingSub(1)]);
                        continue;

                    case IfStatementSyntax { Else: not null } ifElse:
                        pending.Push(ifElse.Statement);
                        pending.Push(ifElse.Else!.Statement);
                        continue;

                    default:
                        return false;
                }
            }

            return true;
        }
    }
}