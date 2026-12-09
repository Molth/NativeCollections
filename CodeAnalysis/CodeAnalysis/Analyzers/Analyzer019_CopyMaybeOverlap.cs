using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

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
        ///     Compares the address expressions of the two
        ///     <c>
        ///         Unsafe.As&lt;T&gt;(Unsafe.Add(base, offset))
        ///     </c>
        ///     arguments of a non-overlap copy call.
        /// </summary>
        /// <param name="context">The syntax context of the invocation.</param>
        /// <remarks>
        ///     The comparison only applies when both arguments address the same base
        ///     expression; different allocations cannot overlap. A proven greater destination
        ///     is reported as an error. The same address, a lower destination, and an
        ///     unprovable relation are reported as potential overlap because the copy contract
        ///     forbids overlapping ranges in either direction.
        /// </remarks>
        private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
        {
            var invocation = (InvocationExpressionSyntax)context.Node;
            if (invocation.ArgumentList.Arguments.Count < 2)
                return;

            if (context.SemanticModel.GetSymbolInfo(invocation).Symbol is not IMethodSymbol method || !IsSupportedCopy(method))
                return;

            if (invocation.ArgumentList.Arguments.Count > 2 && IsConstantZero(invocation.ArgumentList.Arguments[2].Expression, context.SemanticModel))
                return;

            var destination = ExtractBaseAndOffset(invocation.ArgumentList.Arguments[0].Expression, context.SemanticModel);
            var source = ExtractBaseAndOffset(invocation.ArgumentList.Arguments[1].Expression, context.SemanticModel);
            if (destination == null || source == null || !AreSameBase(destination.Value.Base, source.Value.Base, context.SemanticModel))
                return;

            var offsetComparison = CompareOffsets(destination.Value.Offset, source.Value.Offset, context.SemanticModel);
            if (offsetComparison == 1)
                context.ReportDiagnostic(Diagnostic.Create(Rule001, invocation.GetLocation()));
            else
                context.ReportDiagnostic(Diagnostic.Create(Rule002, invocation.GetLocation()));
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
        ///     The base expression with its offset, or <see langword="null" /> when the shape is not recognized.
        /// </returns>
        /// <remarks>
        ///     An argument without an add step is treated as offset zero. Address casts and
        ///     <c>Unsafe.AsRef</c> wrappers are removed before comparing the bases so that
        ///     differently typed views of one allocation are compared as one address.
        /// </remarks>
        private static (ExpressionSyntax Base, ExpressionSyntax? Offset)? ExtractBaseAndOffset(ExpressionSyntax expression, SemanticModel semanticModel)
        {
            var inner = SyntaxHelpers.UnwrapParentheses(expression);
            if (inner is InvocationExpressionSyntax wrapper && IsUnsafeViewInvocation(wrapper, semanticModel))
                inner = SyntaxHelpers.UnwrapParentheses(wrapper.ArgumentList.Arguments[0].Expression);

            if (inner is InvocationExpressionSyntax addInvocation && IsAddressAddInvocation(addInvocation, semanticModel))
                return (NormalizeBase(addInvocation.ArgumentList.Arguments[0].Expression, semanticModel), SyntaxHelpers.UnwrapParentheses(addInvocation.ArgumentList.Arguments[1].Expression));

            return (NormalizeBase(inner, semanticModel), null);
        }

        /// <summary>
        ///     Compares the destination and source offsets.
        /// </summary>
        /// <param name="destination">The destination offset.</param>
        /// <param name="source">The source offset.</param>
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
        private static int? CompareOffsets(ExpressionSyntax? destination, ExpressionSyntax? source, SemanticModel semanticModel)
        {
            var destinationValue = FindConstantOffset(UnwrapCastsAndParentheses(destination), semanticModel);
            var sourceValue = FindConstantOffset(UnwrapCastsAndParentheses(source), semanticModel);
            if (destinationValue.HasValue && sourceValue.HasValue)
                return destinationValue.Value.CompareTo(sourceValue.Value);

            var destinationExpression = UnwrapCastsAndParentheses(destination);
            var sourceExpression = UnwrapCastsAndParentheses(source);

            if (sourceExpression is BinaryExpressionSyntax sourceSum && sourceSum.IsKind(SyntaxKind.AddExpression))
            {
                var other = AreSameExpression(sourceSum.Left, destinationExpression, semanticModel) ? sourceSum.Right : AreSameExpression(sourceSum.Right, destinationExpression, semanticModel) ? sourceSum.Left : null;
                var otherValue = FindConstantOffset(UnwrapCastsAndParentheses(other), semanticModel);
                if (otherValue.HasValue)
                    return otherValue.Value.CompareTo(0L).WrappingNeg();
            }

            if (destinationExpression is BinaryExpressionSyntax destinationSum && destinationSum.IsKind(SyntaxKind.AddExpression) && (AreSameExpression(destinationSum.Left, sourceExpression, semanticModel) || AreSameExpression(destinationSum.Right, sourceExpression, semanticModel)))
            {
                var other = AreSameExpression(destinationSum.Left, sourceExpression, semanticModel) ? destinationSum.Right : destinationSum.Left;
                var otherValue = FindConstantOffset(UnwrapCastsAndParentheses(other), semanticModel);
                if (otherValue.HasValue)
                    return otherValue.Value.CompareTo(0L);
            }

            return null;
        }

        /// <summary>
        ///     Finds the constant <see cref="int" /> value of an offset
        ///     expression, or <see langword="null" /> when it is not a constant.
        /// </summary>
        /// <param name="expression">The offset expression to evaluate.</param>
        /// <param name="semanticModel">The semantic model used to evaluate the constant.</param>
        /// <returns>
        ///     The constant value converted to <see cref="long" />, or
        ///     <see langword="null" /> when no integral constant is available.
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
                _ => null
            };
        }

        /// <summary>
        ///     Removes any number of redundant parentheses and casts around the given expression.
        /// </summary>
        /// <param name="expression">The expression to unwrap.</param>
        /// <returns>The innermost expression after removing all parenthesized and cast wrappers.</returns>
        private static ExpressionSyntax? UnwrapCastsAndParentheses(ExpressionSyntax? expression)
        {
            if (expression == null)
                return null;

            while (true)
            {
                switch (expression)
                {
                    case ParenthesizedExpressionSyntax parenthesized:
                        expression = parenthesized.Expression;
                        continue;

                    case CastExpressionSyntax cast:
                        expression = cast.Expression;
                        continue;

                    default:
                        return expression;
                }
            }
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
            while (expression is InvocationExpressionSyntax invocation && IsUnsafeViewInvocation(invocation, semanticModel))
                expression = SyntaxHelpers.UnwrapParentheses(invocation.ArgumentList.Arguments[0].Expression);

            return expression;
        }

        /// <summary>
        ///     Determines whether an invocation is a one-argument BCL <c>Unsafe.As</c> or <c>Unsafe.AsRef</c> view.
        /// </summary>
        /// <param name="invocation">The invocation to classify.</param>
        /// <param name="semanticModel">The semantic model used to resolve the invoked method.</param>
        /// <returns><see langword="true" /> when the invocation is a recognized view; otherwise, <see langword="false" />.</returns>
        private static bool IsUnsafeViewInvocation(InvocationExpressionSyntax invocation, SemanticModel semanticModel) => invocation.ArgumentList.Arguments.Count == 1 && semanticModel.GetSymbolInfo(invocation).Symbol is IMethodSymbol method && method.Name is "As" or "AsRef" && method.ContainingType.ToDisplayString() == SR.UNSAFE_TYPE_NAME;

        /// <summary>
        ///     Determines whether an invocation is one of the supported element or byte-offset add helpers.
        /// </summary>
        /// <param name="invocation">The invocation to classify.</param>
        /// <param name="semanticModel">The semantic model used to resolve the invoked method.</param>
        /// <returns><see langword="true" /> when the invocation is an address-add helper; otherwise, <see langword="false" />.</returns>
        private static bool IsAddressAddInvocation(InvocationExpressionSyntax invocation, SemanticModel semanticModel) => invocation.ArgumentList.Arguments.Count >= 2 && semanticModel.GetSymbolInfo(invocation).Symbol is IMethodSymbol method && method.Name is "Add" or "AddByteOffset" && method.ContainingType.ToDisplayString() is SR.UNSAFE_TYPE_NAME or SR.UNSAFE_HELPERS_TYPE_NAME;

        /// <summary>
        ///     Determines whether two address expressions denote the same stable base.
        /// </summary>
        /// <param name="left">The first base expression.</param>
        /// <param name="right">The second base expression.</param>
        /// <param name="semanticModel">The semantic model used to compare resolved symbols.</param>
        /// <returns><see langword="true" /> when both expressions denote the same base; otherwise, <see langword="false" />.</returns>
        private static bool AreSameBase(ExpressionSyntax left, ExpressionSyntax right, SemanticModel semanticModel) => AreSameExpression(left, right, semanticModel);

        /// <summary>
        ///     Compares expressions syntactically and then compares stable local, parameter and field symbols.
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

            if (SyntaxFactory.AreEquivalent(left, right))
                return true;

            var leftSymbol = semanticModel.GetSymbolInfo(left).Symbol;
            var rightSymbol = semanticModel.GetSymbolInfo(right).Symbol;
            return leftSymbol is ILocalSymbol or IParameterSymbol or IFieldSymbol && rightSymbol is ILocalSymbol or IParameterSymbol or IFieldSymbol && SymbolEqualityComparer.Default.Equals(leftSymbol, rightSymbol);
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
                _ => false
            };
        }
    }
}