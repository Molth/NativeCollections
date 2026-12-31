using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Requires a wrapping extension helper to have a receiver and a by-value return type that match the numeric
    ///     type of its extension class.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer049_WrappingSignature : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The id of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "049";

        /// <summary>
        ///     Requires a wrapping extension helper to have a receiver and a by-value return type that match the
        ///     numeric type of its extension class.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule = new(DIAGNOSTIC_ID, "Wrapping helper signature", "The receiver and return type of '{0}' must both match '{1}'", SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Gets the rule reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        /// <summary>
        ///     Registers the method callback.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSymbolAction(AnalyzeMethod, SymbolKind.Method);
        }

        /// <summary>
        ///     Checks the receiver and return type of a wrapping helper.
        /// </summary>
        /// <param name="context">The symbol context of the method.</param>
        private static void AnalyzeMethod(SymbolAnalysisContext context)
        {
            var method = (IMethodSymbol)context.Symbol;
            if (!method.Name.StartsWith("Wrapping", StringComparison.Ordinal) || !HelperFacts.IsWrappingHelper(method))
                return;

            var owner = method.ContainingType.Name;
            var receiver = method.Parameters.Length > 0 ? NumericFacts.GetHelperTypeName(method.Parameters[0].Type) : null;
            if (receiver == null && !NumericFacts.IsWrapperTypeName(owner.Substring(0, owner.Length.WrappingSub("Extensions".Length))))
                return;

            if (method.IsExtensionMethod && receiver != null && owner == receiver + "Extensions" && method.RefKind == RefKind.None && SymbolEqualityComparer.Default.Equals(method.ReturnType, method.Parameters[0].Type))
                return;

            context.ReportDiagnostic(Diagnostic.Create(Rule, method.Locations[0], method.Name, owner));
        }
    }
}