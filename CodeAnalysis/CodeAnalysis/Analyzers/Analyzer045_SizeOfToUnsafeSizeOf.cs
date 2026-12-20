using System.Collections.Immutable;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Requires a <see langword="sizeof" /> expression to be written as <see cref="Unsafe.SizeOf{T}()" />.
    /// </summary>
    /// <remarks>
    ///     <see cref="Unsafe.SizeOf{T}()" /> returns the same size as <see langword="sizeof" /> without requiring
    ///     an unsafe context, so the helper is preferred wherever the value does not have to be a compile-time
    ///     constant. For predefined fixed-width types the size is a constant, while a helper call is not, so the
    ///     expression is left as written in every position where the C# language requires a constant. That keeps
    ///     a <see langword="const" /> from being downgraded to a field, a property or <see langword="static" />
    ///     <see langword="readonly" /> just
    ///     to make the replacement compile. A pointer or function pointer type cannot be a generic type argument,
    ///     so those operands are left as written as well.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer045_SizeOfToUnsafeSizeOf : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The id of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "045";

        /// <summary>
        ///     The title of the rule.
        /// </summary>
        private static readonly LocalizableString Title = "Use Unsafe.SizeOf<T>() instead of sizeof(T)";

        /// <summary>
        ///     The message of the rule; the placeholder is the operand type.
        /// </summary>
        private static readonly LocalizableString MessageFormat = "Replace 'sizeof({0})' with 'Unsafe.SizeOf<{0}>()'";

        /// <summary>
        ///     Flags a <see langword="sizeof" /> expression that the helper can replace.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule = new(DIAGNOSTIC_ID, Title, MessageFormat, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Gets the rule reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        /// <summary>
        ///     Registers the <see langword="sizeof" /> callback.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeSizeOf, SyntaxKind.SizeOfExpression);
        }

        /// <summary>
        ///     Reports a <see langword="sizeof" /> expression whose value the helper can produce.
        /// </summary>
        /// <param name="context">The syntax context of the expression.</param>
        private static void AnalyzeSizeOf(SyntaxNodeAnalysisContext context)
        {
            var sizeOf = (SizeOfExpressionSyntax)context.Node;
            if (ArithmeticFacts.IsRequiredConstantContext(sizeOf) || ArithmeticFacts.RequiresConstantConversion(sizeOf, context.SemanticModel))
                return;

            var type = context.SemanticModel.GetTypeInfo(sizeOf.Type, context.CancellationToken).Type;
            if (type == null || !type.IsUnmanagedType || type.TypeKind is TypeKind.Error or TypeKind.Pointer or TypeKind.FunctionPointer)
                return;

            if ((type.IsRefLikeType || type is ITypeParameterSymbol { AllowsRefLikeType: true }) && (sizeOf.SyntaxTree.Options is not CSharpParseOptions { LanguageVersion: >= LanguageVersion.CSharp13 } || context.Compilation.GetTypeByMetadataName(SR.UNSAFE_TYPE_NAME)?.GetMembers("SizeOf").OfType<IMethodSymbol>().Any(method => method is { IsStatic: true, Parameters.Length: 0, Arity: 1 } && method.TypeParameters[0].AllowsRefLikeType) != true))
                return;

            for (ExpressionSyntax? current = sizeOf; current != null && context.SemanticModel.GetConstantValue(current, context.CancellationToken).HasValue; current = current.Parent as ExpressionSyntax)
            {
                if (context.SemanticModel.GetConversion(current, context.CancellationToken).IsConstantExpression)
                    return;

                if ((current.Parent is ConditionalExpressionSyntax conditional && conditional.Condition == current) || (current.Parent is BinaryExpressionSyntax binary && binary.Left == current && binary.Kind() is SyntaxKind.LogicalAndExpression or SyntaxKind.LogicalOrExpression))
                {
                    var region = (ExpressionSyntax)current.Parent;
                    while (region.Parent is ParenthesizedExpressionSyntax || (region.Parent is BinaryExpressionSyntax outer && outer.Left == region && outer.Kind() is SyntaxKind.LogicalAndExpression or SyntaxKind.LogicalOrExpression))
                        region = (ExpressionSyntax)region.Parent;

                    if (context.SemanticModel.AnalyzeDataFlow(region) is { Succeeded: true } flow)
                    {
                        foreach (var variable in flow.DataFlowsOut)
                        {
                            if (flow.DefinitelyAssignedOnEntry.Contains(variable, SymbolEqualityComparer.Default) || !flow.DefinitelyAssignedOnExit.Contains(variable, SymbolEqualityComparer.Default))
                                continue;

                            bool? bypass = null;
                            var expression = SyntaxHelpers.UnwrapParentheses(region);
                            if (expression is ConditionalExpressionSyntax choice && context.SemanticModel.GetConstantValue(choice.Condition, context.CancellationToken) is { HasValue: true, Value: bool value })
                            {
                                var other = value ? choice.WhenFalse : choice.WhenTrue;
                                if (context.SemanticModel.AnalyzeDataFlow(other) is { Succeeded: true } alternative && alternative.AlwaysAssigned.Contains(variable, SymbolEqualityComparer.Default))
                                    continue;

                                if (context.SemanticModel.GetConstantValue(other, context.CancellationToken) is { HasValue: true, Value: bool result })
                                    bypass = result;
                            }
                            else if (expression is BinaryExpressionSyntax test && context.SemanticModel.AnalyzeDataFlow(test.Right) is { Succeeded: true } right && right.AlwaysAssigned.Contains(variable, SymbolEqualityComparer.Default))
                            {
                                bypass = test.IsKind(SyntaxKind.LogicalOrExpression);
                            }

                            if (bypass is bool outcome && region.Parent is IfStatementSyntax branch && branch.Condition == region && context.SemanticModel.AnalyzeDataFlow(branch) is { Succeeded: true } whole && !whole.DataFlowsOut.Contains(variable, SymbolEqualityComparer.Default))
                            {
                                var skipped = outcome ? branch.Statement : branch.Else?.Statement;
                                if (skipped == null || (context.SemanticModel.AnalyzeDataFlow(skipped) is { Succeeded: true } arm && !arm.DataFlowsIn.Contains(variable, SymbolEqualityComparer.Default)))
                                    continue;
                            }

                            return;
                        }
                    }
                }

                if (current.Parent is IfStatementSyntax or WhileStatementSyntax or ForStatementSyntax or DoStatementSyntax && context.SemanticModel.GetTypeInfo(current, context.CancellationToken).Type?.SpecialType == SpecialType.System_Boolean)
                    return;
            }

            context.ReportDiagnostic(Diagnostic.Create(Rule, sizeOf.GetLocation(), sizeOf.Type.ToString()));
        }
    }
}