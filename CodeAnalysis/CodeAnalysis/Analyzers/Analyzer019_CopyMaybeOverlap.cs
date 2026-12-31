using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Detects non-overlap byte-copy calls whose source and destination ranges may overlap.
    /// </summary>
    /// <remarks>
    ///     <c>UnsafeUtilities.Copy</c> does not provide the overlap contract of
    ///     <c>UnsafeUtilities.Move</c>. If the destination starts after the source inside the same allocation, the tail
    ///     of the source can be overwritten before it is read, which silently corrupts the copied data. An overlap must
    ///     be handled explicitly or by moving instead.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer019_CopyMaybeOverlap : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The prefix shared by the two rules of this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "019";

        /// <summary>
        ///     The title of <c>DESIGN019_1</c>.
        /// </summary>
        private static readonly LocalizableString Title001 = "Destination is higher than source";

        /// <summary>
        ///     The message of <c>DESIGN019_1</c>.
        /// </summary>
        private static readonly LocalizableString MessageFormat001 = "UnsafeUtilities.Copy with destination > source";

        /// <summary>
        ///     Flags a copy whose destination offset is provably greater than the source offset.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule001 = new(DIAGNOSTIC_ID + "_1", Title001, MessageFormat001, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     The title of <c>DESIGN019_2</c>.
        /// </summary>
        private static readonly LocalizableString Title002 = "Potential overlapping copy";

        /// <summary>
        ///     The message of <c>DESIGN019_2</c>.
        /// </summary>
        private static readonly LocalizableString MessageFormat002 = "UnsafeUtilities.Copy may overlap";

        /// <summary>
        ///     Flags a copy whose relative offset cannot be proven safe.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule002 = new(DIAGNOSTIC_ID + "_2", Title002, MessageFormat002, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Gets the two rules reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule001, Rule002];

        /// <summary>
        ///     Registers the invocation callback.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
        }

        /// <summary>
        ///     Compares the destination and source addresses of a supported non-overlap copy call.
        /// </summary>
        /// <param name="context">The syntax context of the invocation.</param>
        /// <remarks>
        ///     The comparison only applies when both arguments can be traced to the same base expression. Different
        ///     base expressions are not analyzed; this does not establish that their memory ranges are disjoint. A
        ///     constant count of zero is skipped. A proven greater destination is reported as an error unless an
        ///     intervening argument may change the base or an offset. The same address, a lower destination, and an
        ///     unprovable relation are reported as potential overlap because the copy contract forbids overlapping
        ///     ranges in either direction.
        /// </remarks>
        private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
        {
            var invocation = (InvocationExpressionSyntax)context.Node;
            if (invocation.ArgumentList.Arguments.Count < 2)
                return;

            if (context.SemanticModel.GetSymbolInfo(invocation).Symbol is not IMethodSymbol method || !IsSupportedCopy(method))
                return;

            if (HelperFacts.GetArgument(invocation, method, 0) is not { } target || HelperFacts.GetArgument(invocation, method, 1) is not { } origin || (HelperFacts.GetArgument(invocation, method, 2) is { } count && IsConstantZero(count.Expression, context.SemanticModel)))
                return;

            var destination = ExtractBaseAndOffset(target.Expression, context.SemanticModel);
            var source = ExtractBaseAndOffset(origin.Expression, context.SemanticModel);
            if (destination == null || source == null || !AreSameBase(destination.Value.Base, source.Value.Base, context.SemanticModel))
                return;

            var offsetComparison = CompareOffsets(destination.Value.Offset, source.Value.Offset, destination.Value.Unit, source.Value.Unit, context.SemanticModel);
            if (offsetComparison == 1 && !HasInterveningWrite(invocation, target, origin, context.SemanticModel))
                context.ReportDiagnostic(Diagnostic.Create(Rule001, invocation.GetLocation()));
            else
                context.ReportDiagnostic(Diagnostic.Create(Rule002, invocation.GetLocation()));
        }

        /// <summary>
        ///     Checks for writes between the two argument evaluations in source order.
        /// </summary>
        /// <param name="invocation">The copy invocation.</param>
        /// <param name="target">The destination argument.</param>
        /// <param name="origin">The source argument.</param>
        /// <param name="model">The semantic model of the invocation.</param>
        /// <returns>
        ///     <see langword="true" /> when an intervening argument writes to a symbol referenced by the
        ///     destination or its data flow cannot be determined; otherwise, <see langword="false" />.
        /// </returns>
        private static bool HasInterveningWrite(InvocationExpressionSyntax invocation, ArgumentSyntax target, ArgumentSyntax origin, SemanticModel model)
        {
            foreach (var argument in invocation.ArgumentList.Arguments)
            {
                if ((argument.SpanStart <= target.SpanStart || argument.SpanStart >= origin.SpanStart) && (argument.SpanStart <= origin.SpanStart || argument.SpanStart >= target.SpanStart))
                    continue;

                if (model.AnalyzeDataFlow(argument.Expression) is not { Succeeded: true } flow)
                    return true;

                if (model.GetOperation(invocation) is not IInvocationOperation call)
                    return true;

                IOperation? effects = null;
                foreach (var item in call.Arguments)
                {
                    if (item.ArgumentKind == ArgumentKind.Explicit && argument.Span.Contains(item.Syntax.Span))
                    {
                        effects = item.Value;
                        break;
                    }
                }

                if (effects == null)
                    return true;

                foreach (var node in target.Expression.DescendantNodesAndSelf())
                {
                    if (node is not IdentifierNameSyntax identifier || model.GetSymbolInfo(identifier).Symbol is not { } symbol)
                        continue;

                    if (flow.WrittenInside.Contains(symbol, SymbolEqualityComparer.Default))
                        return true;

                    if (symbol is not (ILocalSymbol or IParameterSymbol or IFieldSymbol))
                        continue;

                    var storage = Storage(symbol);
                    var captured = storage is IFieldSymbol || flow.Captured.Contains(storage, SymbolEqualityComparer.Default);
                    foreach (var effect in effects.DescendantsAndSelf())
                    {
                        if (captured && effect is IInvocationOperation or IPropertyReferenceOperation or IObjectCreationOperation or IConversionOperation { OperatorMethod: not null } or IBinaryOperation { OperatorMethod: not null } or IUnaryOperation { OperatorMethod: not null })
                            return true;

                        var written = effect switch
                        {
                            IAssignmentOperation assignment => assignment.Target,
                            IIncrementOrDecrementOperation increment => increment.Target,
                            IArgumentOperation { Parameter.RefKind: RefKind.Ref or RefKind.Out } reference => reference.Value,
                            IArgumentOperation { Value.Type.TypeKind: TypeKind.Array } array => array.Value,
                            _ => null
                        };
                        if (written is IArrayElementReferenceOperation element)
                            written = element.ArrayReference;

                        if (written != null && model.GetSymbolInfo(written.Syntax).Symbol is { } changed && SymbolEqualityComparer.Default.Equals(Storage(changed), storage))
                            return true;
                    }
                }
            }

            return false;

            ISymbol Storage(ISymbol variable)
            {
                var position = invocation.SpanStart;
                while (variable is ILocalSymbol { IsRef: true, DeclaringSyntaxReferences.Length: 1 } && variable.DeclaringSyntaxReferences[0] is { } declaration && declaration.Span.Start < position && declaration.GetSyntax() is VariableDeclaratorSyntax { Initializer.Value: RefExpressionSyntax reference } declarator)
                {
                    if (declarator.Parent?.Parent?.Parent is BlockSyntax block)
                    {
                        foreach (var statement in block.Statements)
                        {
                            if (statement.Span.End > position)
                                break;

                            if (statement.SpanStart > declaration.Span.Start && statement is ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax { Right: RefExpressionSyntax reassignment } assignment } && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(assignment.Left).Symbol, variable))
                                reference = reassignment;
                        }
                    }

                    if (model.GetSymbolInfo(reference.Expression).Symbol is not { } referent)
                        break;

                    variable = referent;
                    position = reference.SpanStart;
                }

                return variable;
            }
        }

        /// <summary>
        ///     Determines whether the resolved method is the non-overlap copy helper covered by this rule.
        /// </summary>
        /// <param name="method">The resolved invocation method.</param>
        /// <returns><see langword="true" /> when the method is supported; otherwise, <see langword="false" />.</returns>
        private static bool IsSupportedCopy(IMethodSymbol method) => method.Name == "Copy" && method.ContainingType.ToDisplayString() == SR.UNSAFE_UTILITIES_TYPE_NAME;

        /// <summary>
        ///     Extracts the base expression and the offset from an address argument.
        /// </summary>
        /// <param name="expression">The argument expression of the copy call.</param>
        /// <param name="semanticModel">The semantic model used to resolve address helper invocations.</param>
        /// <returns>
        ///     The base expression, offset and element type. The element type is <see langword="null" /> for
        ///     byte offsets. Without an add step, both the offset and the element type are
        ///     <see langword="null" />.
        /// </returns>
        /// <remarks>
        ///     An argument without an add step is treated as offset zero. Address casts and
        ///     <see cref="Unsafe.AsRef{T}(void*)" /> wrappers are removed before comparing the
        ///     bases so that
        ///     differently typed views of one allocation are compared as one address.
        /// </remarks>
        private static (ExpressionSyntax Base, ExpressionSyntax? Offset, ITypeSymbol? Unit)? ExtractBaseAndOffset(ExpressionSyntax expression, SemanticModel semanticModel)
        {
            var inner = NormalizeBase(expression, semanticModel);
            if (inner is InvocationExpressionSyntax addInvocation && IsAddressAddInvocation(addInvocation, semanticModel) is { } add && HelperFacts.GetArgument(addInvocation, add, 0) is { } address && HelperFacts.GetArgument(addInvocation, add, 1) is { } offset)
                return (NormalizeBase(address.Expression, semanticModel), SyntaxHelpers.UnwrapParentheses(offset.Expression), add.Name == "Add" && add.TypeArguments.Length == 1 ? add.TypeArguments[0] : null);

            return (inner, null, null);
        }

        /// <summary>
        ///     Compares the destination and source offsets.
        /// </summary>
        /// <param name="destination">The destination offset.</param>
        /// <param name="source">The source offset.</param>
        /// <param name="destinationUnit">The destination element type, or <see langword="null" /> for byte offsets.</param>
        /// <param name="sourceUnit">The source element type, or <see langword="null" /> for byte offsets.</param>
        /// <param name="semanticModel">The semantic model used to evaluate the offsets.</param>
        /// <returns>
        ///     <c>1</c> when the destination is greater, <c>0</c> when the offsets are equal,
        ///     <c>-1</c> when the destination is lower, and <see langword="null" /> when unknown.
        /// </returns>
        /// <remarks>
        ///     Both offsets are reduced to their constant values first. When that fails, the <c>base + offset</c>
        ///     shapes are compared: building one offset from the other proves the direction, and the sign of the added
        ///     constant resolves the remaining case. A <see langword="null" /> result means the relation is unknown.
        /// </remarks>
        private static int? CompareOffsets(ExpressionSyntax? destination, ExpressionSyntax? source, ITypeSymbol? destinationUnit, ITypeSymbol? sourceUnit, SemanticModel semanticModel)
        {
            var destinationValue = FindConstantOffset(destination, semanticModel);
            var sourceValue = FindConstantOffset(source, semanticModel);
            if (destinationValue.HasValue && sourceValue.HasValue)
            {
                if (destinationValue.Value == 0L || sourceValue.Value == 0L || SymbolEqualityComparer.Default.Equals(destinationUnit, sourceUnit))
                    return destinationValue.Value.CompareTo(sourceValue.Value);

                var destinationSize = ElementSize(destinationUnit);
                var sourceSize = ElementSize(sourceUnit);
                if (destinationSize == null || sourceSize == null)
                    return null;

                return (destinationValue.Value * destinationSize.Value).CompareTo(sourceValue.Value * sourceSize.Value);
            }

            if (!SymbolEqualityComparer.Default.Equals(destinationUnit, sourceUnit) && (!ElementSize(destinationUnit).HasValue || ElementSize(destinationUnit) != ElementSize(sourceUnit)))
                return null;

            if (destination != null && source != null)
            {
                var difference = AddedConstant(destination, source, semanticModel);
                if (difference.HasValue)
                    return difference.Value.CompareTo(0L);

                return AddedConstant(source, destination, semanticModel)?.CompareTo(0L).WrappingNeg();
            }

            return null;
        }

        /// <summary>
        ///     Gets a fixed element size when comparing offsets in different units.
        /// </summary>
        /// <param name="unit">The element type, or <see langword="null" /> for a byte offset.</param>
        /// <returns>The size in bytes, or <see langword="null" /> for an unknown size.</returns>
        private static decimal? ElementSize(ITypeSymbol? unit) => unit?.SpecialType switch
        {
            null or SpecialType.System_Boolean or SpecialType.System_Byte or SpecialType.System_SByte => 1M,
            SpecialType.System_Char or SpecialType.System_Int16 or SpecialType.System_UInt16 => 2M,
            SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Single => 4M,
            SpecialType.System_Int64 or SpecialType.System_UInt64 or SpecialType.System_Double => 8M,
            SpecialType.System_Decimal => 16M,
            _ => null
        };

        /// <summary>
        ///     Identifies a checked sum of a stable offset and a constant.
        /// </summary>
        /// <param name="expression">The possible sum.</param>
        /// <param name="offset">The other offset.</param>
        /// <param name="model">The semantic model of the call.</param>
        /// <returns>The added constant, or <see langword="null" /> if the difference is unknown.</returns>
        private static long? AddedConstant(ExpressionSyntax expression, ExpressionSyntax offset, SemanticModel model)
        {
            if (SyntaxHelpers.UnwrapContext(expression) is not BinaryExpressionSyntax binary || model.GetOperation(binary) is not IBinaryOperation { IsChecked: true, OperatorKind: BinaryOperatorKind.Add, OperatorMethod: null })
                return null;

            if (AreSameExpression(binary.Left, offset, model))
                return FindConstantOffset(binary.Right, model);

            return AreSameExpression(binary.Right, offset, model) ? FindConstantOffset(binary.Left, model) : null;
        }

        /// <summary>
        ///     Finds the constant integral value of an offset
        ///     expression.
        /// </summary>
        /// <param name="expression">The offset expression to evaluate.</param>
        /// <param name="semanticModel">The semantic model used to evaluate the constant.</param>
        /// <returns>
        ///     Zero for an absent offset, the constant value converted to <see cref="long" /> for a supported
        ///     integral constant in range, or <see langword="null" /> otherwise.
        /// </returns>
        private static long? FindConstantOffset(ExpressionSyntax? expression, SemanticModel semanticModel)
        {
            if (expression == null)
                return 0;

            var constant = semanticModel.GetConstantValue(expression);
            if (!constant.HasValue)
                return null;

            return constant.Value switch
            {
                int value => value,
                uint value => value,
                long value => value,
                ulong value => value <= U64.FromI64Unchecked(long.MaxValue) ? I64.FromU64Unchecked(value) : null,
                short value => value,
                ushort value => value,
                byte value => value,
                sbyte value => value,
                char value => value,
                _ => null
            };
        }

        /// <summary>
        ///     Removes address-view wrappers from a base expression before comparing it with another base.
        /// </summary>
        /// <param name="expression">The base expression to normalize.</param>
        /// <param name="semanticModel">The semantic model used to resolve view wrappers.</param>
        /// <returns>The underlying address expression.</returns>
        private static ExpressionSyntax NormalizeBase(ExpressionSyntax expression, SemanticModel semanticModel)
        {
            expression = SyntaxHelpers.UnwrapParentheses(expression);
            while (true)
            {
                if (expression is InvocationExpressionSyntax invocation && IsUnsafeViewInvocation(invocation, semanticModel))
                    expression = SyntaxHelpers.UnwrapParentheses(invocation.ArgumentList.Arguments[0].Expression);
                else if (expression is CastExpressionSyntax cast && semanticModel.GetOperation(cast) is IConversionOperation { Type.TypeKind: TypeKind.Pointer, Operand.Type.TypeKind: TypeKind.Pointer, OperatorMethod: null })
                    expression = SyntaxHelpers.UnwrapParentheses(cast.Expression);
                else
                    return expression;
            }
        }

        /// <summary>
        ///     Determines whether an invocation is a one-argument BCL
        ///     <see cref="Unsafe.As{TFrom, TTo}(ref TFrom)" /> or
        ///     <see cref="Unsafe.AsRef{T}(void*)" /> view.
        /// </summary>
        /// <param name="invocation">The invocation to classify.</param>
        /// <param name="semanticModel">The semantic model used to resolve the invoked method.</param>
        /// <returns><see langword="true" /> when the invocation is a recognized view; otherwise, <see langword="false" />.</returns>
        private static bool IsUnsafeViewInvocation(InvocationExpressionSyntax invocation, SemanticModel semanticModel) => invocation.ArgumentList.Arguments.Count == 1 && semanticModel.GetSymbolInfo(invocation).Symbol is IMethodSymbol method && method.Name is "As" or "AsRef" && HelperFacts.IsFrameworkType(method.ContainingType, SR.UNSAFE_TYPE_NAME);

        /// <summary>
        ///     Determines whether an invocation is one of the supported element or byte-offset add helpers.
        /// </summary>
        /// <param name="invocation">The invocation to classify.</param>
        /// <param name="semanticModel">The semantic model used to resolve the invoked method.</param>
        /// <returns>The resolved address addition method, or <see langword="null" /> for any other call.</returns>
        private static IMethodSymbol? IsAddressAddInvocation(InvocationExpressionSyntax invocation, SemanticModel semanticModel) => invocation.ArgumentList.Arguments.Count >= 2 && semanticModel.GetSymbolInfo(invocation).Symbol is IMethodSymbol method && method.Name is "Add" or "AddByteOffset" && (HelperFacts.IsFrameworkType(method.ContainingType, SR.UNSAFE_TYPE_NAME) || method.ContainingType.ToDisplayString() == SR.UNSAFE_HELPERS_TYPE_NAME) ? method : null;

        /// <summary>
        ///     Determines whether two address expressions denote the same stable base.
        /// </summary>
        /// <param name="left">The first base expression.</param>
        /// <param name="right">The second base expression.</param>
        /// <param name="semanticModel">The semantic model used to compare resolved symbols.</param>
        /// <returns><see langword="true" /> when both expressions denote the same base; otherwise, <see langword="false" />.</returns>
        private static bool AreSameBase(ExpressionSyntax left, ExpressionSyntax right, SemanticModel semanticModel) => AreSameExpression(left, right, semanticModel);

        /// <summary>
        ///     Compares stable references, including their receivers and indices.
        /// </summary>
        /// <param name="left">The first expression to compare.</param>
        /// <param name="right">The second expression to compare.</param>
        /// <param name="semanticModel">The semantic model used to resolve expression symbols.</param>
        /// <returns>
        ///     <see langword="true" /> when both expressions denote the same stable value; otherwise,
        ///     <see langword="false" />.
        /// </returns>
        private static bool AreSameExpression(ExpressionSyntax? left, ExpressionSyntax? right, SemanticModel semanticModel)
        {
            if (left == null || right == null)
                return false;

            return HelperFacts.SameReference(semanticModel.GetOperation(SyntaxHelpers.UnwrapParentheses(left)), semanticModel.GetOperation(SyntaxHelpers.UnwrapParentheses(right)), false);
        }

        /// <summary>
        ///     Determines whether a byte-count expression is the constant zero.
        /// </summary>
        /// <param name="expression">The byte-count expression.</param>
        /// <param name="semanticModel">The semantic model used to evaluate the expression.</param>
        /// <returns><see langword="true" /> when the expression is an integral zero; otherwise, <see langword="false" />.</returns>
        private static bool IsConstantZero(ExpressionSyntax expression, SemanticModel semanticModel)
        {
            var constant = semanticModel.GetConstantValue(expression);
            return constant.HasValue && constant.Value switch
            {
                int value => value == 0,
                uint value => value == 0U,
                long value => value == 0L,
                ulong value => value == 0UL,
                short value => I32.FromI16Unchecked(value) == 0,
                ushort value => I32.FromU16Unchecked(value) == 0,
                byte value => I32.FromU8Unchecked(value) == 0,
                sbyte value => I32.FromI8Unchecked(value) == 0,
                char value => I32.FromCharUnchecked(value) == 0,
                _ => false
            };
        }
    }
}