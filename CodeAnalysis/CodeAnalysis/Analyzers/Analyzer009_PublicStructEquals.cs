using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Requires every top-level public struct to override <see cref="object.Equals(object)" />.
    /// </summary>
    /// <remarks>
    ///     The inherited <see cref="ValueType.Equals(object)" /> implementation may use reflection.
    ///     An override can share the equality logic of <see cref="IEquatable{T}.Equals(T)" />.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer009_PublicStructEquals : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The id of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "009";

        /// <summary>
        ///     The title of the rule.
        /// </summary>
        private static readonly LocalizableString Title = "Public struct should override Equals(object?)";

        /// <summary>
        ///     The message of the rule; the placeholder is the struct name.
        /// </summary>
        private static readonly LocalizableString MessageFormat = "Public struct '{0}' does not override Equals(object?)";

        /// <summary>
        ///     Flags a public top-level struct without an <see cref="object.Equals(object)" /> override.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule = new(DIAGNOSTIC_ID, Title, MessageFormat, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Gets the rule reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        /// <summary>
        ///     Registers the struct callback.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeStruct, SyntaxKind.StructDeclaration);
        }

        /// <summary>
        ///     Reports a public top-level struct that has no <c>public override bool Equals(object?)</c> declaration.
        /// </summary>
        /// <param name="context">The syntax context of the struct declaration.</param>
        /// <remarks>
        ///     Nested structs are skipped because a nested type is only reachable
        ///     through its containing type. The override is matched semantically and
        ///     requires an annotated nullable <see cref="object" /> parameter; an unannotated
        ///     <see cref="object" /> parameter is deliberately not accepted.
        /// </remarks>
        private static void AnalyzeStruct(SyntaxNodeAnalysisContext context)
        {
            var structDeclaration = (StructDeclarationSyntax)context.Node;
            if (structDeclaration.Parent is TypeDeclarationSyntax || context.SemanticModel.GetDeclaredSymbol(structDeclaration) is not INamedTypeSymbol structSymbol || structSymbol.DeclaredAccessibility != Accessibility.Public)
                return;

            if (structSymbol.DeclaringSyntaxReferences.Length > 1 && HelperFacts.FirstDeclaration(structSymbol, context.Compilation, context.CancellationToken)?.GetSyntax(context.CancellationToken) != structDeclaration)
                return;

            var hasEqualsOverride = structSymbol.GetMembers("Equals").OfType<IMethodSymbol>().Any(static method => method.MethodKind == MethodKind.Ordinary && method.IsOverride && method.DeclaredAccessibility == Accessibility.Public && method.ReturnType.SpecialType == SpecialType.System_Boolean && method.Parameters.Length == 1 && method.Parameters[0].Type.SpecialType == SpecialType.System_Object && method.Parameters[0].NullableAnnotation == NullableAnnotation.Annotated);

            if (!hasEqualsOverride)
                context.ReportDiagnostic(Diagnostic.Create(Rule, structDeclaration.Identifier.GetLocation(), structDeclaration.Identifier.ValueText));
        }
    }
}