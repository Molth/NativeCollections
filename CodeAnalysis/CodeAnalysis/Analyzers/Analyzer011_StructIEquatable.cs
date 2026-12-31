using System;
using System.Collections.Generic;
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
    ///     Requires a public top-level struct that exposes <see cref="IEquatable{T}.Equals(T)" /> to
    ///     implement <see cref="IEquatable{T}" />.
    /// </summary>
    /// <remarks>
    ///     <see cref="EqualityComparer{T}.Default" /> can use a struct's strongly typed equality implementation through
    ///     <see cref="IEquatable{T}" />. Without the interface a typed overload alone does not provide that contract to
    ///     the default comparer.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer011_StructIEquatable : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The id of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "011";

        /// <summary>
        ///     The title of the rule.
        /// </summary>
        private static readonly LocalizableString Title = "Struct should implement IEquatable<T>";

        /// <summary>
        ///     The message of the rule; the single placeholder is the struct name used three times.
        /// </summary>
        private static readonly LocalizableString MessageFormat = "Struct '{0}' has public Equals({0}) but does not implement IEquatable<{0}>";

        /// <summary>
        ///     Flags a public top-level struct with <see cref="IEquatable{T}.Equals(T)" /> but without
        ///     <see cref="IEquatable{T}" />.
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
        ///     Reports a public top-level struct that declares <see cref="IEquatable{T}.Equals(T)" />
        ///     but does not implement <see cref="IEquatable{T}" />.
        /// </summary>
        /// <param name="context">The syntax context of the struct declaration.</param>
        /// <remarks>
        ///     <c>ref struct</c> types and nested structs are skipped. The interface is matched through
        ///     <see cref="ITypeSymbol.AllInterfaces" />, so an implementation inherited through a base
        ///     interface still counts.
        /// </remarks>
        private static void AnalyzeStruct(SyntaxNodeAnalysisContext context)
        {
            var structDeclaration = (StructDeclarationSyntax)context.Node;
            if (structDeclaration.Parent is TypeDeclarationSyntax)
                return;

            if (context.SemanticModel.GetDeclaredSymbol(structDeclaration) is not { DeclaredAccessibility: Accessibility.Public } structSymbol || structSymbol.IsRefLikeType || context.Compilation.GetTypesByMetadataName("System.IEquatable`1").FirstOrDefault(static candidate => HelperFacts.IsFrameworkType(candidate, "System.IEquatable<T>")) is not { } equatableType)
                return;

            if (structSymbol.DeclaringSyntaxReferences.Length > 1 && HelperFacts.FirstDeclaration(structSymbol, context.Compilation, context.CancellationToken)?.GetSyntax(context.CancellationToken) != structDeclaration)
                return;

            var implementsEquatable = structSymbol.AllInterfaces.Any(item => SymbolEqualityComparer.Default.Equals(item.OriginalDefinition, equatableType) && item.TypeArguments.Length == 1 && SymbolEqualityComparer.Default.Equals(item.TypeArguments[0], structSymbol));
            if (implementsEquatable)
                return;

            var hasTypedEquals = structSymbol.GetMembers("Equals").OfType<IMethodSymbol>().Any(method => method.DeclaredAccessibility == Accessibility.Public && !method.IsStatic && !method.IsVararg && method.Arity == 0 && method.RefKind == RefKind.None && method.ReturnType.SpecialType == SpecialType.System_Boolean && method.Parameters.Length == 1 && method.Parameters[0].RefKind == RefKind.None && SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, structSymbol));
            if (hasTypedEquals)
                context.ReportDiagnostic(Diagnostic.Create(Rule, structDeclaration.Identifier.GetLocation(), structDeclaration.Identifier.ValueText));
        }
    }
}