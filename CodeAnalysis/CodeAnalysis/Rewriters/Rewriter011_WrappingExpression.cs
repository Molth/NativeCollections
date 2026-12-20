using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Replaces the arithmetic, conversion and <see langword="unchecked" />
    ///     constructs of a document with the helpers of the analyzed library.
    /// </summary>
    /// <remarks>
    ///     The rewriter works on a single semantic model of the original tree, so types are always resolved
    ///     from the original nodes and never from the nodes it creates. It also tracks the enclosing
    ///     <see langword="checked" /> context, because an operation that the author explicitly marked as checked
    ///     must keep its throwing behavior. Nodes that the rewriter creates are not added back to the tree before
    ///     they are returned, so the caller has to replace the root instead of reusing the model afterwards.
    /// </remarks>
    internal sealed class Rewriter011_WrappingExpression : CSharpSyntaxRewriter
    {
        /// <summary>
        ///     Marks calls introduced by this pass, distinct from calls in the original source.
        /// </summary>
        private static readonly SyntaxAnnotation GeneratedCall = new();

        /// <summary>
        ///     The semantic model that resolves types, symbols, operations and constant values of the original tree.
        /// </summary>
        private readonly SemanticModel _semanticModel;

        /// <summary>
        ///     A value indicating whether the current position is inside a <see langword="checked" />
        ///     context, in which the wrapping helpers must not be introduced.
        /// </summary>
        private bool _checkedContext;

        /// <summary>
        ///     The original locations for which this pass produced a bound replacement.
        /// </summary>
        private readonly List<(TextSpan Span, string Id, bool IsImplicit)> _changes = new();

        /// <summary>
        ///     Initializes a new instance of the <see cref="Rewriter011_WrappingExpression" /> class.
        /// </summary>
        /// <param name="semanticModel">The semantic model of the document to rewrite.</param>
        public Rewriter011_WrappingExpression(SemanticModel semanticModel) => _semanticModel = semanticModel;

        /// <summary>
        ///     Determines whether the rewrite addressed a diagnostic.
        /// </summary>
        /// <param name="diagnostic">The diagnostic on the original tree.</param>
        /// <returns><see langword="true" /> when the indicated operation was replaced; otherwise, <see langword="false" />.</returns>
        public bool Fixes(Diagnostic diagnostic) => _changes.Contains((diagnostic.Location.SourceSpan, diagnostic.Id, diagnostic.Properties.ContainsKey(nameof(IConversionOperation.IsImplicit))));

        /// <summary>
        ///     Rewrites an implicit numeric conversion into an explicit call of the conversion helper.
        /// </summary>
        /// <param name="node">The node to rewrite.</param>
        /// <returns>The rewritten node, or the node visited by the base implementation.</returns>
        /// <remarks>
        ///     A conversion that has to stay a compile-time constant is kept as written, because a helper
        ///     call is never a constant. A literal elsewhere can use a suffix when the spelling
        ///     preserves its value and the target type. A conversion with no available helper keeps its implicit form,
        ///     because the helper matrix of the library is partial. A conversion inside an explicit
        ///     <see langword="checked" /> context is kept as written, because replacing it with a helper
        ///     would suppress the overflow exception the context asks for.
        /// </remarks>
        public override SyntaxNode? Visit(SyntaxNode? node)
        {
            if (node == null || LiteralFacts.IsCaptured(node, _semanticModel))
                return node;

            if (node is MemberDeclarationSyntax { AttributeLists.Count: > 0 } or LocalFunctionStatementSyntax { AttributeLists.Count: > 0 } && node.ChildNodes().OfType<AttributeListSyntax>().SelectMany(static list => list.Attributes).Any(attribute => _semanticModel.GetSymbolInfo(attribute).Symbol?.ContainingType.ToDisplayString() == "System.CodeDom.Compiler.GeneratedCodeAttribute"))
                return node;

            if (node is not ExpressionSyntax expression)
                return base.Visit(node);

            if (expression.ContainsDiagnostics || (expression.ContainsDirectives && expression.DescendantTrivia(expression.Span).Any(static trivia => trivia.IsDirective)) || ArithmeticFacts.IsRequiredConstantContext(expression) || ArithmeticFacts.IsConstantDataElement(expression, _semanticModel))
                return node;

            var start = _changes.Count;
            if (base.Visit(node) is not ExpressionSyntax visited)
                return null;

            if ((start != _changes.Count || visited.RawKind != expression.RawKind) && ArithmeticFacts.MustKeepConstantExpression(expression, _semanticModel) && RequiresConstant(expression) && visited.GetAnnotatedNodes(GeneratedCall).Any())
            {
                _changes.RemoveRange(start, _changes.Count.WrappingSub(start));
                return expression;
            }

            if (visited.RawKind != expression.RawKind && expression is not CheckedExpressionSyntax)
            {
                if (!Binds(expression, visited))
                {
                    _changes.RemoveRange(start, _changes.Count.WrappingSub(start));
                    return expression;
                }

                _changes.Add((expression.Span, expression is CastExpressionSyntax ? Analyzer028_NumericConversions.DIAGNOSTIC_ID : Analyzer025_DefaultUncheckedArithmetic.DIAGNOSTIC_ID, false));
                visited = LiteralFacts.SeparateTokens(expression, KeepComments(expression, visited));
            }

            if (expression is CastExpressionSyntax && visited is CastExpressionSyntax && _semanticModel.GetOperation(expression) is IConversionOperation { Operand.Type: { } source, Type: { } target } && (source.TypeKind == TypeKind.Pointer || NumericFacts.CanOverflow(source, target)))
                return visited;

            if (_checkedContext || expression is ParenthesizedExpressionSyntax or CheckedExpressionSyntax || !CanReplaceImplicitConversion(expression) || IsWrappingHelper(expression) || !TryGetImplicitNumericConversion(expression, out var targetTypeName, out var sourceTypeName))
                return visited;

            if (!LiteralFacts.TryCreateConstantConversion(visited, targetTypeName, out var converted))
            {
                if (!CanConvert(targetTypeName, sourceTypeName) || !Binds(expression, converted = CreateFromUncheckedCall(visited, targetTypeName, sourceTypeName)))
                {
                    if (start == _changes.Count || !_semanticModel.GetConversion(expression).IsConstantExpression)
                        return visited;

                    _changes.RemoveRange(start, _changes.Count.WrappingSub(start));
                    return expression;
                }
            }

            _changes.Add((expression.Span, Analyzer028_NumericConversions.DIAGNOSTIC_ID, true));
            return LiteralFacts.SeparateTokens(expression, converted.WithTriviaFrom(visited));
        }

        /// <summary>
        ///     Checks whether losing a constant can change control flow, binding or the result of a cast.
        /// </summary>
        /// <param name="expression">The original constant expression.</param>
        /// <returns><see langword="true" /> when the expression must stay constant; otherwise, <see langword="false" />.</returns>
        private bool RequiresConstant(ExpressionSyntax expression)
        {
            if (expression.Kind() is SyntaxKind.AddExpression or SyntaxKind.SubtractExpression or SyntaxKind.MultiplyExpression or SyntaxKind.UnaryMinusExpression || ArithmeticFacts.IsDynamicOperand(expression, _semanticModel))
                return true;

            switch (expression.Parent)
            {
                case IfStatementSyntax or WhileStatementSyntax or DoStatementSyntax or WhenClauseSyntax or SwitchStatementSyntax:
                case ForStatementSyntax loop when loop.Condition == expression:
                case ConditionalExpressionSyntax conditional when conditional.Condition == expression:
                case SwitchExpressionSyntax selection when selection.GoverningExpression == expression:
                case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.LogicalAndExpression) || binary.IsKind(SyntaxKind.LogicalOrExpression):
                    return true;
            }

            if (expression is CastExpressionSyntax cast && NumericFacts.IsOutOfRangeFloat(_semanticModel.GetConstantValue(cast.Expression).Value, _semanticModel.GetTypeInfo(cast).Type))
                return true;

            if (_semanticModel.GetConversion(expression) is not { IsUserDefined: true } conversion)
                return false;

            var info = _semanticModel.GetTypeInfo(expression);
            return info.Type == null || info.ConvertedType == null || !SymbolEqualityComparer.Default.Equals(conversion.MethodSymbol, _semanticModel.Compilation.ClassifyConversion(info.Type, info.ConvertedType).MethodSymbol);
        }

        /// <summary>
        ///     Checks the signature and binding of every helper introduced at the original position.
        /// </summary>
        /// <param name="original">The original expression.</param>
        /// <param name="rewritten">The replacement, including conversions and write-back.</param>
        /// <returns>
        ///     <see langword="true" /> when the generated calls bind to the required helpers; otherwise,
        ///     <see langword="false" />.
        /// </returns>
        private bool Binds(ExpressionSyntax original, ExpressionSyntax rewritten)
        {
            foreach (var call in rewritten.GetAnnotatedNodes(GeneratedCall).OfType<InvocationExpressionSyntax>())
            {
                if (_semanticModel.GetSpeculativeSymbolInfo(original.SpanStart, call, SpeculativeBindingOption.BindAsExpression).Symbol is not IMethodSymbol bound)
                    return false;

                var method = bound.ReducedFrom ?? bound;
                if (!SymbolEqualityComparer.Default.Equals(method.ContainingType, NumericFacts.GetHelperType(_semanticModel.Compilation, method.ContainingType.Name)))
                    return false;

                if (HelperFacts.IsNumericConversion(method) && call.Expression is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax receiver } && receiver.Identifier.ValueText == method.ContainingType.Name)
                    continue;

                if (!HelperFacts.IsWrappingHelper(method) || method.Arity != 0 || method.RefKind != RefKind.None || !method.ContainingType.IsStatic)
                    return false;

                if (method is { Name: "FromPtrUnchecked", Parameters.Length: 1, ReturnType.SpecialType: SpecialType.System_UIntPtr } && method.Parameters[0] is { RefKind: RefKind.None, Type: IPointerTypeSymbol { PointedAtType.SpecialType: SpecialType.System_Void } })
                    continue;

                if (!method.IsExtensionMethod || method.ContainingType.Name != GetWrappingTypeName(method.ReturnType) + "Extensions" || method.Parameters.Length != (method.Name == "WrappingNeg" ? 1 : 2) || method.Parameters.Any(parameter => parameter.RefKind != RefKind.None || !SymbolEqualityComparer.Default.Equals(parameter.Type, method.ReturnType)))
                    return false;
            }

            return true;
        }

        /// <summary>
        ///     Retains interior comments and line breaks from tokens removed by a rewrite.
        /// </summary>
        /// <param name="original">The original expression.</param>
        /// <param name="rewritten">The replacement with its exterior trivia.</param>
        /// <returns>The replacement with each original comment and line break retained once.</returns>
        private static ExpressionSyntax KeepComments(ExpressionSyntax original, ExpressionSyntax rewritten)
        {
            var originalTrivia = original.DescendantTrivia(original.Span).Where(Retain).ToArray();
            if (originalTrivia.Length == 0)
                return rewritten;

            var retained = rewritten.DescendantTrivia(rewritten.Span).Where(Retain);
            if (originalTrivia.Select(static trivia => trivia.ToString()).SequenceEqual(retained.Select(static trivia => trivia.ToString())))
                return rewritten;

            if (original is BinaryExpressionSyntax binary && rewritten is InvocationExpressionSyntax call)
                return WithArgumentTrivia(call, original.DescendantTrivia(TextSpan.FromBounds(binary.Left.Span.End, binary.Right.SpanStart)));

            if (original is CastExpressionSyntax cast && rewritten is InvocationExpressionSyntax conversion)
                return WithArgumentTrivia(conversion, original.DescendantTrivia(TextSpan.FromBounds(cast.SpanStart, cast.Expression.SpanStart)));

            if (original is PrefixUnaryExpressionSyntax prefix && prefix.IsKind(SyntaxKind.UnaryMinusExpression))
            {
                var before = TextSpan.FromBounds(prefix.SpanStart, prefix.Operand.SpanStart);
                return WithParenthesisTrivia(rewritten, original.DescendantTrivia(before)).WithTriviaFrom(original);
            }

            if (original is AssignmentExpressionSyntax compound && rewritten is AssignmentExpressionSyntax assignment)
            {
                var between = TextSpan.FromBounds(compound.Left.Span.End, compound.Right.SpanStart);
                var left = assignment.Left;
                return assignment.WithLeft(left.ReplaceTrivia(left.DescendantTrivia(left.Span).Where(Retain), static (_, _) => SyntaxFactory.Space)).WithOperatorToken(assignment.OperatorToken.WithTrailingTrivia(original.DescendantTrivia(between)));
            }

            var clean = rewritten.ReplaceTrivia(retained, static (_, _) => SyntaxFactory.Space);
            if (clean.DescendantNodesAndSelf().OfType<AssignmentExpressionSyntax>().FirstOrDefault() is { } update)
                return clean.ReplaceToken(update.OperatorToken, update.OperatorToken.WithTrailingTrivia(originalTrivia));

            return WithParenthesisTrivia(clean, originalTrivia).WithTriviaFrom(original);

            static bool Retain(SyntaxTrivia trivia) => trivia.IsKind(SyntaxKind.MultiLineCommentTrivia) || trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) || trivia.IsKind(SyntaxKind.EndOfLineTrivia);

            static InvocationExpressionSyntax WithArgumentTrivia(InvocationExpressionSyntax call, IEnumerable<SyntaxTrivia> trivia)
            {
                var list = call.ArgumentList;
                return call.WithArgumentList(list.WithOpenParenToken(list.OpenParenToken.WithTrailingTrivia(trivia)).WithArguments(SyntaxFactory.SingletonSeparatedList(list.Arguments[0].WithoutLeadingTrivia())));
            }

            static ParenthesizedExpressionSyntax WithParenthesisTrivia(ExpressionSyntax expression, IEnumerable<SyntaxTrivia> trivia)
            {
                var open = SyntaxFactory.Token(SyntaxKind.OpenParenToken).WithTrailingTrivia(trivia);
                return SyntaxFactory.ParenthesizedExpression(open, expression.WithoutTrivia(), SyntaxFactory.Token(SyntaxKind.CloseParenToken));
            }
        }

        /// <summary>
        ///     Determines whether the implicit conversion of the expression may be replaced with a helper call.
        /// </summary>
        /// <param name="expression">The expression to inspect.</param>
        /// <returns>
        ///     <see langword="true" /> when the conversion may be replaced; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     The name part of a member access or member binding is bound against
        ///     the type of its receiver, so it must never be wrapped in a helper call.
        /// </remarks>
        private static bool CanReplaceImplicitConversion(ExpressionSyntax expression) => !(expression.Parent is MemberAccessExpressionSyntax memberAccess && memberAccess.Name == expression) && !(expression.Parent is MemberBindingExpressionSyntax memberBinding && memberBinding.Name == expression);

        /// <summary>
        ///     Rewrites a member access without replacing the implicit conversion of its name part.
        /// </summary>
        /// <param name="node">The member access expression to rewrite.</param>
        /// <returns>The rewritten member access.</returns>
        public override SyntaxNode VisitMemberAccessExpression(MemberAccessExpressionSyntax node)
        {
            var expression = (ExpressionSyntax)Visit(node.Expression)!;
            var name = (SimpleNameSyntax)base.Visit(node.Name);
            return node.Update(expression, node.OperatorToken, name);
        }

        /// <summary>
        ///     Rewrites a member binding without replacing the implicit conversion of its name part.
        /// </summary>
        /// <param name="node">The member binding expression to rewrite.</param>
        /// <returns>The rewritten member binding.</returns>
        public override SyntaxNode VisitMemberBindingExpression(MemberBindingExpressionSyntax node) => node.Update(node.OperatorToken, (SimpleNameSyntax)base.Visit(node.Name));

        /// <summary>
        ///     Rewrites the operand of a <see langword="checked" /> or <see langword="unchecked" /> expression.
        /// </summary>
        /// <param name="node">
        ///     The <see langword="checked" /> or <see langword="unchecked" /> expression to rewrite.
        /// </param>
        /// <returns>The rewritten expression.</returns>
        /// <remarks>
        ///     The wrapper is removed only when all overflow-sensitive operations are covered.
        ///     Parentheses preserve the precedence of the original operand.
        /// </remarks>
        public override SyntaxNode? VisitCheckedExpression(CheckedExpressionSyntax node)
        {
            if (IsWrappingHelper(node))
                return base.VisitCheckedExpression(node);

            var previous = _checkedContext;
            _checkedContext = node.IsKind(SyntaxKind.CheckedExpression);
            var expression = (ExpressionSyntax)Visit(node.Expression)!;
            _checkedContext = previous;

            if (node.IsKind(SyntaxKind.CheckedExpression) || !CanRemoveContext(node))
                return node.WithExpression(expression);

            _changes.Add((node.Keyword.Span, Analyzer024_ExplicitOverflowContext.DIAGNOSTIC_ID, false));
            var open = node.OpenParenToken.WithLeadingTrivia(node.GetLeadingTrivia()).WithTrailingTrivia(node.Keyword.TrailingTrivia.AddRange(node.OpenParenToken.LeadingTrivia).AddRange(node.OpenParenToken.TrailingTrivia));
            return SyntaxFactory.ParenthesizedExpression(open, expression, node.CloseParenToken);
        }

        /// <summary>
        ///     Rewrites the block of a <see langword="checked" /> or <see langword="unchecked" /> statement.
        /// </summary>
        /// <param name="node">
        ///     The <see langword="checked" /> or <see langword="unchecked" /> statement to rewrite.
        /// </param>
        /// <returns>The rewritten statement.</returns>
        /// <remarks>
        ///     The block keeps its scope, comments and directives. The keyword remains if an operation
        ///     still depends on the explicit overflow context.
        /// </remarks>
        public override SyntaxNode? VisitCheckedStatement(CheckedStatementSyntax node)
        {
            if (IsWrappingHelper(node))
                return base.VisitCheckedStatement(node);

            var previous = _checkedContext;
            _checkedContext = node.IsKind(SyntaxKind.CheckedStatement);
            var block = (BlockSyntax)Visit(node.Block)!;
            _checkedContext = previous;

            if (node.IsKind(SyntaxKind.CheckedStatement) || !CanRemoveContext(node))
                return node.WithBlock(block);

            _changes.Add((node.Keyword.Span, Analyzer024_ExplicitOverflowContext.DIAGNOSTIC_ID, false));
            return block.WithLeadingTrivia(node.GetLeadingTrivia().AddRange(node.Keyword.TrailingTrivia).AddRange(block.GetLeadingTrivia()));
        }

        /// <summary>
        ///     Checks whether the enclosing overflow context can be removed.
        /// </summary>
        /// <param name="node">The explicit unchecked expression or statement.</param>
        /// <returns><see langword="true" /> when the context can be removed; otherwise, <see langword="false" />.</returns>
        private bool CanRemoveContext(SyntaxNode node)
        {
            if (node.ContainsDirectives && node.DescendantTrivia(node.Span).Any(static trivia => trivia.IsDirective))
                return false;

            var becomesChecked = _checkedContext || _semanticModel.Compilation.Options.CheckOverflow;
            foreach (var child in node.DescendantNodes(current => current == node || current is not (CheckedExpressionSyntax or CheckedStatementSyntax)))
            {
                if (becomesChecked && child is ForEachStatementSyntax loop)
                {
                    var info = _semanticModel.GetForEachStatementInfo(loop);
                    var source = Underlying(info.ElementType);
                    var target = Underlying(_semanticModel.GetTypeInfo(loop.Type).Type);
                    if (info.ElementConversion.IsIdentity)
                        continue;

                    if (info.ElementConversion.IsUserDefined || info.ElementConversion.IsDynamic || NumericFacts.CanOverflow(source, target))
                        return false;

                    if (source is not INamedTypeSymbol { IsTupleType: true } fromTuple || target is not INamedTypeSymbol { IsTupleType: true } toTuple)
                        continue;

                    var pending = new Stack<(INamedTypeSymbol Source, INamedTypeSymbol Target)>();
                    pending.Push((fromTuple, toTuple));
                    while (pending.Count > 0)
                    {
                        var (from, to) = pending.Pop();
                        if (from.TupleElements.Length != to.TupleElements.Length)
                            return false;

                        for (var i = 0; i < from.TupleElements.Length; i = i.WrappingAdd(1))
                        {
                            var input = from.TupleElements[i].Type;
                            var output = to.TupleElements[i].Type;
                            var conversion = _semanticModel.Compilation.ClassifyConversion(input, output);
                            if (conversion.IsIdentity)
                                continue;

                            if (conversion.IsUserDefined || input.TypeKind == TypeKind.Dynamic)
                                return false;

                            source = Underlying(input);
                            target = Underlying(output);
                            if (source is INamedTypeSymbol { IsTupleType: true } left && target is INamedTypeSymbol { IsTupleType: true } right)
                                pending.Push((left, right));
                            else if (NumericFacts.CanOverflow(source, target))
                                return false;
                        }
                    }
                }
                else if (becomesChecked && child is LambdaExpressionSyntax lambda && LiteralFacts.IsCaptured(lambda, _semanticModel) && _semanticModel.GetOperation(lambda) is IAnonymousFunctionOperation function)
                {
                    if (HasIntegralConversion(function))
                        return false;
                }
                else if (becomesChecked && child is QueryExpressionSyntax query && _semanticModel.GetOperation(query) is { } translated)
                {
                    if (translated.Descendants().Any(static item => item is IConversionOperation { Operand: IAnonymousFunctionOperation selector } && LiteralFacts.IsExpressionTree(item.Type) && HasIntegralConversion(selector)))
                        return false;
                }
                else if (child is CastExpressionSyntax)
                {
                    if (!_changes.Contains((child.Span, Analyzer028_NumericConversions.DIAGNOSTIC_ID, false)))
                        return false;
                }
                else if (child.Kind() is SyntaxKind.LeftShiftAssignmentExpression or SyntaxKind.RightShiftAssignmentExpression or SyntaxKind.UnsignedRightShiftAssignmentExpression && _semanticModel.GetOperation(child) is ICompoundAssignmentOperation { OutConversion.IsIdentity: false })
                {
                    return false;
                }
                else if (child.Kind() is SyntaxKind.AddExpression or SyntaxKind.SubtractExpression or SyntaxKind.MultiplyExpression or SyntaxKind.DivideExpression or SyntaxKind.AddAssignmentExpression or SyntaxKind.SubtractAssignmentExpression or SyntaxKind.MultiplyAssignmentExpression or SyntaxKind.DivideAssignmentExpression or SyntaxKind.UnaryMinusExpression or SyntaxKind.PreIncrementExpression or SyntaxKind.PreDecrementExpression or SyntaxKind.PostIncrementExpression or SyntaxKind.PostDecrementExpression)
                {
                    if (!_changes.Contains((child.Span, Analyzer025_DefaultUncheckedArithmetic.DIAGNOSTIC_ID, false)))
                        return false;
                }
            }

            return true;

            static bool HasIntegralConversion(IAnonymousFunctionOperation function) => function.Descendants().Any(static item => item is IConversionOperation { IsImplicit: true, Conversion.IsIdentity: false } conversion && NumericFacts.IsIntegral(Underlying(conversion.Operand.Type)) && NumericFacts.IsIntegral(Underlying(conversion.Type)));

            static ITypeSymbol? Underlying(ITypeSymbol? type)
            {
                if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
                    type = nullable.TypeArguments[0];

                return (type as INamedTypeSymbol)?.EnumUnderlyingType ?? type;
            }
        }

        /// <summary>
        ///     Replaces an integral addition, subtraction or multiplication with the wrapping helper.
        /// </summary>
        /// <param name="node">The binary expression to rewrite.</param>
        /// <returns>The rewritten expression.</returns>
        /// <remarks>
        ///     The operands are converted to the type of the operation first, because
        ///     the helper that is called is the one of that type. The operation is left
        ///     untouched when the helper, or one of the conversions it needs, does not exist.
        /// </remarks>
        public override SyntaxNode? VisitBinaryExpression(BinaryExpressionSyntax node)
        {
            if (_checkedContext || IsWrappingHelper(node) || ArithmeticFacts.IsCheckedSizeArithmetic(node, _semanticModel) || !TryGetWrappingOperation(node, out var methodName, out var resultType))
                return base.VisitBinaryExpression(node);

            var resultTypeName = GetWrappingTypeName(resultType)!;
            var leftTypeName = GetWrappingTypeName(node.Left);
            var rightTypeName = GetWrappingTypeName(node.Right);
            if (!NumericFacts.HasBinaryWrappingHelper(_semanticModel.Compilation, resultTypeName, methodName) || !CanConvert(resultTypeName, leftTypeName) || !CanConvert(resultTypeName, rightTypeName))
                return base.VisitBinaryExpression(node);

            var left = (ExpressionSyntax)Visit(node.Left)!;
            var right = (ExpressionSyntax)Visit(node.Right)!;
            return CreateCall(ConvertOperand(left, resultTypeName, leftTypeName), methodName, ConvertOperand(right, resultTypeName, rightTypeName).WithoutTrailingTrivia()).WithTriviaFrom(node);
        }

        /// <summary>
        ///     Replaces a unary minus, prefix increment or prefix decrement with the wrapping helper.
        /// </summary>
        /// <param name="node">The prefix unary expression to rewrite.</param>
        /// <returns>The rewritten expression.</returns>
        /// <remarks>
        ///     Negation uses the promoted type. For example, a byte operand is promoted with <c>I32.FromU8Unchecked</c>.
        /// </remarks>
        public override SyntaxNode? VisitPrefixUnaryExpression(PrefixUnaryExpressionSyntax node)
        {
            if (_checkedContext || IsWrappingHelper(node))
                return base.VisitPrefixUnaryExpression(node);

            if (node.IsKind(SyntaxKind.UnaryMinusExpression) && !ArithmeticFacts.IsCheckedSizeArithmetic(node, _semanticModel) && TryGetWrappingNeg(node, out var resultType))
            {
                var resultTypeName = GetWrappingTypeName(resultType)!;
                if (!NumericFacts.HasWrappingNegHelper(_semanticModel.Compilation, resultTypeName))
                    return base.VisitPrefixUnaryExpression(node);

                var start = _changes.Count;
                var operand = (ExpressionSyntax)Visit(node.Operand)!;
                var operandType = _semanticModel.GetTypeInfo(node.Operand);
                if (operandType.ConvertedType != null && operandType.ConvertedType.SpecialType != resultType.SpecialType)
                {
                    operand = SyntaxFactory.CastExpression(GetTypeSyntax(resultType), operand);
                }
                else if (NumericFacts.GetHelperTypeName(operandType.Type) is { } sourceTypeName && sourceTypeName != resultTypeName)
                {
                    var promotion = (SyntaxHelpers.UnwrapContext(node.Operand).Span, Analyzer028_NumericConversions.DIAGNOSTIC_ID, true);
                    if (_changes.IndexOf(promotion, start) < 0)
                    {
                        operand = CreateFromUncheckedCall(operand, resultTypeName, sourceTypeName);
                        _changes.Add(promotion);
                    }
                }

                return CreateCall(operand, "WrappingNeg").WithTriviaFrom(node);
            }

            if ((node.IsKind(SyntaxKind.PreIncrementExpression) || node.IsKind(SyntaxKind.PreDecrementExpression)) && !ArithmeticFacts.IsCheckedSizeArithmetic(node, _semanticModel))
                return RewriteIncrement(node, node.Operand, true, node.IsKind(SyntaxKind.PreIncrementExpression));

            return base.VisitPrefixUnaryExpression(node);
        }

        /// <summary>
        ///     Replaces a postfix increment or decrement with the wrapping helper.
        /// </summary>
        /// <param name="node">The postfix unary expression to rewrite.</param>
        /// <returns>The rewritten expression.</returns>
        public override SyntaxNode? VisitPostfixUnaryExpression(PostfixUnaryExpressionSyntax node)
        {
            if (_checkedContext || IsWrappingHelper(node))
                return base.VisitPostfixUnaryExpression(node);

            if ((node.IsKind(SyntaxKind.PostIncrementExpression) || node.IsKind(SyntaxKind.PostDecrementExpression)) && !ArithmeticFacts.IsCheckedSizeArithmetic(node, _semanticModel))
                return RewriteIncrement(node, node.Operand, false, node.IsKind(SyntaxKind.PostIncrementExpression));

            return base.VisitPostfixUnaryExpression(node);
        }

        /// <summary>
        ///     Replaces an integral compound assignment with an assignment to the same target and a wrapping call.
        /// </summary>
        /// <param name="node">The assignment expression to rewrite.</param>
        /// <returns>The rewritten expression.</returns>
        /// <remarks>
        ///     The left operand is written twice, so the target must be a stable location. The arithmetic is performed
        ///     in the promoted type of the target, and the result is converted back to the target type afterwards.
        /// </remarks>
        public override SyntaxNode? VisitAssignmentExpression(AssignmentExpressionSyntax node)
        {
            if (_checkedContext || IsWrappingHelper(node) || ArithmeticFacts.IsCheckedSizeArithmetic(node, _semanticModel) || !TryGetWrappingAssignment(node, out var methodName, out var targetType) || !CanDuplicateLValue(node.Left))
                return base.VisitAssignmentExpression(node);

            var targetTypeName = GetWrappingTypeName(targetType)!;
            var arithmeticType = GetArithmeticType(targetType);
            var arithmeticTypeName = GetWrappingTypeName(arithmeticType)!;
            var rightTypeName = GetWrappingTypeName(node.Right);
            if (!NumericFacts.HasBinaryWrappingHelper(_semanticModel.Compilation, arithmeticTypeName, methodName) || !CanConvert(arithmeticTypeName, targetTypeName) || !CanConvert(arithmeticTypeName, rightTypeName) || !CanConvert(targetTypeName, arithmeticTypeName))
                return base.VisitAssignmentExpression(node);

            var left = ((ExpressionSyntax)Visit(node.Left)!).WithoutTrivia();
            var right = ((ExpressionSyntax)Visit(node.Right)!).WithoutTrivia();
            ExpressionSyntax value = CreateCall(ConvertOperand(left, arithmeticTypeName, targetTypeName), methodName, ConvertOperand(right, arithmeticTypeName, rightTypeName));
            if (arithmeticType.SpecialType != targetType.SpecialType)
                value = CreateFromUncheckedCall(value, targetTypeName, arithmeticTypeName);

            return CreateAssignment(left, value).WithTriviaFrom(node);
        }

        /// <summary>
        ///     Rewrites a cast into a call of the matching conversion helper.
        /// </summary>
        /// <param name="node">The cast expression to rewrite.</param>
        /// <returns>The rewritten expression.</returns>
        /// <remarks>
        ///     A pointer is converted through <c>Usize.FromPtrUnchecked</c> and, when the target is not
        ///     the native-sized unsigned type, through the conversion helper of the target type. A cast
        ///     whose value has to stay a compile-time constant is written as a constant expression, and
        ///     other eligible casts use the matching wrapper conversion when available. A cast inside an explicit
        ///     <see langword="checked" /> context is kept as written so that it keeps throwing on overflow.
        /// </remarks>
        public override SyntaxNode? VisitCastExpression(CastExpressionSyntax node)
        {
            if (_checkedContext || IsWrappingHelper(node))
                return base.VisitCastExpression(node);

            if (_semanticModel.GetOperation(node) is IConversionOperation { IsChecked: true, ConstantValue.HasValue: false } conversion && (conversion.Operand.Type?.TypeKind != TypeKind.Pointer || conversion.Type?.SpecialType != SpecialType.System_UIntPtr))
                return base.VisitCastExpression(node);

            if (TryGetPointerConversion(node, out var pointerTargetTypeName))
            {
                var pointerValue = CreateFromPtrUncheckedCall((ExpressionSyntax)Visit(node.Expression)!);
                return pointerTargetTypeName == SR.USIZE_TYPE_NAME ? pointerValue.WithTriviaFrom(node) : CreateFromUncheckedCall(pointerValue, pointerTargetTypeName, SR.USIZE_TYPE_NAME).WithTriviaFrom(node);
            }

            if (!TryGetWrappingConversion(node, out var targetTypeName, out var sourceTypeName) || ArithmeticFacts.RequiresConstantConversion(node, _semanticModel))
                return base.VisitCastExpression(node);

            var value = (ExpressionSyntax)Visit(node.Expression)!;
            if (sourceTypeName == SR.INT32_TYPE_NAME && LiteralFacts.TryCreateConstantConversion(value, targetTypeName, out var literal))
                return literal.WithTriviaFrom(node);

            return CreateFromUncheckedCall(value, targetTypeName, sourceTypeName).WithTriviaFrom(node);
        }

        /// <summary>
        ///     Rewrites an increment or decrement operator that is an operation on a stable target.
        /// </summary>
        /// <param name="node">The increment or decrement node.</param>
        /// <param name="operand">The operand of the operator.</param>
        /// <param name="isPrefix">A value indicating whether the operator is written before its operand.</param>
        /// <param name="isIncrement">A value indicating whether the operator increments rather than decrements.</param>
        /// <returns>The rewritten expression.</returns>
        private SyntaxNode? RewriteIncrement(SyntaxNode node, ExpressionSyntax operand, bool isPrefix, bool isIncrement) => _semanticModel.GetOperation(node) is IIncrementOrDecrementOperation { OperatorMethod: null } operation && (!operation.IsChecked || IsBoundedStep(node, operand, isIncrement)) ? RewriteIncrementCore(node, operand, isPrefix, isIncrement, operation.Type!) : VisitIncrementWithoutRewrite(node);

        /// <summary>
        ///     Visits an increment or decrement with the base implementation of the matching node kind.
        /// </summary>
        /// <param name="node">The prefix or postfix increment or decrement node.</param>
        /// <returns>
        ///     The node visited by the base implementation, or
        ///     <see langword="null" /> when the base visit removes the node.
        /// </returns>
        /// <remarks>
        ///     Calling <c>base.Visit(node)</c> would dispatch back to the override that requested the rewrite
        ///     and recurse until the stack overflows, so the base visit is selected by the node kind instead.
        /// </remarks>
        private SyntaxNode? VisitIncrementWithoutRewrite(SyntaxNode node) => node is PrefixUnaryExpressionSyntax prefix ? base.VisitPrefixUnaryExpression(prefix) : base.VisitPostfixUnaryExpression((PostfixUnaryExpressionSyntax)node);

        /// <summary>
        ///     Builds the assignment that implements an increment or decrement with a wrapping helper.
        /// </summary>
        /// <param name="node">The increment or decrement node.</param>
        /// <param name="operand">The operand of the operator.</param>
        /// <param name="isPrefix">A value indicating whether the operator is written before its operand.</param>
        /// <param name="isIncrement">A value indicating whether the operator increments rather than decrements.</param>
        /// <param name="targetType">The type of the operand.</param>
        /// <returns>The rewritten expression.</returns>
        /// <remarks>
        ///     A prefix operator yields the assigned value. A postfix operator reconstructs the old
        ///     value from the assignment result with the inverse operation, without reading the target
        ///     again. The assignment and the arithmetic share a stable target.
        /// </remarks>
        private SyntaxNode? RewriteIncrementCore(SyntaxNode node, ExpressionSyntax operand, bool isPrefix, bool isIncrement, ITypeSymbol targetType)
        {
            if (GetWrappingTypeName(targetType) == null || !CanDuplicateLValue(operand))
                return VisitIncrementWithoutRewrite(node);

            var arithmeticType = GetArithmeticType(targetType);
            var targetTypeName = GetWrappingTypeName(targetType)!;
            var arithmeticTypeName = GetWrappingTypeName(arithmeticType)!;
            var operationName = isIncrement ? "WrappingAdd" : "WrappingSub";
            if (!NumericFacts.HasBinaryWrappingHelper(_semanticModel.Compilation, arithmeticTypeName, operationName) || !CanConvert(arithmeticTypeName, targetTypeName) || !CanConvert(arithmeticTypeName, SR.INT32_TYPE_NAME) || !CanConvert(targetTypeName, arithmeticTypeName))
                return VisitIncrementWithoutRewrite(node);

            var left = ((ExpressionSyntax)Visit(operand)!).WithoutTrivia();
            ExpressionSyntax one = SyntaxFactory.LiteralExpression(SyntaxKind.NumericLiteralExpression, SyntaxFactory.Literal(1));
            one = ConvertOperand(one, arithmeticTypeName, SR.INT32_TYPE_NAME);
            ExpressionSyntax value = CreateCall(ConvertOperand(left, arithmeticTypeName, targetTypeName), operationName, one);
            if (arithmeticType.SpecialType != targetType.SpecialType)
                value = CreateFromUncheckedCall(value, targetTypeName, arithmeticTypeName);

            var assignment = CreateAssignment(left, value);
            if (LiteralFacts.IsValueDiscarded(node, _semanticModel))
                return assignment.WithTriviaFrom(node);

            if (isPrefix)
                return SyntaxFactory.ParenthesizedExpression(assignment).WithTriviaFrom(node);

            ExpressionSyntax oldValue = SyntaxFactory.ParenthesizedExpression(assignment);
            if (arithmeticType.SpecialType != targetType.SpecialType)
                oldValue = CreateFromUncheckedCall(oldValue, arithmeticTypeName, targetTypeName);

            oldValue = CreateCall(oldValue, isIncrement ? "WrappingSub" : "WrappingAdd", one);
            if (arithmeticType.SpecialType != targetType.SpecialType)
                oldValue = CreateFromUncheckedCall(oldValue, targetTypeName, arithmeticTypeName);

            return oldValue.WithTriviaFrom(node);
        }

        /// <summary>
        ///     Gets the wrapping helper name and the result type of a binary arithmetic expression.
        /// </summary>
        /// <param name="node">The binary expression to classify.</param>
        /// <param name="methodName">The name of the wrapping helper that implements the operation.</param>
        /// <param name="resultType">The type of the operation.</param>
        /// <returns>
        ///     <see langword="true" /> when the expression is a wrappable
        ///     integral operation; otherwise, <see langword="false" />.
        /// </returns>
        private bool TryGetWrappingOperation(BinaryExpressionSyntax node, out string methodName, out ITypeSymbol resultType)
        {
            methodName = node.Kind() switch
            {
                SyntaxKind.AddExpression => "WrappingAdd",
                SyntaxKind.SubtractExpression => "WrappingSub",
                SyntaxKind.MultiplyExpression => "WrappingMul",
                _ => string.Empty
            };

            resultType = null!;
            if (methodName.Length == 0 || ArithmeticFacts.MustKeepConstantExpression(node, _semanticModel) || _semanticModel.GetOperation(node) is not IBinaryOperation { OperatorMethod: null, Type: { } type } operation || GetWrappingTypeName(type) == null || (operation.IsChecked && !IsBoundedBinary(node)))
                return false;

            resultType = type;
            return true;
        }

        /// <summary>
        ///     Gets the result type of a unary minus that can be wrapping.
        /// </summary>
        /// <param name="node">The unary expression to classify.</param>
        /// <param name="resultType">The type of the operation.</param>
        /// <returns>
        ///     <see langword="true" /> when the expression is a wrappable
        ///     negation; otherwise, <see langword="false" />.
        /// </returns>
        private bool TryGetWrappingNeg(PrefixUnaryExpressionSyntax node, out ITypeSymbol resultType)
        {
            resultType = null!;
            if (ArithmeticFacts.MustKeepConstantExpression(node, _semanticModel) || _semanticModel.GetOperation(node) is not IUnaryOperation { OperatorMethod: null, Type: { } type } operation || GetWrappingTypeName(type) == null || (operation.IsChecked && !NumericFacts.IsSmallIntegral(_semanticModel.GetTypeInfo(node.Operand).Type)))
                return false;

            resultType = type;
            return true;
        }

        /// <summary>
        ///     Gets the wrapping helper name and the target type of a compound assignment.
        /// </summary>
        /// <param name="node">The assignment expression to classify.</param>
        /// <param name="methodName">
        ///     The name of the wrapping helper that implements the arithmetic of the assignment.
        /// </param>
        /// <param name="targetType">The type of the assignment result.</param>
        /// <returns>
        ///     <see langword="true" /> when the assignment is a wrappable
        ///     integral operation; otherwise, <see langword="false" />.
        /// </returns>
        private bool TryGetWrappingAssignment(AssignmentExpressionSyntax node, out string methodName, out ITypeSymbol targetType)
        {
            methodName = node.Kind() switch
            {
                SyntaxKind.AddAssignmentExpression => "WrappingAdd",
                SyntaxKind.SubtractAssignmentExpression => "WrappingSub",
                SyntaxKind.MultiplyAssignmentExpression => "WrappingMul",
                _ => string.Empty
            };

            targetType = null!;
            if (methodName.Length == 0 || _semanticModel.GetOperation(node) is not ICompoundAssignmentOperation { OperatorMethod: null, IsChecked: false, Type: { } type } || GetWrappingTypeName(type) == null)
                return false;

            targetType = type;
            return true;
        }

        /// <summary>
        ///     Determines whether the expression can be written twice without changing the behavior of the code.
        /// </summary>
        /// <param name="expression">The expression to classify.</param>
        /// <returns>
        ///     <see langword="true" /> when the expression may be duplicated; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     Only a stable local, parameter or writable field, and a field or array element
        ///     whose receiver is itself side effect free, are considered stable, because a
        ///     property access or an indexer call may run arbitrary code for every evaluation.
        /// </remarks>
        private bool CanDuplicateLValue(ExpressionSyntax expression)
        {
            expression = SyntaxHelpers.UnwrapParentheses(expression);
            if (_semanticModel.GetOperation(expression)?.DescendantsAndSelf().Any(static operation => operation.Type?.TypeKind == TypeKind.Dynamic || operation is IConversionOperation { OperatorMethod: not null } or IBinaryOperation { OperatorMethod: not null } or IUnaryOperation { OperatorMethod: not null } or IFieldReferenceOperation { Field.IsVolatile: true }) == true)
                return false;

            switch (expression)
            {
                case IdentifierNameSyntax identifier:
                    return IsStableVariable(_semanticModel.GetSymbolInfo(identifier).Symbol);

                case MemberAccessExpressionSyntax memberAccess when memberAccess.IsKind(SyntaxKind.PointerMemberAccessExpression):
                    return IsSideEffectFree(memberAccess.Expression);

                case MemberAccessExpressionSyntax memberAccess:
                    if (_semanticModel.GetSymbolInfo(memberAccess).Symbol is not IFieldSymbol)
                        return false;
                    return _semanticModel.GetSymbolInfo(memberAccess).Symbol is IFieldSymbol { IsStatic: true } || memberAccess.Expression.IsKind(SyntaxKind.ThisExpression) || memberAccess.Expression.IsKind(SyntaxKind.BaseExpression) || IsSideEffectFree(memberAccess.Expression);

                case PrefixUnaryExpressionSyntax pointerDereference when pointerDereference.IsKind(SyntaxKind.PointerIndirectionExpression):
                    return IsSideEffectFree(pointerDereference.Operand);

                case ElementAccessExpressionSyntax elementAccess:
                    return _semanticModel.GetTypeInfo(elementAccess.Expression).Type is IArrayTypeSymbol && IsSideEffectFree(elementAccess.Expression) && elementAccess.ArgumentList.Arguments.All(argument => IsSideEffectFree(argument.Expression));

                default:
                    return false;
            }
        }

        /// <summary>
        ///     Determines whether evaluating the expression has no observable side effect.
        /// </summary>
        /// <param name="expression">The expression to classify.</param>
        /// <returns>
        ///     <see langword="true" /> when the evaluation is free of
        ///     side effects; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     Literals, stable variables, fields, the instance reference and expressions built only
        ///     from those are side effect free. Calls, object creations, increments and assignments are
        ///     not, and neither are property accesses or indexer calls, because they may run user code.
        ///     The operands are collected on a work list, so a nested expression is inspected without
        ///     a recursive call.
        /// </remarks>
        private bool IsSideEffectFree(ExpressionSyntax expression)
        {
            var pending = new Stack<ExpressionSyntax>();
            pending.Push(expression);
            while (pending.Count > 0)
            {
                switch (pending.Pop())
                {
                    case IdentifierNameSyntax identifier:
                        if (!IsStableVariable(_semanticModel.GetSymbolInfo(identifier).Symbol))
                            return false;
                        break;

                    case LiteralExpressionSyntax or ThisExpressionSyntax or BaseExpressionSyntax:
                        break;

                    case ParenthesizedExpressionSyntax parenthesized:
                        pending.Push(parenthesized.Expression);
                        break;

                    case CastExpressionSyntax cast:
                        pending.Push(cast.Expression);
                        break;

                    case PrefixUnaryExpressionSyntax prefix:
                        if (prefix.IsKind(SyntaxKind.PreIncrementExpression) || prefix.IsKind(SyntaxKind.PreDecrementExpression))
                            return false;
                        pending.Push(prefix.Operand);
                        break;

                    case BinaryExpressionSyntax binary:
                        pending.Push(binary.Left);
                        pending.Push(binary.Right);
                        break;

                    case MemberAccessExpressionSyntax member:
                        if (_semanticModel.GetSymbolInfo(member).Symbol is not IFieldSymbol)
                            return false;
                        pending.Push(member.Expression);
                        break;

                    case ElementAccessExpressionSyntax elementAccess:
                        if (_semanticModel.GetTypeInfo(elementAccess.Expression).Type is not IArrayTypeSymbol)
                            return false;
                        pending.Push(elementAccess.Expression);
                        foreach (var argument in elementAccess.ArgumentList.Arguments)
                            pending.Push(argument.Expression);
                        break;

                    default:
                        return false;
                }
            }

            return true;
        }

        /// <summary>
        ///     Determines whether the symbol denotes a variable that can be read twice with the same value.
        /// </summary>
        /// <param name="symbol">The symbol to classify.</param>
        /// <returns>
        ///     <see langword="true" /> when the symbol is a local, a parameter
        ///     or a writable field; otherwise, <see langword="false" />.
        /// </returns>
        private static bool IsStableVariable(ISymbol? symbol) => symbol is ILocalSymbol or IParameterSymbol || symbol is IFieldSymbol { IsReadOnly: false };

        /// <summary>
        ///     Gets an integer constant or the unchanged initializer of a local in the same block.
        /// </summary>
        /// <param name="operand">The original operand.</param>
        /// <param name="value">The proven value.</param>
        /// <returns><see langword="true" /> for a known value; otherwise, <see langword="false" />.</returns>
        private bool TryGetInt32(ExpressionSyntax operand, out int value)
        {
            if (_semanticModel.GetConstantValue(operand) is { HasValue: true, Value: int constant })
            {
                value = constant;
                return true;
            }

            value = 0;
            if (operand is not IdentifierNameSyntax identifier || _semanticModel.GetSymbolInfo(identifier).Symbol is not ILocalSymbol { Type.SpecialType: SpecialType.System_Int32, RefKind: RefKind.None } local || local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is not VariableDeclaratorSyntax { Initializer.Value: { } initializer, Parent.Parent: LocalDeclarationStatementSyntax declaration } || _semanticModel.GetConstantValue(initializer) is not { HasValue: true, Value: int number })
                return false;

            var statement = operand.FirstAncestorOrSelf<StatementSyntax>();
            if (statement is not (ReturnStatementSyntax or ExpressionStatementSyntax or LocalDeclarationStatementSyntax) || statement.Parent is not BlockSyntax block || block != declaration.Parent || statement.SpanStart <= declaration.SpanStart)
                return false;

            if (declaration.Declaration.Variables.Count != 1 || statement.DescendantNodes().Any(item => item is AnonymousFunctionExpressionSyntax || (item is IdentifierNameSyntax other && other.SpanStart < operand.SpanStart && other.Identifier.ValueText == identifier.Identifier.ValueText)))
                return false;

            var flow = _semanticModel.AnalyzeDataFlow(declaration, statement);
            if (flow is not { Succeeded: true } || flow.Captured.Contains(local, SymbolEqualityComparer.Default) || flow.UnsafeAddressTaken.Contains(local, SymbolEqualityComparer.Default))
                return false;

            var start = block.Statements.IndexOf(declaration).WrappingAdd(1);
            var end = block.Statements.IndexOf(statement);
            if (start < end)
            {
                for (var index = start; index < end; index = index.WrappingAdd(1))
                {
                    if (block.Statements[index] is not LocalDeclarationStatementSyntax previous || previous.DescendantNodes().Any(static item => item is RefExpressionSyntax))
                        return false;
                }

                var intervening = _semanticModel.AnalyzeDataFlow(block.Statements[start], block.Statements[end.WrappingSub(1)]);
                if (intervening is not { Succeeded: true } || intervening.WrittenInside.Contains(local, SymbolEqualityComparer.Default))
                    return false;
            }

            value = number;
            return true;
        }

        /// <summary>
        ///     Checks whether an increment or decrement of a known local stays in range.
        /// </summary>
        /// <param name="node">The update expression.</param>
        /// <param name="operand">The target of the update.</param>
        /// <param name="increment">Whether the operation increments the target.</param>
        /// <returns><see langword="true" /> for a bounded step; otherwise, <see langword="false" />.</returns>
        private bool IsBoundedStep(SyntaxNode node, ExpressionSyntax operand, bool increment) => _semanticModel.GetTypeInfo((ExpressionSyntax)node).Type?.SpecialType == SpecialType.System_Int32 && TryGetInt32(operand, out var value) && (increment ? value < int.MaxValue : value > int.MinValue);

        /// <summary>
        ///     Checks whether a promoted operation or a calculation on known operands stays in range.
        /// </summary>
        /// <param name="node">The binary operation.</param>
        /// <returns><see langword="true" /> for a bounded calculation; otherwise, <see langword="false" />.</returns>
        private bool IsBoundedBinary(BinaryExpressionSyntax node)
        {
            if (NumericFacts.IsSmallIntegral(_semanticModel.GetTypeInfo(node.Left).Type) && NumericFacts.IsSmallIntegral(_semanticModel.GetTypeInfo(node.Right).Type) && !node.IsKind(SyntaxKind.MultiplyExpression))
                return true;

            if (!TryGetInt32(node.Left, out var left) || !TryGetInt32(node.Right, out var right))
                return false;

            var expression = node.WithLeft(SyntaxFactory.LiteralExpression(SyntaxKind.NumericLiteralExpression, SyntaxFactory.Literal(left))).WithRight(SyntaxFactory.LiteralExpression(SyntaxKind.NumericLiteralExpression, SyntaxFactory.Literal(right)));
            var statement = SyntaxFactory.ReturnStatement(expression);
            return _semanticModel.TryGetSpeculativeSemanticModel(node.SpanStart, statement, out var model) && model.GetConstantValue(statement.Expression!).HasValue;
        }

        /// <summary>
        ///     Gets the type in which the arithmetic on the given type is performed.
        /// </summary>
        /// <param name="type">The type of the value that the arithmetic is applied to.</param>
        /// <returns>The type of the arithmetic operation.</returns>
        /// <remarks>
        ///     The language promotes the small integral types to <see cref="int" /> for binary
        ///     arithmetic, and the library declares the wrapping helpers for exactly those promoted types.
        /// </remarks>
        private ITypeSymbol GetArithmeticType(ITypeSymbol type) => type.SpecialType is SpecialType.System_SByte or SpecialType.System_Byte or SpecialType.System_Int16 or SpecialType.System_UInt16 ? _semanticModel.Compilation.GetSpecialType(SpecialType.System_Int32) : type;

        /// <summary>
        ///     Gets the name of the wrapper type that declares the wrapping helpers for the type of the expression.
        /// </summary>
        /// <param name="expression">The expression whose wrapper type is requested.</param>
        /// <returns>
        ///     The wrapper type name, or <see langword="null" /> when the expression has no wrapper type.
        /// </returns>
        /// <remarks>
        ///     The type of the expression is resolved from the converted type first, because an argument or an
        ///     operand already has the type it is converted to. When that fails, the initializer of the local
        ///     variable that the expression refers to and the return type of the called helper are used, and
        ///     finally the type that the equivalent binary operation would have is computed speculatively.
        ///     A parenthesized expression and a local variable are unwrapped in a loop, so the lookup walks
        ///     the chain of references without a recursive call.
        /// </remarks>
        private string? GetWrappingTypeName(ExpressionSyntax expression)
        {
            while (true)
            {
                var typeInfo = _semanticModel.GetTypeInfo(expression);
                var typeName = GetWrappingTypeName(typeInfo.ConvertedType) ?? GetWrappingTypeName(typeInfo.Type);
                if (typeName != null)
                    return typeName;

                if (expression is ParenthesizedExpressionSyntax parenthesized)
                {
                    expression = parenthesized.Expression;
                    continue;
                }

                if (expression is IdentifierNameSyntax identifier && _semanticModel.GetSymbolInfo(identifier).Symbol is ILocalSymbol local && local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is VariableDeclaratorSyntax { Initializer: { } initializer })
                {
                    expression = initializer.Value;
                    continue;
                }

                if (expression is not InvocationExpressionSyntax invocation || invocation.Expression is not MemberAccessExpressionSyntax memberAccess)
                    return null;

                if (_semanticModel.GetSymbolInfo(invocation).Symbol is IMethodSymbol method && GetWrappingTypeName(method.ReturnType) is { } returnTypeName)
                    return returnTypeName;

                var methodName = memberAccess.Name.Identifier.ValueText;

                return methodName is "WrappingAdd" or "WrappingSub" or "WrappingMul" && invocation.ArgumentList.Arguments.Count == 1 && TryGetWrappingBinaryResultType(memberAccess.Expression, invocation.ArgumentList.Arguments[0].Expression, methodName, out var binaryResultType) ? GetWrappingTypeName(binaryResultType) : null;
            }
        }

        /// <summary>
        ///     Gets the name of the wrapper type that declares the wrapping helpers for the given type.
        /// </summary>
        /// <param name="type">The type to map.</param>
        /// <returns>The wrapper type name, or <see langword="null" /> for an unmapped type.</returns>
        /// <remarks>
        ///     The mapping excludes floating point types, <see cref="decimal" /> and <see cref="char" />.
        /// </remarks>
        private static string? GetWrappingTypeName(ITypeSymbol? type) => type?.SpecialType switch
        {
            SpecialType.System_Byte => "U8",
            SpecialType.System_UInt16 => "U16",
            SpecialType.System_UInt32 => "U32",
            SpecialType.System_UInt64 => "U64",
            SpecialType.System_UIntPtr => "Usize",
            SpecialType.System_SByte => "I8",
            SpecialType.System_Int16 => "I16",
            SpecialType.System_Int32 => "I32",
            SpecialType.System_Int64 => "I64",
            SpecialType.System_IntPtr => "Isize",
            _ => null
        };

        /// <summary>
        ///     Gets the type that the binary operation behind a wrapping call would have.
        /// </summary>
        /// <param name="left">The left operand of the wrapping call.</param>
        /// <param name="right">The right operand of the wrapping call.</param>
        /// <param name="methodName">The name of the wrapping helper.</param>
        /// <param name="resultType">The type of the equivalent binary operation.</param>
        /// <returns>
        ///     <see langword="true" /> when the type could be determined; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     The operation is built speculatively from the two operands, so the result reflects
        ///     the conversions that the language would apply. When the speculative operation has no
        ///     wrapper type, the promoted <see cref="int" /> of two small integral operands is assumed.
        /// </remarks>
        private bool TryGetWrappingBinaryResultType(ExpressionSyntax left, ExpressionSyntax right, string methodName, out ITypeSymbol resultType)
        {
            resultType = null!;
            var binaryKind = methodName switch
            {
                "WrappingAdd" => SyntaxKind.AddExpression,
                "WrappingSub" => SyntaxKind.SubtractExpression,
                "WrappingMul" => SyntaxKind.MultiplyExpression,
                _ => SyntaxKind.None
            };

            if (binaryKind == SyntaxKind.None)
                return false;

            var binary = SyntaxFactory.BinaryExpression(binaryKind, left.WithoutTrivia(), right.WithoutTrivia());
            var speculativeType = _semanticModel.GetSpeculativeTypeInfo(left.SpanStart, binary, SpeculativeBindingOption.BindAsExpression).Type;
            if (GetWrappingTypeName(speculativeType) != null)
            {
                resultType = speculativeType!;
                return true;
            }

            if (!NumericFacts.IsSmallIntegral(_semanticModel.GetTypeInfo(left).Type) || !NumericFacts.IsSmallIntegral(_semanticModel.GetTypeInfo(right).Type))
                return false;

            resultType = _semanticModel.Compilation.GetSpecialType(SpecialType.System_Int32);
            return true;
        }

        /// <summary>
        ///     Gets the two wrapper types of a cast that converts between numbers.
        /// </summary>
        /// <param name="node">The cast expression to classify.</param>
        /// <param name="targetTypeName">The name of the wrapper type that the cast converts to.</param>
        /// <param name="sourceTypeName">The name of the wrapper type that the cast converts from.</param>
        /// <returns>
        ///     <see langword="true" /> when the cast can overflow and the matching wrapper conversion is
        ///     available; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     The conversion is only accepted when both types have a wrapper type, when the cast can
        ///     overflow, and when the target wrapper type declares the matching conversion
        ///     helper. A widening cast is left in place. A constant cast can be rewritten outside a required constant context.
        /// </remarks>
        private bool TryGetWrappingConversion(CastExpressionSyntax node, out string targetTypeName, out string sourceTypeName)
        {
            targetTypeName = string.Empty;
            sourceTypeName = string.Empty;
            if (_semanticModel.GetOperation(node) is not IConversionOperation { OperatorMethod: null, Operand.Type: { } sourceType, Type: { } targetType })
                return false;

            var targetName = NumericFacts.GetHelperTypeName(targetType);
            var sourceName = NumericFacts.GetHelperTypeName(sourceType);
            if (sourceName == null || targetName == null || sourceName == targetName || !NumericFacts.CanOverflow(sourceType, targetType) || !NumericFacts.HasUncheckedConversionHelper(_semanticModel.Compilation, targetName, sourceName))
                return false;

            targetTypeName = targetName;
            sourceTypeName = sourceName;
            return true;
        }

        /// <summary>
        ///     Gets the wrapper type that a pointer cast converts to.
        /// </summary>
        /// <param name="node">The cast expression to classify.</param>
        /// <param name="targetTypeName">The name of the wrapper type that the cast converts to.</param>
        /// <returns>
        ///     <see langword="true" /> when the cast converts a pointer to a mapped numeric type and the
        ///     required conversion helpers are available; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     The conversion is expressed with <c>Usize.FromPtrUnchecked</c> and, for a target other than
        ///     <c>Usize</c>, with the conversion helper of that target, so both helpers have to exist.
        /// </remarks>
        private bool TryGetPointerConversion(CastExpressionSyntax node, out string targetTypeName)
        {
            targetTypeName = string.Empty;
            if (_semanticModel.GetOperation(node) is not IConversionOperation { OperatorMethod: null, Operand.Type: { TypeKind: TypeKind.Pointer }, Type: { } targetType })
                return false;

            var targetName = NumericFacts.GetHelperTypeName(targetType);
            if (targetName == null || !NumericFacts.HasUncheckedConversionHelper(_semanticModel.Compilation, SR.USIZE_TYPE_NAME, SR.PTR_TYPE_NAME) || (targetName != SR.USIZE_TYPE_NAME && !NumericFacts.HasUncheckedConversionHelper(_semanticModel.Compilation, targetName, SR.USIZE_TYPE_NAME)))
                return false;

            targetTypeName = targetName;
            return true;
        }

        /// <summary>
        ///     Gets the two wrapper types of an implicit conversion between numbers.
        /// </summary>
        /// <param name="expression">The expression to classify.</param>
        /// <param name="targetTypeName">The name of the wrapper type that the expression is converted to.</param>
        /// <param name="sourceTypeName">The name of the wrapper type of the expression itself.</param>
        /// <returns>
        ///     <see langword="true" /> when the expression is not a cast operand and has a non-identity
        ///     implicit conversion between distinct mapped types; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     The expression is described by its own type and by the type it is converted to, because a conversion
        ///     of an expression that is not a numeric conversion in the language sense is still a numeric conversion
        ///     of the analyzed library. A cast operand is excluded, since the cast is rewritten on its own.
        ///     An implicit widening conversion is included even when it cannot overflow. A constant expression is
        ///     included, because a folded conversion is still a numeric conversion that the library writes
        ///     explicitly; the caller decides whether it can use a suffix or has to stay constant.
        /// </remarks>
        private bool TryGetImplicitNumericConversion(ExpressionSyntax expression, out string targetTypeName, out string sourceTypeName)
        {
            targetTypeName = string.Empty;
            sourceTypeName = string.Empty;
            if (expression.Parent is CastExpressionSyntax cast && cast.Expression == expression)
                return false;

            var typeInfo = _semanticModel.GetTypeInfo(expression);
            var conversion = _semanticModel.GetConversion(expression);
            var targetName = NumericFacts.GetHelperTypeName(typeInfo.ConvertedType);
            var sourceName = NumericFacts.GetHelperTypeName(typeInfo.Type);
            if (sourceName == null || targetName == null || sourceName == targetName || !conversion.IsImplicit || conversion.IsIdentity)
                return false;

            targetTypeName = targetName;
            sourceTypeName = sourceName;
            return true;
        }

        /// <summary>
        ///     Determines whether the node is inside the body of a wrapping helper or a wrapper conversion.
        /// </summary>
        /// <param name="node">The node whose enclosing method is inspected.</param>
        /// <returns>
        ///     <see langword="true" /> when the node is part of a helper body; otherwise, <see langword="false" />.
        /// </returns>
        private bool IsWrappingHelper(SyntaxNode node) => node.FirstAncestorOrSelf<MethodDeclarationSyntax>() is { } method && HelperFacts.IsWrappingHelper(_semanticModel.GetDeclaredSymbol(method));

        /// <summary>
        ///     Determines whether the operand can be converted to the target wrapper type.
        /// </summary>
        /// <param name="targetTypeName">The name of the wrapper type that the operand has to be converted to.</param>
        /// <param name="sourceTypeName">The name of the wrapper type of the operand, which may be unknown.</param>
        /// <returns>
        ///     <see langword="true" /> when the operand needs no conversion
        ///     or the conversion exists; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     An operand without a wrapper type, or one that already has the target type, needs
        ///     no conversion. A conversion that would need a missing helper makes the caller
        ///     keep the original expression instead of emitting a call that does not compile.
        /// </remarks>
        private bool CanConvert(string targetTypeName, string? sourceTypeName) => sourceTypeName == null || sourceTypeName == targetTypeName || NumericFacts.HasUncheckedConversionHelper(_semanticModel.Compilation, targetTypeName, sourceTypeName);

        /// <summary>
        ///     Wraps the expression in the conversion helper of the target wrapper type when its type differs.
        /// </summary>
        /// <param name="expression">The expression to convert.</param>
        /// <param name="targetTypeName">
        ///     The name of the wrapper type that the expression has to be converted to.
        /// </param>
        /// <param name="sourceTypeName">The name of the wrapper type of the expression, which may be unknown.</param>
        /// <returns>The converted expression, or the original expression when no conversion is required.</returns>
        /// <remarks>
        ///     An operand that the visitor already converted is returned unchanged. The
        ///     visitor rewrites an implicit conversion of the operand before it is passed
        ///     here, so a second conversion call would nest the same helper inside itself.
        /// </remarks>
        private static ExpressionSyntax ConvertOperand(ExpressionSyntax expression, string targetTypeName, string? sourceTypeName) => sourceTypeName == null || sourceTypeName == targetTypeName || IsSameConversionCall(expression, targetTypeName, sourceTypeName) ? expression : CreateFromUncheckedCall(expression, targetTypeName, sourceTypeName);

        /// <summary>
        ///     Determines whether the expression is already the conversion call of the target wrapper type.
        /// </summary>
        /// <param name="expression">The expression to inspect.</param>
        /// <param name="targetTypeName">
        ///     The name of the wrapper type that the expression has to be converted to.
        /// </param>
        /// <param name="sourceTypeName">The name of the wrapper type of the expression.</param>
        /// <returns>
        ///     <see langword="true" /> when the expression is the matching
        ///     conversion call; otherwise, <see langword="false" />.
        /// </returns>
        private static bool IsSameConversionCall(ExpressionSyntax expression, string targetTypeName, string sourceTypeName) => expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax receiver, Name: IdentifierNameSyntax name } } && receiver.Identifier.Text == targetTypeName && name.Identifier.Text == "From" + sourceTypeName + "Unchecked";

        /// <summary>
        ///     Builds a simple assignment whose equals token is surrounded by single spaces.
        /// </summary>
        /// <param name="left">The assignment target.</param>
        /// <param name="value">The value assigned to the target.</param>
        /// <returns>The created assignment expression.</returns>
        /// <remarks>
        ///     The operands are stripped of trivia, because the same location is often written twice and a receiver
        ///     copy would otherwise repeat the indentation of the original expression. The caller attaches the trivia
        ///     of the replaced node afterwards, so the comments and the layout around the assignment are preserved.
        /// </remarks>
        private static AssignmentExpressionSyntax CreateAssignment(ExpressionSyntax left, ExpressionSyntax value) => SyntaxFactory.AssignmentExpression(SyntaxKind.SimpleAssignmentExpression, left.WithoutTrivia(), SyntaxFactory.Token(SyntaxKind.EqualsToken).WithLeadingTrivia(SyntaxFactory.Space).WithTrailingTrivia(SyntaxFactory.Space), value.WithoutTrivia());

        /// <summary>
        ///     Builds a call of the named helper on the receiver.
        /// </summary>
        /// <param name="receiver">The expression that the helper is called on.</param>
        /// <param name="methodName">The name of the helper.</param>
        /// <param name="argument">
        ///     The single argument of the helper, or <see langword="null" /> for a parameterless helper.
        /// </param>
        /// <returns>The created invocation.</returns>
        /// <remarks>
        ///     The receiver is parenthesized unless it is a primary expression,
        ///     because the helper is accessed through a member access.
        /// </remarks>
        private static InvocationExpressionSyntax CreateCall(ExpressionSyntax receiver, string methodName, ExpressionSyntax? argument = null)
        {
            var receiverExpression = IsPrimaryExpression(receiver) ? receiver.WithoutTrivia() : SyntaxFactory.ParenthesizedExpression(receiver.WithoutTrivia());
            var memberAccess = SyntaxFactory.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, receiverExpression, SyntaxFactory.IdentifierName(methodName));
            var arguments = argument == null ? SyntaxFactory.ArgumentList() : SyntaxFactory.ArgumentList(SyntaxFactory.SingletonSeparatedList(SyntaxFactory.Argument(argument)));
            return SyntaxFactory.InvocationExpression(memberAccess, arguments).WithAdditionalAnnotations(GeneratedCall).WithLeadingTrivia(receiver.GetLeadingTrivia());
        }

        /// <summary>
        ///     Builds a call of the conversion helper of the target wrapper type.
        /// </summary>
        /// <param name="value">The value to convert.</param>
        /// <param name="targetTypeName">The name of the wrapper type that receives the value.</param>
        /// <param name="sourceTypeName">The name of the wrapper type that the value converts from.</param>
        /// <returns>The conversion call, or the original value when no conversion is needed.</returns>
        /// <remarks>
        ///     The caller has to verify that the helper exists, because no validation is done here. The conversion is
        ///     skipped entirely when the source and the target type are the same, so a redundant call is never emitted.
        /// </remarks>
        private static ExpressionSyntax CreateFromUncheckedCall(ExpressionSyntax value, string targetTypeName, string sourceTypeName)
        {
            if (targetTypeName == sourceTypeName)
                return value;

            var method = SyntaxFactory.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, SyntaxFactory.IdentifierName(targetTypeName), SyntaxFactory.IdentifierName("From" + sourceTypeName + "Unchecked"));
            return SyntaxFactory.InvocationExpression(method, SyntaxFactory.ArgumentList(SyntaxFactory.SingletonSeparatedList(SyntaxFactory.Argument(value.WithoutTrivia())))).WithAdditionalAnnotations(GeneratedCall).WithLeadingTrivia(value.GetLeadingTrivia());
        }

        /// <summary>
        ///     Builds a call of <c>Usize.FromPtrUnchecked</c>.
        /// </summary>
        /// <param name="value">The pointer value to convert.</param>
        /// <returns>The conversion call.</returns>
        private static InvocationExpressionSyntax CreateFromPtrUncheckedCall(ExpressionSyntax value) => SyntaxFactory.InvocationExpression(SyntaxFactory.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, SyntaxFactory.IdentifierName(SR.USIZE_TYPE_NAME), SyntaxFactory.IdentifierName("FromPtrUnchecked")), SyntaxFactory.ArgumentList(SyntaxFactory.SingletonSeparatedList(SyntaxFactory.Argument(value.WithoutTrivia())))).WithAdditionalAnnotations(GeneratedCall).WithLeadingTrivia(value.GetLeadingTrivia());

        /// <summary>
        ///     Gets the keyword type syntax of an integral type.
        /// </summary>
        /// <param name="type">The type to write.</param>
        /// <returns>The type syntax of the type.</returns>
        private static TypeSyntax GetTypeSyntax(ITypeSymbol type) => SyntaxFactory.ParseTypeName(type.SpecialType switch
        {
            SpecialType.System_SByte => "sbyte",
            SpecialType.System_Byte => "byte",
            SpecialType.System_Int16 => "short",
            SpecialType.System_UInt16 => "ushort",
            SpecialType.System_Int32 => "int",
            SpecialType.System_UInt32 => "uint",
            SpecialType.System_Int64 => "long",
            SpecialType.System_UInt64 => "ulong",
            SpecialType.System_IntPtr => "nint",
            SpecialType.System_UIntPtr => "nuint",
            _ => type.ToDisplayString()
        });

        /// <summary>
        ///     Determines whether the expression can be the receiver of a member access without parentheses.
        /// </summary>
        /// <param name="expression">The expression to classify.</param>
        /// <returns>
        ///     <see langword="true" /> when the expression is primary; otherwise, <see langword="false" />.
        /// </returns>
        private static bool IsPrimaryExpression(ExpressionSyntax expression) => expression.Kind() is SyntaxKind.IdentifierName or SyntaxKind.GenericName or SyntaxKind.SimpleMemberAccessExpression or SyntaxKind.InvocationExpression or SyntaxKind.ElementAccessExpression or SyntaxKind.ParenthesizedExpression or SyntaxKind.StringLiteralExpression or SyntaxKind.CharacterLiteralExpression or SyntaxKind.NumericLiteralExpression or SyntaxKind.TrueLiteralExpression or SyntaxKind.FalseLiteralExpression or SyntaxKind.NullLiteralExpression or SyntaxKind.ThisExpression or SyntaxKind.BaseExpression or SyntaxKind.ObjectCreationExpression or SyntaxKind.ImplicitObjectCreationExpression or SyntaxKind.DefaultExpression or SyntaxKind.TypeOfExpression;
    }
}