using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Prohibits calls and executable references to thread interruption and abortion methods.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer054_ForbiddenThreadTermination : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The id of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "054";

        /// <summary>
        ///     The title of the rule.
        /// </summary>
        private static readonly LocalizableString Title = "Thread interruption and abortion are prohibited";

        /// <summary>
        ///     The message of the rule; the placeholder is the method name.
        /// </summary>
        private static readonly LocalizableString MessageFormat = "Do not use Thread.{0}";

        /// <summary>
        ///     Flags a forbidden thread method.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule = new(DIAGNOSTIC_ID, Title, MessageFormat, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true, customTags: [WellKnownDiagnosticTags.NotConfigurable]);

        /// <summary>
        ///     Gets the rule reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        /// <summary>
        ///     Registers callbacks for invocations and method references.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
            context.EnableConcurrentExecution();
            context.RegisterOperationAction(AnalyzeMethod, OperationKind.Invocation, OperationKind.MethodReference);
        }

        /// <summary>
        ///     Reports a forbidden framework thread method used in executable code.
        /// </summary>
        /// <param name="context">The operation context of the method.</param>
        private static void AnalyzeMethod(OperationAnalysisContext context)
        {
            var operation = context.Operation;
            var method = operation switch
            {
                IInvocationOperation invocation => invocation.TargetMethod,
                IMethodReferenceOperation reference => reference.Method,
                _ => null
            };
            if (method == null || method.Name is not ("Interrupt" or "Abort"))
                return;

            var assembly = method.ContainingAssembly;
            var thread = assembly.GetTypeByMetadataName("System.Threading.Thread");
            if (thread == null || !SymbolEqualityComparer.Default.Equals(method.ContainingType, thread) || SymbolEqualityComparer.Default.Equals(assembly, context.Compilation.Assembly) || assembly.Identity is not { IsStrongName: true, Name: "System.Threading.Thread" or "System.Threading" or "System.Runtime" or "netstandard" or "mscorlib" or "System.Private.CoreLib" })
                return;

            for (var parent = operation.Parent; parent != null; parent = parent.Parent)
            {
                if (parent is INameOfOperation)
                    return;
            }

            context.ReportDiagnostic(Diagnostic.Create(Rule, operation.Syntax.GetLocation(), method.Name));
        }
    }
}