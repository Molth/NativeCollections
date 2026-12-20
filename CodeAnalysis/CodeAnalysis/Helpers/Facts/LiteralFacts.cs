using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Provides the literal suffixes and the constant conversion rewrites that the numeric
    ///     analyzers and code fixes share.
    /// </summary>
    /// <remarks>
    ///     A constant conversion helper is only needed because the method call states the target type explicitly.
    ///     When the produced value is a compile-time constant that the C# literal syntax can write directly,
    ///     the literal suffix states the same type without a call, so the analyzer reports the helper and the
    ///     code fix replaces it with the suffixed literal.
    /// </remarks>
    internal static class LiteralFacts
    {
        /// <summary>
        ///     Gets the literal suffix of the wrapper type or of the C# keyword type.
        /// </summary>
        /// <param name="typeName">The simple name of the wrapper type or the keyword of the C# type.</param>
        /// <returns>The suffix that writes a literal of the type, or <see langword="null" /> when it has none.</returns>
        /// <remarks>
        ///     The mapping covers exactly the types whose underlying type has a literal suffix.
        ///     The small integral types and the native-sized types have no suffix of their own, so they are
        ///     rejected instead of being written with a suffix that would change their type.
        /// </remarks>
        public static string? GetLiteralSuffix(string? typeName) => typeName switch
        {
            "uint" or "U32" => "U",
            "long" or "I64" => "L",
            "ulong" or "U64" => "UL",
            "float" or "F32" => "F",
            "double" or "F64" => "D",
            "decimal" => "M",
            _ => null
        };

        /// <summary>
        ///     Gets the literal suffix of the type that the semantic model resolves.
        /// </summary>
        /// <param name="type">The special type of the declaration.</param>
        /// <returns>The suffix that writes a literal of the type, or <see langword="null" /> when it has none.</returns>
        /// <remarks>
        ///     The overload resolves a declaration whose type is written as an alias or as a qualified name,
        ///     which the name based mapping cannot classify.
        /// </remarks>
        public static string? GetLiteralSuffix(SpecialType type) => type switch
        {
            SpecialType.System_UInt32 => "U",
            SpecialType.System_Int64 => "L",
            SpecialType.System_UInt64 => "UL",
            SpecialType.System_Single => "F",
            SpecialType.System_Double => "D",
            SpecialType.System_Decimal => "M",
            _ => null
        };

        /// <summary>
        ///     Appends a literal suffix to a numeric literal or to the shifted literal of a constant expression.
        /// </summary>
        /// <param name="value">The expression to rewrite.</param>
        /// <param name="suffix">The suffix of the target type.</param>
        /// <param name="result">The rewritten expression with the suffixed literal.</param>
        /// <returns>
        ///     <see langword="true" /> when the suffix was appended; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     A literal that already carries an unsigned or long suffix is not modified, because the suffix of
        ///     the target type would change the value instead of the type. A floating-point or decimal suffix
        ///     is only recognized when the literal has a decimal spelling, because the hexadecimal digits
        ///     <c>A</c> to <c>F</c> would otherwise hide the suffix that is still missing.
        /// </remarks>
        public static bool TryAppendLiteralSuffix(ExpressionSyntax value, string suffix, out ExpressionSyntax result)
        {
            var shifts = new Stack<BinaryExpressionSyntax>();
            while (true)
            {
                if (value is BinaryExpressionSyntax binary && binary.IsKind(SyntaxKind.LeftShiftExpression))
                {
                    shifts.Push(binary);
                    value = binary.Left;
                    continue;
                }

                if (value is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.NumericLiteralExpression))
                {
                    var text = literal.Token.Text;
                    if (HasLiteralSuffix(text) || (suffix is "D" or "F" or "M" && IsPrefixed(text)))
                        break;

                    if (shifts.Count > 0)
                    {
                        if (literal.Token.Value is not int number || suffix is not ("L" or "U" or "UL"))
                            break;

                        foreach (var shift in shifts)
                        {
                            if (shift.Right is not LiteralExpressionSyntax { Token.Value: int bits } || bits >= 32 || number > int.MaxValue >> bits)
                            {
                                result = null!;
                                return false;
                            }

                            number <<= bits;
                        }
                    }

                    if (SyntaxFactory.ParseExpression(text + suffix) is not LiteralExpressionSyntax { ContainsDiagnostics: false } parsed)
                        break;

                    result = parsed.WithTriviaFrom(literal);
                    while (shifts.Count > 0)
                        result = shifts.Pop().WithLeft(result);

                    return true;
                }

                break;
            }

            result = null!;
            return false;
        }

        /// <summary>
        ///     Determines whether the text of a numeric literal already carries a type suffix.
        /// </summary>
        /// <param name="text">The text of the literal.</param>
        /// <returns>
        ///     <see langword="true" /> when the literal carries a suffix; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     The unsigned and long suffixes cannot be spelled by a digit of a prefixed literal, so they are
        ///     recognized in every spelling. D and F are hexadecimal digits, whereas M is not a digit.
        ///     Floating-point and decimal suffixes are only valid in a literal without a radix prefix.
        /// </remarks>
        public static bool HasLiteralSuffix(string text)
        {
            if (text.Length == 0)
                return false;

            var last = text[text.Length - 1];
            if ("uUlL".IndexOf(last) >= 0)
                return true;

            return !IsPrefixed(text) && "fFdDmM".IndexOf(last) >= 0;
        }

        /// <summary>
        ///     Determines whether the literal has a hexadecimal or binary prefix.
        /// </summary>
        /// <param name="text">The text of the literal.</param>
        /// <returns><see langword="true" /> for a radix prefix; otherwise, <see langword="false" />.</returns>
        private static bool IsPrefixed(string text) => text.Length > 1 && I32.FromCharUnchecked(text[0]) == I32.FromCharUnchecked('0') && (I32.FromCharUnchecked(text[1]) == I32.FromCharUnchecked('x') || I32.FromCharUnchecked(text[1]) == I32.FromCharUnchecked('X') || I32.FromCharUnchecked(text[1]) == I32.FromCharUnchecked('b') || I32.FromCharUnchecked(text[1]) == I32.FromCharUnchecked('B'));

        /// <summary>
        ///     Rewrites a constant expression using the literal suffix of the target wrapper type.
        /// </summary>
        /// <param name="value">The constant expression to rewrite.</param>
        /// <param name="targetTypeName">The name of the wrapper type that the expression converts to.</param>
        /// <param name="result">The constant conversion that replaces the expression.</param>
        /// <returns>
        ///     <see langword="true" /> when a suffixed literal was written; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     A helper call is not a compile-time constant, so a constant can only be made explicit by
        ///     the literal suffix of its target type. A type without a suffix is left to the caller, which
        ///     keeps it as written in a constant position and uses a helper anywhere else.
        /// </remarks>
        public static bool TryCreateConstantConversion(ExpressionSyntax value, string targetTypeName, out ExpressionSyntax result)
        {
            result = null!;
            var suffix = GetLiteralSuffix(targetTypeName);
            return suffix != null && TryAppendLiteralSuffix(value, suffix, out result);
        }

        /// <summary>
        ///     Determines whether the invocation is a constant conversion helper that a suffixed literal can replace.
        /// </summary>
        /// <param name="invocation">The invocation to classify.</param>
        /// <param name="semanticModel">The semantic model used to resolve the invoked method.</param>
        /// <param name="replacement">The literal that replaces the invocation.</param>
        /// <param name="edits">The earlier replacements in this pass, or <see langword="null" /> for a single invocation.</param>
        /// <returns>
        ///     <see langword="true" /> when the invocation can be replaced; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     The invocation has to be a <c>FromI32Unchecked</c> method of one of the wrapper types of the
        ///     analyzed library, because the same method name in another type keeps the helper call. Only a
        ///     numeric literal argument is rewritten: a variable, a constant field and a folded expression
        ///     cannot state their type with a suffix without changing the written value or its type.
        /// </remarks>
        public static bool TryGetReplacement(InvocationExpressionSyntax invocation, SemanticModel semanticModel, out ExpressionSyntax replacement, Dictionary<InvocationExpressionSyntax, ExpressionSyntax>? edits = null)
        {
            replacement = null!;
            if (invocation.ArgumentList.Arguments.Count != 1 || invocation.ArgumentList.Arguments[0].Expression is not LiteralExpressionSyntax { Token.Value: int } literal)
                return false;

            if (semanticModel.GetSymbolInfo(invocation).Symbol is not IMethodSymbol { Name: "FromI32Unchecked" } method || !method.ContainingType.IsStatic || !HelperFacts.IsNumericConversion(method) || method.ContainingType.ContainingNamespace.ToDisplayString() != SR.NATIVE_COLLECTIONS_NAMESPACE || !SymbolEqualityComparer.Default.Equals(method.ContainingType, NumericFacts.GetHelperType(semanticModel.Compilation, method.ContainingType.Name)))
                return false;

            var suffix = GetLiteralSuffix(method.ReturnType.SpecialType);
            if (suffix == null || !TryAppendLiteralSuffix(literal, suffix, out replacement) || IsValueDiscarded(invocation, semanticModel))
                return false;

            foreach (var ancestor in invocation.AncestorsAndSelf())
            {
                if (IsCaptured(ancestor, semanticModel))
                    return false;
            }

            return CanReplace(invocation, replacement, semanticModel, edits);
        }

        /// <summary>
        ///     Checks the proposed literal in the context that supplies its target type and overloads.
        /// </summary>
        /// <param name="original">The expression to replace.</param>
        /// <param name="literal">The proposed literal.</param>
        /// <param name="model">The semantic model of the original expression.</param>
        /// <param name="edits">Earlier replacements in the same pass.</param>
        /// <returns>Whether the literal preserves the enclosing bindings and constant arithmetic.</returns>
        public static bool CanReplace(ExpressionSyntax original, ExpressionSyntax literal, SemanticModel model, Dictionary<InvocationExpressionSyntax, ExpressionSyntax>? edits = null)
        {
            if (original.Parent is ArrowExpressionClauseSyntax or EqualsValueClauseSyntax && !model.GetConversion(original).IsUserDefined)
                return true;

            var scope = original.Ancestors().OfType<AnonymousFunctionExpressionSyntax>().LastOrDefault() ?? original;
            if (scope == original && original.Parent is ReturnStatementSyntax && !model.GetConversion(original).IsUserDefined)
                return true;

            var context = scope.Ancestors().FirstOrDefault(static node => node is StatementSyntax or ArrowExpressionClauseSyntax or ConstructorInitializerSyntax or PrimaryConstructorBaseTypeSyntax or EqualsValueClauseSyntax { Parent: PropertyDeclarationSyntax or VariableDeclaratorSyntax { Parent.Parent: BaseFieldDeclarationSyntax } });
            if (context == null)
                return false;

            var marker = new SyntaxAnnotation();
            var replacement = literal.WithAdditionalAnnotations(marker);
            var changed = edits is not { Count: > 0 }
                ? context.ReplaceNode(original, replacement)
                : context.ReplaceNodes(context.DescendantNodes().OfType<InvocationExpressionSyntax>().Where(node => node == original || (node.SpanStart < original.SpanStart && edits.ContainsKey(node))), (node, _) => node == original ? replacement : edits[node]);

            var position = original.SpanStart;
            SemanticModel? speculative = null;
            var bound = changed switch
            {
                StatementSyntax statement => model.TryGetSpeculativeSemanticModel(position, statement, out speculative),
                ArrowExpressionClauseSyntax arrow => model.TryGetSpeculativeSemanticModel(position, arrow, out speculative),
                EqualsValueClauseSyntax initializer => model.TryGetSpeculativeSemanticModel(position, initializer, out speculative),
                ConstructorInitializerSyntax constructor => model.TryGetSpeculativeSemanticModel(position, constructor, out speculative),
                PrimaryConstructorBaseTypeSyntax primary => model.TryGetSpeculativeSemanticModel(position, primary, out speculative),
                _ => false
            };

            if (!bound || speculative == null || speculative.SyntaxTree.GetRoot().GetAnnotatedNodes(marker).FirstOrDefault() is not { } current)
                return false;

            for (SyntaxNode? previous = original; previous != null && current != null; previous = previous.Parent, current = current.Parent)
            {
                if (previous is ExpressionSyntax before && current is ExpressionSyntax after)
                {
                    var source = model.GetTypeInfo(before);
                    var result = speculative.GetTypeInfo(after);
                    if (!SymbolEqualityComparer.Default.Equals(source.Type, result.Type) || !SymbolEqualityComparer.Default.Equals(source.ConvertedType, result.ConvertedType))
                        return false;

                    if (!SymbolEqualityComparer.Default.Equals(source.Type, source.ConvertedType) && !SymbolEqualityComparer.Default.Equals(model.GetConversion(before).MethodSymbol, speculative.GetConversion(after).MethodSymbol))
                        return false;

                    if (ArithmeticFacts.IsDynamicOperand(before, model) && speculative.GetConstantValue(after).HasValue)
                        return false;

                    if (before.Parent is InitializerExpressionSyntax list && list.IsKind(SyntaxKind.CollectionInitializerExpression) && !SymbolEqualityComparer.Default.Equals(model.GetCollectionInitializerSymbolInfo(before).Symbol, speculative.GetCollectionInitializerSymbolInfo(after).Symbol))
                        return false;

                    if (before.Parent is ArrayRankSpecifierSyntax && speculative.GetConstantValue(after) is { HasValue: true, Value: sbyte and < 0 or short and < 0 or int and < 0 or long and < 0L })
                        return false;

                    if (previous != original && !CanFold(speculative, after))
                        return false;
                }

                if (previous != original && previous is InvocationExpressionSyntax or BaseObjectCreationExpressionSyntax or ElementAccessExpressionSyntax or ElementBindingExpressionSyntax or ConstructorInitializerSyntax or PrimaryConstructorBaseTypeSyntax or BinaryExpressionSyntax)
                {
                    if (!SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(previous).Symbol, speculative.GetSymbolInfo(current).Symbol))
                        return false;
                }

                if (previous is WhenClauseSyntax guard && current is WhenClauseSyntax changedGuard && speculative.GetConstantValue(changedGuard.Condition) is { Value: true } && MayHideCase(guard, model))
                    return false;

                if (previous is InterpolationSyntax interpolation && !SymbolEqualityComparer.Default.Equals(GetAppendCall(interpolation, model)?.TargetMethod, GetAppendCall((InterpolationSyntax)current, speculative)?.TargetMethod))
                    return false;

                if (previous is ExpressionElementSyntax element && !SymbolEqualityComparer.Default.Equals(GetCollectionAdd(element, model), GetCollectionAdd(element, model, ((ExpressionElementSyntax)current).Expression)))
                    return false;

                if (previous == context)
                    return true;
            }

            return false;
        }

        /// <summary>
        ///     Checks whether making a guard unconditional could subsume a later switch case.
        /// </summary>
        /// <param name="guard">The original guard.</param>
        /// <param name="model">The semantic model of the switch.</param>
        /// <returns><see langword="true" /> when a later case may become unreachable; otherwise, <see langword="false" />.</returns>
        private static bool MayHideCase(WhenClauseSyntax guard, SemanticModel model)
        {
            var pattern = guard.Parent switch
            {
                CasePatternSwitchLabelSyntax label => label.Pattern,
                SwitchExpressionArmSyntax arm => arm.Pattern,
                _ => null
            };
            if (pattern == null)
                return false;

            var first = model.GetOperation(pattern) as IConstantPatternOperation;
            var hasOtherValues = first?.InputType?.SpecialType is SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Int64 or SpecialType.System_UInt64 or SpecialType.System_String;

            if (guard.Parent is CasePatternSwitchLabelSyntax { Parent.Parent: SwitchStatementSyntax statement })
            {
                foreach (var section in statement.Sections)
                {
                    foreach (var label in section.Labels)
                    {
                        if ((label is CaseSwitchLabelSyntax single && MayHide(single.Value, null)) || (label is CasePatternSwitchLabelSyntax other && MayHide(other.Pattern, other.WhenClause)))
                            return true;
                    }
                }
            }
            else if (guard.Parent is SwitchExpressionArmSyntax { Parent: SwitchExpressionSyntax expression })
            {
                foreach (var arm in expression.Arms)
                {
                    if (MayHide(arm.Pattern, arm.WhenClause))
                        return true;
                }
            }

            return false;

            bool MayHide(SyntaxNode other, WhenClauseSyntax? filter)
            {
                if (other == pattern)
                    return false;

                var earlier = other.SpanStart < pattern.SpanStart;
                var conditional = filter != null && model.GetConstantValue(filter.Condition).Value is not true;
                if (earlier && conditional)
                    return false;

                if (first is not { Value.ConstantValue: { HasValue: true } value })
                    return !earlier;

                var operation = model.GetOperation(other);
                if (operation is IConstantPatternOperation constant)
                    operation = constant.Value;

                if (operation is { ConstantValue: { HasValue: true } next })
                    return !earlier && (value.Value?.GetType() != next.Value?.GetType() || Equals(value.Value, next.Value));

                var available = hasOtherValues;
                if (!conditional)
                    hasOtherValues = false;

                if (earlier)
                    return false;

                return !available || (other is not (DiscardPatternSyntax or VarPatternSyntax) && !(operation is IDeclarationPatternOperation declaration && SymbolEqualityComparer.Default.Equals(declaration.MatchedType, declaration.InputType)) && !(operation is ITypePatternOperation type && SymbolEqualityComparer.Default.Equals(type.MatchedType, type.InputType)));
            }
        }

        /// <summary>
        ///     Checks whether the changed operation can fold without overflow or division by zero.
        /// </summary>
        /// <param name="model">The model of the proposed replacement.</param>
        /// <param name="expression">The enclosing expression to check.</param>
        /// <returns><see langword="true" /> when folding is valid; otherwise, <see langword="false" />.</returns>
        private static bool CanFold(SemanticModel model, ExpressionSyntax expression)
        {
            if (expression is BinaryExpressionSyntax binary && model.GetConstantValue(binary.Right).HasValue && (model.GetConstantValue(binary.Left).HasValue || binary.IsKind(SyntaxKind.DivideExpression) || binary.IsKind(SyntaxKind.ModuloExpression)) && (NumericFacts.IsIntegral(model.GetTypeInfo(binary).Type) || model.GetTypeInfo(binary).Type is { SpecialType: SpecialType.System_Decimal } or { TypeKind: TypeKind.Enum }) && !model.GetConstantValue(binary).HasValue)
            {
                if (model.GetConstantValue(binary.Left).HasValue || model.GetConstantValue(binary.Right).Value is 0 or 0L or 0U or 0UL or 0M)
                    return false;
            }

            if (expression is PrefixUnaryExpressionSyntax prefix && prefix.IsKind(SyntaxKind.UnaryMinusExpression) && NumericFacts.IsIntegral(model.GetTypeInfo(prefix).Type) && model.GetConstantValue(prefix.Operand).HasValue && !model.GetConstantValue(prefix).HasValue)
                return false;

            if (expression is CastExpressionSyntax cast && model.GetConstantValue(cast.Expression) is { HasValue: true } operand)
            {
                var type = model.GetTypeInfo(cast).Type;
                var target = type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable ? nullable.TypeArguments[0] : type;
                var numeric = (target as INamedTypeSymbol)?.EnumUnderlyingType ?? target;
                if (NumericFacts.IsIntegral(numeric) || numeric?.SpecialType == SpecialType.System_Decimal)
                {
                    if (NumericFacts.IsOutOfRangeFloat(operand.Value, numeric))
                        return false;

                    if (!model.GetConstantValue(cast).HasValue && (model.GetOperation(cast) is not IConversionOperation { Conversion.IsNullable: true, Operand: { ConstantValue.HasValue: true } converted } || !SymbolEqualityComparer.Default.Equals(converted.Type, target)))
                        return false;
                }
            }

            return true;
        }

        /// <summary>
        ///     Determines whether an expression has to remain a statement expression.
        /// </summary>
        /// <param name="node">The expression to inspect.</param>
        /// <param name="model">The semantic model of the expression.</param>
        /// <returns><see langword="true" /> when the result is discarded; otherwise, <see langword="false" />.</returns>
        public static bool IsValueDiscarded(SyntaxNode node, SemanticModel model) => node.Parent switch
        {
            ExpressionStatementSyntax => true,
            ForStatementSyntax loop => loop.Condition != node,
            ArrowExpressionClauseSyntax arrow => model.GetDeclaredSymbol(arrow.Parent!) is IMethodSymbol { ReturnsVoid: true } || model.GetOperation(node)?.Parent is IExpressionStatementOperation,
            LambdaExpressionSyntax lambda => model.GetOperation(lambda) is IAnonymousFunctionOperation { Symbol.ReturnsVoid: true } || model.GetOperation(node)?.Parent is IExpressionStatementOperation,
            _ => false
        };

        /// <summary>
        ///     Determines whether the conversion target is an expression tree.
        /// </summary>
        /// <param name="type">The target type.</param>
        /// <returns><see langword="true" /> for an expression tree; otherwise, <see langword="false" />.</returns>
        public static bool IsExpressionTree(ITypeSymbol? type) => type is INamedTypeSymbol { Name: "Expression", Arity: 1 } && type.ContainingNamespace.ToDisplayString() == "System.Linq.Expressions";

        /// <summary>
        ///     Determines whether the expression is captured as source text or an expression tree.
        /// </summary>
        /// <param name="node">The expression, argument or lambda to inspect.</param>
        /// <param name="model">The semantic model of the original document.</param>
        /// <returns><see langword="true" /> when the source representation is observable; otherwise, <see langword="false" />.</returns>
        public static bool IsCaptured(SyntaxNode node, SemanticModel model)
        {
            if (node is LambdaExpressionSyntax lambda && IsExpressionTree(model.GetTypeInfo(lambda).ConvertedType))
                return true;

            if (node.Parent is SelectOrGroupClauseSyntax or QueryClauseSyntax or OrderingSyntax && node.FirstAncestorOrSelf<QueryExpressionSyntax>() is { } query && model.GetOperation(query) is { } translated)
            {
                foreach (var item in translated.Descendants())
                {
                    if (item is IConversionOperation { Operand: IAnonymousFunctionOperation function } && function.Syntax.Span.Contains(node.Span) && IsExpressionTree(item.Type))
                        return true;
                }
            }

            if (node is InterpolationSyntax interpolation && GetAppendCall(interpolation, model) is { } append && CapturesArgument(append, interpolation.Expression))
                return true;

            if (node is ExpressionElementSyntax element && GetCollectionAdd(element, model) is { Parameters.Length: > 1 } method)
            {
                foreach (var parameter in method.Parameters)
                {
                    if (parameter.Ordinal != 0 && CapturesParameter(parameter, method.Parameters[0]))
                        return true;
                }
            }

            if (node is ExpressionSyntax && node.Parent is InitializerExpressionSyntax initializer)
            {
                if (initializer.IsKind(SyntaxKind.ComplexElementInitializerExpression) && initializer.Parent is InitializerExpressionSyntax outer)
                    initializer = outer;

                if (initializer.IsKind(SyntaxKind.CollectionInitializerExpression) && model.GetOperation(initializer) is IObjectOrCollectionInitializerOperation collection)
                {
                    foreach (var item in collection.Initializers)
                    {
                        if (item is IInvocationOperation { IsImplicit: true } add && add.Syntax.Span.Contains(node.Span) && CapturesArgument(add, node))
                            return true;
                    }
                }
            }

            if (node.Parent is ConditionalAccessExpressionSyntax access && access.Expression == node && model.GetOperation(access) is IConditionalAccessOperation conditional)
            {
                foreach (var item in conditional.WhenNotNull.DescendantsAndSelf())
                {
                    if (item is IInvocationOperation && CapturesArgument(item, node))
                        return true;
                }
            }

            var call = node switch
            {
                ArgumentSyntax argument => argument.Parent?.Parent,
                MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax invocation } => invocation,
                _ => null
            };
            return call != null && model.GetOperation(call) is { } operation && CapturesArgument(operation, node);
        }

        /// <summary>
        ///     Checks whether an omitted argument captures the text of the supplied argument.
        /// </summary>
        /// <param name="operation">The bound call.</param>
        /// <param name="node">The argument or receiver.</param>
        /// <returns><see langword="true" /> when the call captures the text; otherwise, <see langword="false" />.</returns>
        private static bool CapturesArgument(IOperation operation, SyntaxNode node)
        {
            var parameter = operation.ChildOperations.OfType<IArgumentOperation>().FirstOrDefault(item => item.ArgumentKind != ArgumentKind.DefaultValue && node.Span.Contains(item.Syntax.Span))?.Parameter;
            if (parameter == null)
                return false;

            foreach (var sibling in operation.ChildOperations)
            {
                if (sibling is not IArgumentOperation { ArgumentKind: ArgumentKind.DefaultValue, Parameter: { } omitted })
                    continue;

                if (CapturesParameter(omitted, parameter))
                    return true;
            }

            return false;
        }

        /// <summary>
        ///     Checks whether an omitted parameter captures the supplied parameter's argument.
        /// </summary>
        /// <param name="omitted">The parameter with a default value.</param>
        /// <param name="supplied">The parameter supplied by the caller.</param>
        /// <returns>Whether the caller's expression is passed as text.</returns>
        private static bool CapturesParameter(IParameterSymbol omitted, IParameterSymbol supplied)
        {
            foreach (var attribute in omitted.GetAttributes())
            {
                if (attribute.AttributeClass?.ToDisplayString() == "System.Runtime.CompilerServices.CallerArgumentExpressionAttribute" && attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is string name && name == supplied.Name)
                    return true;
            }

            return false;
        }

        /// <summary>
        ///     Gets the implicit handler invocation for an interpolation.
        /// </summary>
        /// <param name="interpolation">The interpolation to inspect.</param>
        /// <param name="model">The semantic model of the interpolated string.</param>
        /// <returns>The append call, or <see langword="null" /> for an ordinary interpolation.</returns>
        private static IInvocationOperation? GetAppendCall(InterpolationSyntax interpolation, SemanticModel model)
        {
            if (interpolation.Parent is InterpolatedStringExpressionSyntax text && model.GetOperation(text) is IInterpolatedStringOperation operation)
            {
                foreach (var part in operation.Parts)
                {
                    if (part.Syntax == interpolation && part is IInterpolatedStringAppendOperation { AppendCall: IInvocationOperation call })
                        return call;
                }
            }

            return null;
        }

        /// <summary>
        ///     Binds the implicit <c>Add</c> call for a collection expression element.
        /// </summary>
        /// <param name="element">The element that provides the argument.</param>
        /// <param name="model">The model of the collection expression.</param>
        /// <param name="replacement">The proposed element value, if any.</param>
        /// <returns>The selected <c>Add</c> method, or <see langword="null" /> when no call binds.</returns>
        public static IMethodSymbol? GetCollectionAdd(CollectionElementSyntax element, SemanticModel model, ExpressionSyntax? replacement = null)
        {
            if (element.Parent is not CollectionExpressionSyntax collection || model.GetOperation(collection) is not ICollectionExpressionOperation { ConstructMethod.MethodKind: MethodKind.Constructor, Type: { } type })
                return null;

            replacement ??= (element as ExpressionElementSyntax)?.Expression;
            if (replacement == null)
                return null;

            var receiver = SyntaxFactory.DefaultExpression(SyntaxFactory.ParseTypeName(type.ToMinimalDisplayString(model, element.SpanStart)));
            var member = SyntaxFactory.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, receiver, SyntaxFactory.IdentifierName("Add"));
            var invocation = SyntaxFactory.InvocationExpression(member, SyntaxFactory.ArgumentList(SyntaxFactory.SingletonSeparatedList(SyntaxFactory.Argument(replacement))));
            return model.GetSpeculativeSymbolInfo(element.SpanStart, invocation, SpeculativeBindingOption.BindAsExpression).Symbol as IMethodSymbol;
        }

        /// <summary>
        ///     Gets a replacement that can also be applied alongside other fixes in the document.
        /// </summary>
        /// <param name="invocation">The helper invocation to replace.</param>
        /// <param name="model">The semantic model of the original document.</param>
        /// <param name="replacement">The suffixed literal with the original comments.</param>
        /// <param name="edits">The earlier replacements in this pass, or <see langword="null" /> for a single invocation.</param>
        /// <returns><see langword="true" /> when the fix is applicable; otherwise, <see langword="false" />.</returns>
        public static bool TryGetFix(InvocationExpressionSyntax invocation, SemanticModel model, out ExpressionSyntax replacement, Dictionary<InvocationExpressionSyntax, ExpressionSyntax>? edits = null)
        {
            if (!TryGetReplacement(invocation, model, out replacement, edits) || invocation.ContainsDirectives)
                return false;

            SyntaxTriviaList interior = default;
            foreach (var trivia in invocation.DescendantTrivia(invocation.Span))
            {
                if (trivia.IsKind(SyntaxKind.MultiLineCommentTrivia) || trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) || trivia.IsKind(SyntaxKind.EndOfLineTrivia))
                    interior = interior.Add(trivia);
            }

            var leading = invocation.GetLeadingTrivia();
            var trailing = invocation.GetTrailingTrivia();
            if (interior.Count != 0)
            {
                var previous = invocation.GetFirstToken().GetPreviousToken();
                if ((previous.IsKind(SyntaxKind.SlashToken) && previous.Span.End == invocation.SpanStart) || invocation.AncestorsAndSelf().TakeWhile(node => node.SpanStart == invocation.SpanStart).Any(static node => node is ExpressionElementSyntax || (node.Parent is InitializerExpressionSyntax initializer && initializer.IsKind(SyntaxKind.CollectionInitializerExpression))))
                    trailing = interior.AddRange(trailing);
                else
                    leading = leading.AddRange(interior);
            }

            replacement = SeparateTokens(invocation, replacement.WithLeadingTrivia(leading).WithTrailingTrivia(trailing));
            if (edits != null)
                edits[invocation] = replacement;

            return true;
        }

        /// <summary>
        ///     Separates an identifier or literal from adjacent word tokens after a rewrite.
        /// </summary>
        /// <param name="original">The expression being replaced.</param>
        /// <param name="replacement">The replacement with its exterior trivia.</param>
        /// <returns>The replacement with required token separators.</returns>
        public static ExpressionSyntax SeparateTokens(ExpressionSyntax original, ExpressionSyntax replacement)
        {
            if (replacement.GetLeadingTrivia().FullSpan.Length == 0 && original.GetFirstToken().GetPreviousToken() is { Text.Length: > 0 } previous && previous.Span.End == original.SpanStart && SyntaxFacts.IsIdentifierPartCharacter(previous.Text.Last()) && SyntaxFacts.IsIdentifierPartCharacter(replacement.GetFirstToken().Text.FirstOrDefault()))
                replacement = replacement.WithLeadingTrivia(SyntaxFactory.Space);

            if (replacement.GetTrailingTrivia().FullSpan.Length == 0 && original.GetLastToken().GetNextToken() is { Text.Length: > 0 } next && next.SpanStart == original.Span.End && SyntaxFacts.IsIdentifierPartCharacter(next.Text[0]) && SyntaxFacts.IsIdentifierPartCharacter(replacement.GetLastToken().Text.LastOrDefault()))
                replacement = replacement.WithTrailingTrivia(SyntaxFactory.Space);

            return replacement;
        }
    }
}