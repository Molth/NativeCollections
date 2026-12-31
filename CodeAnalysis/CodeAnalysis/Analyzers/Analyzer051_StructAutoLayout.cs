using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Prohibits <see cref="LayoutKind.Auto" /> on structs.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer051_StructAutoLayout : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The id of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "051";

        /// <summary>
        ///     The title of the rule.
        /// </summary>
        private static readonly LocalizableString Title = "Struct must not use automatic layout";

        /// <summary>
        ///     The message of the rule; the placeholder is the struct name.
        /// </summary>
        private static readonly LocalizableString MessageFormat = "Struct '{0}' must not use LayoutKind.Auto";

        /// <summary>
        ///     Flags a struct that explicitly specifies automatic layout.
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
        ///     Reports automatic layout attributes on structs.
        /// </summary>
        /// <param name="context">The symbol context of the type.</param>
        private static void AnalyzeType(SymbolAnalysisContext context)
        {
            if (context.Symbol is not INamedTypeSymbol { TypeKind: TypeKind.Struct } type)
                return;

            foreach (var attribute in type.GetAttributes())
            {
                if (attribute.AttributeClass is not { } attributeType || !HelperFacts.IsFrameworkType(attributeType, "System.Runtime.InteropServices.StructLayoutAttribute") || attribute.ConstructorArguments.Length != 1 || attribute.ApplicationSyntaxReference is not { } reference)
                    continue;

                var automatic = attribute.ConstructorArguments[0].Value switch
                {
                    int value => value == (int)LayoutKind.Auto,
                    short value => value.Equals((short)LayoutKind.Auto),
                    _ => false
                };
                if (automatic)
                    context.ReportDiagnostic(Diagnostic.Create(Rule, reference.GetSyntax(context.CancellationToken).GetLocation(), type.Name));
            }
        }
    }
}