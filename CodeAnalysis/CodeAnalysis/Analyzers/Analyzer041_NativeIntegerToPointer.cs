using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Prohibits converting the native-sized signed integer representation directly to a pointer.
    /// </summary>
    /// <remarks>
    ///     Raw addresses are represented by the native-sized unsigned type in the analyzed library. A direct
    ///     conversion from <c>IntPtr</c> or a call to <c>IntPtr.ToPointer()</c> bypasses that
    ///     representation and makes signed address storage easy to reintroduce. Code that receives a legacy
    ///     <c>IntPtr</c> from a framework boundary must first preserve its bits in <c>nuint</c> and
    ///     then convert that unsigned address to a pointer.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer041_NativeIntegerToPointer : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The identifier of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_PTR + "009";

        /// <summary>
        ///     The title of the rule.
        /// </summary>
        private static readonly LocalizableString Title = "Native signed integer to pointer conversion is prohibited";

        /// <summary>
        ///     The message of the rule.
        /// </summary>
        private static readonly LocalizableString MessageFormat = "Convert the address through 'nuint'/'UIntPtr' before converting it to a pointer";

        /// <summary>
        ///     The diagnostic rule.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule = new(DIAGNOSTIC_ID, Title, MessageFormat, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Gets the rule reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        /// <summary>
        ///     Registers conversion and invocation callbacks.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterOperationAction(AnalyzeConversion, OperationKind.Conversion);
            context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
        }

        /// <summary>
        ///     Reports a direct conversion from the native signed integer type to a pointer.
        /// </summary>
        /// <param name="context">The operation context of the conversion.</param>
        private static void AnalyzeConversion(OperationAnalysisContext context)
        {
            if (context.Operation is IConversionOperation { OperatorMethod: null, Operand.Type.SpecialType: SpecialType.System_IntPtr, Type: IPointerTypeSymbol or IFunctionPointerTypeSymbol } conversion)
                context.ReportDiagnostic(Diagnostic.Create(Rule, conversion.Syntax.GetLocation()));
        }

        /// <summary>
        ///     Reports IntPtr.ToPointer, which is another direct native signed integer to pointer conversion.
        /// </summary>
        /// <param name="context">The operation context of the invocation.</param>
        private static void AnalyzeInvocation(OperationAnalysisContext context)
        {
            if (context.Operation is IInvocationOperation { TargetMethod: { Name: "ToPointer", ContainingType.SpecialType: SpecialType.System_IntPtr }, TargetMethod.ReturnType: IPointerTypeSymbol or IFunctionPointerTypeSymbol } invocation)
                context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.Syntax.GetLocation()));
        }
    }
}