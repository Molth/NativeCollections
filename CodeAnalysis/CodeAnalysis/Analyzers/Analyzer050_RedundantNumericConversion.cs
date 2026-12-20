using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Reports redundant intermediate conversions between integer types.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer050_RedundantNumericConversion : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The id of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "050";

        /// <summary>
        ///     Reports redundant intermediate conversions between integer types.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule = new(DIAGNOSTIC_ID, "Redundant intermediate conversion", "Remove the redundant intermediate conversion to '{0}'", SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Gets the rule reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        /// <summary>
        ///     Registers the conversion callbacks.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterOperationAction(AnalyzeConversion, OperationKind.Invocation, OperationKind.Conversion);
        }

        /// <summary>
        ///     Checks adjacent conversions without crossing arithmetic or a potentially throwing conversion.
        /// </summary>
        /// <param name="context">The operation context of the outer conversion.</param>
        private static void AnalyzeConversion(OperationAnalysisContext context)
        {
            var outer = context.Operation;
            if (GetOperand(outer) is not { Type: { } intermediate } inner || GetOperand(inner) is not { Type: { } source } || outer.Type is not { } target)
                return;

            if (NumericFacts.IsRedundantIntermediate(source, intermediate, target))
                context.ReportDiagnostic(Diagnostic.Create(Rule, outer.Syntax.GetLocation(), intermediate));
        }

        /// <summary>
        ///     Gets the operand of an integer helper or an explicit integer cast that cannot throw.
        /// </summary>
        /// <param name="operation">The conversion to inspect.</param>
        /// <returns>The operand, or <see langword="null" /> for other operations.</returns>
        private static IOperation? GetOperand(IOperation operation)
        {
            if (!NumericFacts.IsIntegral(operation.Type))
                return null;

            switch (operation)
            {
                case IInvocationOperation { Arguments.Length: 1 } call when HelperFacts.IsNumericConversion(call.TargetMethod):
                    var value = call.Arguments[0].Value;
                    if (NumericFacts.IsIntegral(value.Type) && (call.TargetMethod.Name.EndsWith("Unchecked", StringComparison.Ordinal) || !NumericFacts.CanOverflow(value.Type, call.Type)))
                        return value;

                    break;

                case IConversionOperation { IsImplicit: false, OperatorMethod: null } cast when NumericFacts.IsIntegral(cast.Operand.Type) && (!cast.IsChecked || !NumericFacts.CanOverflow(cast.Operand.Type, cast.Type)):
                    return cast.Operand;
            }

            return null;
        }
    }
}