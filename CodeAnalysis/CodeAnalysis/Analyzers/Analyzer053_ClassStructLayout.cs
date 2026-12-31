using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Prohibits <see cref="StructLayoutAttribute" /> on classes.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer053_ClassStructLayout : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The id of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "053";

        /// <summary>
        ///     The title of the rule.
        /// </summary>
        private static readonly LocalizableString Title = "Class must not have StructLayout attribute";

        /// <summary>
        ///     The message of the rule; the placeholder is the class name.
        /// </summary>
        private static readonly LocalizableString MessageFormat = "Class '{0}' must not use [StructLayout]";

        /// <summary>
        ///     Flags a layout attribute on a class.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule = new(DIAGNOSTIC_ID, Title, MessageFormat, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Gets the rule reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        /// <summary>
        ///     Registers the type callback.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
            context.EnableConcurrentExecution();
            context.RegisterSymbolAction(AnalyzeType, SymbolKind.NamedType);
        }

        /// <summary>
        ///     Reports layout attributes on classes.
        /// </summary>
        /// <param name="context">The symbol context of the type.</param>
        private static void AnalyzeType(SymbolAnalysisContext context)
        {
            if (context.Symbol is not INamedTypeSymbol { TypeKind: TypeKind.Class } type)
                return;

            foreach (var attribute in type.GetAttributes())
            {
                if (attribute.AttributeClass is not { } attributeType || !HelperFacts.IsFrameworkType(attributeType, "System.Runtime.InteropServices.StructLayoutAttribute") || attribute.ApplicationSyntaxReference is not { } reference)
                    continue;

                context.ReportDiagnostic(Diagnostic.Create(Rule, reference.GetSyntax(context.CancellationToken).GetLocation(), type.Name));
            }
        }
    }
}