using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Requires a member of a non-public type to use <c>public</c> instead of <c>internal</c>.
    /// </summary>
    /// <remarks>
    ///     The containing type already limits the effective visibility of the member. Using <c>public</c>
    ///     keeps the member declaration consistent with that effective visibility without exposing it from
    ///     the containing type. Nested containing types are evaluated from the innermost type to the top level,
    ///     so a public nested type inside an internal type is still treated as non-public.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer042_InternalMemberInNonPublicType : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The identifier of the rule reported by this analyzer.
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
        ///     Registers callbacks for members and nested types.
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
        /// <param name="context">The symbol analysis context.</param>
        private static void AnalyzeSymbol(SymbolAnalysisContext context)
        {
            if (context.Symbol.DeclaredAccessibility != Accessibility.Internal || context.Symbol.ContainingType is not { } containingType || IsPubliclyAccessible(containingType))
                return;

            var location = context.Symbol.Locations.FirstOrDefault(static candidate => candidate.IsInSource);
            if (location != null)
                context.ReportDiagnostic(Diagnostic.Create(Rule, location, context.Symbol.Name));
        }

        /// <summary>
        ///     Determines whether every containing type is publicly accessible.
        /// </summary>
        /// <param name="type">The innermost containing type.</param>
        /// <returns>
        ///     <see langword="true" /> when the type and every containing type are declared <c>public</c>;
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