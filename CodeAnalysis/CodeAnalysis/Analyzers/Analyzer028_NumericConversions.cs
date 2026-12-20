using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Requires every implicit numeric conversion of the analyzed library to be written explicitly.
    ///     Explicit narrowing and pointer conversions retain the existing helper requirement.
    /// </summary>
    /// <remarks>
    ///     Spelling the conversion out keeps the numeric type choice visible at the call site and makes
    ///     the conversion follow the wrapper matrix used by the rest of the library. A compile-time
    ///     constant is reported like any other conversion, except in a position where C# requires a
    ///     constant expression and in an element of an array or a collection expression, because a
    ///     method call cannot be used in the former and would prevent the values from being emitted
    ///     as constant data in the latter.
    ///     A conversion whose target wrapper type declares no matching <c>From*Unchecked</c> method is still
    ///     reported, because falling back to the implicit conversion would hide the numeric type choice at
    ///     exactly the places where the helper matrix of the library is incomplete.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer028_NumericConversions : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The id of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "028";

        /// <summary>
        ///     The title of the rule.
        /// </summary>
        private static readonly LocalizableString Title = "Use source-specific unchecked numeric conversion helpers";

        /// <summary>
        ///     The message of the rule; the placeholder is the source wrapper type name or <c>Ptr</c> for a pointer.
        /// </summary>
        private static readonly LocalizableString MessageFormat = "Replace the numeric conversion with the target type's From{0}Unchecked helper when the helper exists";

        /// <summary>
        ///     Flags a numeric or pointer conversion that is not written with a conversion helper.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule = new(DIAGNOSTIC_ID, Title, MessageFormat, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Distinguishes an implicit conversion from a cast at the same location.
        /// </summary>
        private static readonly ImmutableDictionary<string, string?> ImplicitConversion = ImmutableDictionary<string, string?>.Empty.Add(nameof(IConversionOperation.IsImplicit), bool.TrueString);

        /// <summary>
        ///     Gets the rule reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        /// <summary>
        ///     Registers the conversion callback.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterOperationAction(AnalyzeConversion, OperationKind.Conversion);
            context.RegisterOperationAction(AnalyzeElements, OperationKind.Loop, OperationKind.Spread, OperationKind.DeconstructionAssignment);
        }

        /// <summary>
        ///     Reports an implicit numeric conversion, a potentially narrowing cast or a pointer conversion.
        /// </summary>
        /// <param name="context">The operation context of the conversion.</param>
        /// <remarks>
        ///     The conversion is not reported when it is an identity conversion, when it is performed by a
        ///     user-defined operator, when it happens inside a <c>Wrapping*</c> arithmetic helper or a
        ///     <c>From*</c> wrapper conversion, when the target or a non-pointer source has no wrapper type,
        ///     when it is a compile-time constant in a position where C# requires a constant expression or in a
        ///     constant array or collection element, when an explicit numeric cast cannot overflow, or when it
        ///     happens inside an explicit <see langword="checked" /> context. A helper call is never a
        ///     constant, so such a position keeps its implicit conversion. A checked conversion is written on
        ///     purpose to throw on overflow, so a helper would change its behavior.
        /// </remarks>
        private static void AnalyzeConversion(OperationAnalysisContext context)
        {
            if (context.Operation is not IConversionOperation conversion || conversion.OperatorMethod != null || conversion.Operand.Type is not { } sourceType || conversion.Type is not { } targetType)
                return;

            if (context.ContainingSymbol is IMethodSymbol containingMethod && HelperFacts.IsWrappingHelper(containingMethod))
                return;

            if (conversion.ConstantValue.HasValue && (ArithmeticFacts.IsRequiredConstantContext(conversion.Syntax) || (conversion.SemanticModel is { } model && (ArithmeticFacts.IsConstantDataElement(conversion.Syntax, model) || (conversion.Syntax is ExpressionSyntax expression && ArithmeticFacts.RequiresConstantConversion(expression, model))))))
                return;

            if (SyntaxHelpers.IsInsideCheckedContext(conversion.Syntax))
                return;

            if (!conversion.IsImplicit && conversion.Syntax is not CastExpressionSyntax)
                return;

            var isPointerConversion = sourceType.TypeKind == TypeKind.Pointer;
            var sourceTypeName = isPointerConversion ? SR.PTR_TYPE_NAME : NumericFacts.GetHelperTypeName(sourceType);
            var targetTypeName = NumericFacts.GetHelperTypeName(targetType);
            if (sourceTypeName == null || targetTypeName == null || sourceTypeName == targetTypeName || (!isPointerConversion && !conversion.IsImplicit && !NumericFacts.CanOverflow(sourceType, targetType)))
                return;

            context.ReportDiagnostic(Diagnostic.Create(Rule, conversion.Syntax.GetLocation(), conversion.IsImplicit ? ImplicitConversion : null, sourceTypeName));
        }

        /// <summary>
        ///     Reports implicit numeric element conversions without a separate conversion operation.
        /// </summary>
        /// <param name="context">The operation context of the loop, spread or deconstruction.</param>
        private static void AnalyzeElements(OperationAnalysisContext context)
        {
            if (context.Operation.SemanticModel is not { } model || (context.ContainingSymbol is IMethodSymbol method && HelperFacts.IsWrappingHelper(method)) || SyntaxHelpers.IsInsideCheckedContext(context.Operation.Syntax))
                return;

            switch (context.Operation)
            {
                case IForEachLoopOperation { Syntax: ForEachStatementSyntax loop }:
                    var info = model.GetForEachStatementInfo(loop);
                    if (info.ElementConversion is { IsImplicit: true, IsNumeric: true })
                        Report(loop.Expression, info.ElementType, model.GetTypeInfo(loop.Type).Type);
                    break;

                case ISpreadOperation { ElementConversion: { IsImplicit: true, IsNumeric: true }, Parent.Type: { } collection } spread:
                    if (collection is IArrayTypeSymbol array)
                    {
                        Report(spread.Operand.Syntax, spread.ElementType, array.ElementType);
                    }
                    else
                    {
                        var position = spread.Syntax.SpanStart;
                        var receiver = SyntaxFactory.DefaultExpression(SyntaxFactory.ParseTypeName(collection.ToMinimalDisplayString(model, position)));
                        var statement = SyntaxFactory.ForEachStatement(SyntaxFactory.IdentifierName("var"), SyntaxFactory.Identifier("item"), receiver, SyntaxFactory.Block());
                        if (model.TryGetSpeculativeSemanticModel(position, statement, out var binding))
                            Report(spread.Operand.Syntax, spread.ElementType, binding.GetForEachStatementInfo(statement).ElementType);
                    }

                    break;

                case IDeconstructionAssignmentOperation { Syntax: AssignmentExpressionSyntax assignment, Value.Type: INamedTypeSymbol { IsTupleType: true } source, Target.Type: INamedTypeSymbol { IsTupleType: true } target }:
                    var elements = model.GetDeconstructionInfo(assignment).Nested;
                    if (elements.IsDefaultOrEmpty || source.TupleElements.Length != elements.Length || target.TupleElements.Length != elements.Length)
                        break;

                    for (var i = 0; i < elements.Length; i = i.WrappingAdd(1))
                    {
                        if (elements[i].Conversion is { IsImplicit: true, IsNumeric: true })
                            Report(assignment.Right, source.TupleElements[i].Type, target.TupleElements[i].Type);
                    }

                    break;
            }

            void Report(SyntaxNode site, ITypeSymbol? source, ITypeSymbol? target)
            {
                if (NumericFacts.GetHelperTypeName(source) is { } name && NumericFacts.GetHelperTypeName(target) != null)
                    context.ReportDiagnostic(Diagnostic.Create(Rule, site.GetLocation(), ImplicitConversion, name));
            }
        }
    }
}