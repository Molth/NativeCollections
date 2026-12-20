using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Requires a member of a non-public type to use <see langword="public" /> instead of <see langword="internal" />.
    /// </summary>
    /// <remarks>
    ///     An internal containing type limits direct access to its members. A public member
    ///     may still be accessible through a public derived type.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer042_InternalMemberInNonPublicType : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The id of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "041";

        /// <summary>
        ///     The title of the rule.
        /// </summary>
        private static readonly LocalizableString Title = "Use public for members of non-public types";

        /// <summary>
        ///     The message of the rule; the placeholder is the member name.
        /// </summary>
        private static readonly LocalizableString MessageFormat = "Member '{0}' of a non-public type should use 'public' instead of 'internal'";

        /// <summary>
        ///     Flags an internal member whose containing type is not publicly accessible.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule = new(DIAGNOSTIC_ID, Title, MessageFormat, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Gets the rule reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        /// <summary>
        ///     Registers the symbol callback.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSymbolAction(AnalyzeSymbol, SymbolKind.Event, SymbolKind.Field, SymbolKind.Method, SymbolKind.NamedType, SymbolKind.Property);
        }

        /// <summary>
        ///     Reports an internal member whose final visibility is limited by a containing type.
        /// </summary>
        /// <param name="context">The symbol context of the declaration.</param>
        private static void AnalyzeSymbol(SymbolAnalysisContext context)
        {
            if (context.Symbol.DeclaredAccessibility != Accessibility.Internal || context.Symbol.ContainingType is not { } containingType || IsPubliclyAccessible(containingType))
                return;

            if (context.Symbol.IsOverride || context.Symbol is IMethodSymbol { AssociatedSymbol: IPropertySymbol or IEventSymbol })
                return;

            var tree = HelperFacts.FirstDeclaration(context.Symbol, context.Compilation, context.CancellationToken)?.SyntaxTree;
            var location = context.Symbol.Locations.FirstOrDefault(candidate => candidate.IsInSource && (tree == null || candidate.SourceTree == tree));
            if (location != null)
                context.ReportDiagnostic(Diagnostic.Create(Rule, location, context.Symbol.Name));
        }

        /// <summary>
        ///     Determines whether every containing type is publicly accessible.
        /// </summary>
        /// <param name="type">The innermost containing type.</param>
        /// <returns>
        ///     <see langword="true" /> when the type and every containing type are declared <see langword="public" />;
        ///     otherwise, <see langword="false" />.
        /// </returns>
        private static bool IsPubliclyAccessible(INamedTypeSymbol type)
        {
            for (var current = type; current != null; current = current.ContainingType)
            {
                if (current.DeclaredAccessibility != Accessibility.Public)
                    return false;
            }

            return true;
        }
    }
}