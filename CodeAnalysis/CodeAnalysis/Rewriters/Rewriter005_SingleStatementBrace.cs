using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Normalizes the braces around a single statement body.
    /// </summary>
    /// <remarks>
    ///     A block can be removed when its single statement fits on one line and is valid as an embedded
    ///     statement. Directives and nested control flow keep the enclosing braces. The
    ///     <see langword="using" />, <see langword="do" />, and <see langword="fixed" /> statements are deliberately
    ///     not handled here: <see cref="Rewriter006_NestedControlBrace" /> adds braces to them later in the pipeline,
    ///     so removing braces from them would only make the two rewriters undo each other's work.
    /// </remarks>
    internal sealed class Rewriter005_SingleStatementBrace : CSharpSyntaxRewriter
    {
        /// <summary>
        ///     Gets or sets whether the subsequent pipeline steps flatten expressions.
        /// </summary>
        public bool InlineExpressions { get; set; }

        /// <summary>
        ///     Removes the braces from the branches of an if statement when neither branch needs a block.
        /// </summary>
        /// <param name="node">The if statement to rewrite.</param>
        /// <returns>The if statement with the removable braces removed or the required braces added.</returns>
        /// <remarks>
        ///     When any branch contains a multi-line statement or a nested control statement, the whole
        ///     chain keeps or receives braces, so an <c>else if</c> chain is always formatted consistently.
        /// </remarks>
        public override SyntaxNode VisitIfStatement(IfStatementSyntax node)
        {
            var head = node;
            while (head.Parent is ElseClauseSyntax { Parent: IfStatementSyntax parent })
                head = parent;

            var chainNeedsBraces = ChainNeedsBraces(head);
            var ownerIndent = GetChainIndentation(node);
            var result = (IfStatementSyntax)base.VisitIfStatement(node)!;
            if (chainNeedsBraces)
                return head == node ? EnsureChainBraces(result, ownerIndent) : result;

            if (result.Statement is BlockSyntax statementBlock && CanUnbrace(statementBlock))
                result = result.WithStatement(Unbrace(statementBlock));

            if (result.Else is not null && result.Else.Statement is BlockSyntax elseBlock && CanUnbrace(elseBlock))
                result = result.WithElse(result.Else.WithStatement(Unbrace(elseBlock)));

            return result;
        }

        /// <summary>
        ///     Normalizes the braces around the body of a for statement.
        /// </summary>
        /// <param name="node">The for statement to rewrite.</param>
        /// <returns>The for statement with the removable braces removed or the required braces added.</returns>
        public override SyntaxNode VisitForStatement(ForStatementSyntax node) => NormalizeBody((ForStatementSyntax)base.VisitForStatement(node)!, static value => value.Statement, static (value, statement) => value.WithStatement(statement));

        /// <summary>
        ///     Normalizes the braces around the body of a foreach statement.
        /// </summary>
        /// <param name="node">The foreach statement to rewrite.</param>
        /// <returns>The foreach statement with the removable braces removed or the required braces added.</returns>
        public override SyntaxNode VisitForEachStatement(ForEachStatementSyntax node) => NormalizeBody((ForEachStatementSyntax)base.VisitForEachStatement(node)!, static value => value.Statement, static (value, statement) => value.WithStatement(statement));

        /// <summary>
        ///     Normalizes the braces around the body of a foreach statement with a variable.
        /// </summary>
        /// <param name="node">The foreach statement to rewrite.</param>
        /// <returns>The foreach statement with the removable braces removed or the required braces added.</returns>
        public override SyntaxNode VisitForEachVariableStatement(ForEachVariableStatementSyntax node) => NormalizeBody((ForEachVariableStatementSyntax)base.VisitForEachVariableStatement(node)!, static value => value.Statement, static (value, statement) => value.WithStatement(statement));

        /// <summary>
        ///     Normalizes the braces around the body of a while statement.
        /// </summary>
        /// <param name="node">The while statement to rewrite.</param>
        /// <returns>The while statement with the removable braces removed or the required braces added.</returns>
        public override SyntaxNode VisitWhileStatement(WhileStatementSyntax node) => NormalizeBody((WhileStatementSyntax)base.VisitWhileStatement(node)!, static value => value.Statement, static (value, statement) => value.WithStatement(statement));

        /// <summary>
        ///     Normalizes the braces around the body of a lock statement.
        /// </summary>
        /// <param name="node">The lock statement to rewrite.</param>
        /// <returns>The lock statement with the removable braces removed or the required braces added.</returns>
        public override SyntaxNode VisitLockStatement(LockStatementSyntax node) => NormalizeBody((LockStatementSyntax)base.VisitLockStatement(node)!, static value => value.Statement, static (value, statement) => value.WithStatement(statement));

        /// <summary>
        ///     Replaces the body of the node with the unwrapped statement when the block can be removed,
        ///     or wraps an unbraced control statement in a block.
        /// </summary>
        /// <param name="node">The rewritten statement.</param>
        /// <param name="get">Gets the current body of the statement.</param>
        /// <param name="set">Creates a copy of the statement with the given body.</param>
        /// <typeparam name="T">The type of the statement that owns the body.</typeparam>
        /// <returns>The statement with the normalized body.</returns>
        /// <remarks>
        ///     A simple statement keeps the unbraced form, because its body is not written one level deeper.
        ///     A control statement receives braces, so the statement that owns its nested body is explicit
        ///     even when the body occupies a single line.
        /// </remarks>
        private T NormalizeBody<T>(T node, Func<T, StatementSyntax> get, Func<T, StatementSyntax, T> set) where T : StatementSyntax
        {
            var statement = get(node);
            if (statement is BlockSyntax block)
                return CanUnbrace(block) ? set(node, Unbrace(block)) : node;

            return IsNestedControl(statement) ? set(node, TriviaHelpers.WrapInBlock(node, statement)) : node;
        }

        /// <summary>
        ///     Determines whether the block can lose its braces.
        /// </summary>
        /// <param name="block">The block to inspect.</param>
        /// <returns>
        ///     <see langword="true" /> when the block can be replaced by its embedded statement; otherwise,
        ///     <see langword="false" />.
        /// </returns>
        private bool CanUnbrace(BlockSyntax block) => !BlockNeedsBraces(block);

        /// <summary>
        ///     Determines whether the block has to keep its braces.
        /// </summary>
        /// <param name="block">The block to inspect.</param>
        /// <returns>
        ///     <see langword="true" /> when the braces are required; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     A declaration, local function or label cannot serve as an embedded statement.
        ///     Nested control flow, directives and multi-line bodies also retain their braces.
        /// </remarks>
        private bool BlockNeedsBraces(BlockSyntax block)
        {
            if (block.Statements.Count != 1 || block.DescendantTrivia(descendIntoTrivia: true).Any(static trivia => trivia.IsDirective))
                return true;

            var statement = block.Statements[0];
            return statement is LocalDeclarationStatementSyntax or LocalFunctionStatementSyntax or LabeledStatementSyntax or BlockSyntax || IsNestedControl(statement) || !TriviaHelpers.IsSingleLine(statement, InlineExpressions);
        }

        /// <summary>
        ///     Removes the braces from a block that contains a single statement.
        /// </summary>
        /// <param name="block">The block to unwrap.</param>
        /// <returns>The statement that the block contained.</returns>
        /// <remarks>
        ///     The indentation that belonged to the opening brace is transferred to the statement, and the
        ///     trivia of the closing brace is transferred to the trailing trivia of the statement. Blank lines
        ///     left by the removed braces are collapsed so that the surrounding code keeps its original spacing.
        /// </remarks>
        private static StatementSyntax Unbrace(BlockSyntax block)
        {
            var statement = block.Statements[0];
            var previous = block.OpenBraceToken.GetPreviousToken();
            var leading = block.GetLeadingTrivia().AddRange(block.OpenBraceToken.TrailingTrivia).AddRange(statement.GetLeadingTrivia());
            if (leading.Count == 0 && previous.IsKind(SyntaxKind.ElseKeyword) && !previous.HasTrailingTrivia)
                leading = SyntaxFactory.TriviaList(SyntaxFactory.Space);

            leading = TriviaHelpers.CollapseBlankLines(leading);
            var trailing = TriviaHelpers.CollapseBlankLines(statement.GetTrailingTrivia().AddRange(block.CloseBraceToken.LeadingTrivia).AddRange(block.CloseBraceToken.TrailingTrivia));
            return statement.WithLeadingTrivia(leading).WithTrailingTrivia(trailing);
        }

        /// <summary>
        ///     Determines whether the branches of an if statement need braces.
        /// </summary>
        /// <param name="node">The if statement to inspect.</param>
        /// <returns>
        ///     <see langword="true" /> when any branch needs braces; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     The else branch of every <c>else if</c> chain is inspected, so a multi-line or nested
        ///     control branch anywhere in the chain keeps the whole chain braced.
        /// </remarks>
        private bool ChainNeedsBraces(IfStatementSyntax node)
        {
            while (true)
            {
                if (BranchNeedsBraces(node.Statement))
                    return true;

                switch (node.Else?.Statement)
                {
                    case null:
                        return false;

                    case IfStatementSyntax nested:
                        node = nested;
                        continue;

                    case var statement:
                        return BranchNeedsBraces(statement);
                }
            }
        }

        /// <summary>
        ///     Determines whether a branch needs braces.
        /// </summary>
        /// <param name="statement">The branch to inspect.</param>
        /// <returns>
        ///     <see langword="true" /> when the branch is a block that has to keep its braces, an unbraced
        ///     control statement or an unbraced multi-line statement; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     An unbraced control statement needs braces because its own body is written one level
        ///     deeper, so the branch would otherwise hide the statement that owns the nested body.
        /// </remarks>
        private bool BranchNeedsBraces(StatementSyntax statement) => statement is BlockSyntax block ? BlockNeedsBraces(block) : IsNestedControl(statement) || !TriviaHelpers.IsSingleLine(statement, InlineExpressions);

        /// <summary>
        ///     Determines whether the statement is a control statement that embeds another statement.
        /// </summary>
        /// <param name="statement">The statement to classify.</param>
        /// <returns>
        ///     <see langword="true" /> when the statement embeds a body; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     Such a statement occupies more than one logical level even when it is written on one
        ///     line, so it is excluded from brace removal and is braced when it is the unbraced body
        ///     of another control statement. The <see langword="switch" /> and
        ///     <see langword="try" /> statements are included, because their bodies always contain
        ///     further statements.
        /// </remarks>
        private static bool IsNestedControl(StatementSyntax statement)
        {
            return statement switch
            {
                IfStatementSyntax => true,
                ForStatementSyntax => true,
                ForEachStatementSyntax => true,
                ForEachVariableStatementSyntax => true,
                WhileStatementSyntax => true,
                DoStatementSyntax => true,
                LockStatementSyntax => true,
                UsingStatementSyntax => true,
                FixedStatementSyntax => true,
                SwitchStatementSyntax => true,
                TryStatementSyntax => true,
                _ => false
            };
        }

        /// <summary>
        ///     Gets the indentation of the line that starts the if chain that contains the node.
        /// </summary>
        /// <param name="node">The if statement whose chain is inspected.</param>
        /// <returns>The indentation of the outermost if statement of the chain.</returns>
        /// <remarks>
        ///     A nested <c>else if</c> starts after the else keyword, so the leading trivia of its own
        ///     first token does not describe the line indentation. Walking to the outermost if statement
        ///     of the chain and reading the trivia of its first token yields the indentation that every
        ///     branch of the chain has to use.
        /// </remarks>
        private static string GetChainIndentation(IfStatementSyntax node)
        {
            var current = node;
            while (current.Parent is ElseClauseSyntax { Parent: IfStatementSyntax parent })
                current = parent;

            return TriviaHelpers.GetLineIndentation(current, current.GetFirstToken());
        }

        /// <summary>
        ///     Adds the braces that a branch of an if chain requires.
        /// </summary>
        /// <param name="node">The if statement to rewrite.</param>
        /// <param name="ownerIndent">The indentation of the outermost statement of the chain.</param>
        /// <returns>The if statement whose branches all have the required braces.</returns>
        /// <remarks>
        ///     The indentation of the outermost if statement is passed down the chain, so every branch uses
        ///     the same owner indentation even when the branches were originally written on different columns.
        ///     The chain is collected first and rebuilt from the innermost branch outward.
        /// </remarks>
        private static IfStatementSyntax EnsureChainBraces(IfStatementSyntax node, string ownerIndent)
        {
            var chain = new Stack<IfStatementSyntax>();
            var current = node;
            while (true)
            {
                chain.Push(current);
                if (current.Else?.Statement is not IfStatementSyntax nested)
                    break;

                current = nested;
            }

            var innermost = chain.Pop();
            var result = innermost.Statement is BlockSyntax ? innermost : innermost.WithStatement(TriviaHelpers.WrapInBlock(innermost, innermost.Statement, ownerIndent));
            if (result.Else is { Statement: not BlockSyntax } lastElse)
                result = result.WithElse(lastElse.WithStatement(TriviaHelpers.WrapInBlock(result, lastElse.Statement, ownerIndent)));

            while (chain.Count > 0)
            {
                var outer = chain.Pop();
                var outerResult = outer.Statement is BlockSyntax ? outer : outer.WithStatement(TriviaHelpers.WrapInBlock(outer, outer.Statement, ownerIndent));
                result = outerResult.WithElse(outerResult.Else!.WithStatement(result));
            }

            return result;
        }
    }
}