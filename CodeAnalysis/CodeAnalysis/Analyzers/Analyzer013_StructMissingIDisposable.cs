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
    ///     Requires a struct that exposes <see cref="IDisposable.Dispose()" /> to implement <see cref="IDisposable" />.
    /// </summary>
    /// <remarks>
    ///     A public Dispose method alone does not satisfy an <see cref="IDisposable" /> constraint
    ///     or make an ordinary struct usable in a <see langword="using" /> statement.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer013_StructMissingIDisposable : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The id of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "013";

        /// <summary>
        ///     The title of the rule.
        /// </summary>
        private static readonly LocalizableString Title = "Struct with Dispose() should implement IDisposable";

        /// <summary>
        ///     The message of the rule; the placeholder is the struct name.
        /// </summary>
        private static readonly LocalizableString MessageFormat = "Struct '{0}' has a public Dispose() method but does not implement IDisposable";

        /// <summary>
        ///     Flags a struct with a public parameterless <see cref="IDisposable.Dispose()" /> but without
        ///     <see cref="IDisposable" />.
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
            context.RegisterSyntaxNodeAction(AnalyzeStruct, SyntaxKind.StructDeclaration, SyntaxKind.RecordStructDeclaration);
        }

        /// <summary>
        ///     Reports a struct that declares <see cref="IDisposable.Dispose()" /> but does not implement
        ///     <see cref="IDisposable" />.
        /// </summary>
        /// <param name="context">The syntax context of the struct declaration.</param>
        /// <remarks>
        ///     <c>ref struct</c> types are skipped. The method must be public, instance and
        ///     parameterless, because any other shape cannot satisfy the interface member.
        /// </remarks>
        private static void AnalyzeStruct(SyntaxNodeAnalysisContext context)
        {
            var structDeclaration = (TypeDeclarationSyntax)context.Node;
            if (context.SemanticModel.GetDeclaredSymbol(structDeclaration) is not { } structSymbol || structSymbol.IsRefLikeType || context.Compilation.GetTypesByMetadataName("System.IDisposable").FirstOrDefault(static candidate => HelperFacts.IsFrameworkType(candidate, "System.IDisposable")) is not { } disposableType)
                return;

            if (structSymbol.DeclaringSyntaxReferences.Length > 1 && HelperFacts.FirstDeclaration(structSymbol, context.Compilation, context.CancellationToken)?.GetSyntax(context.CancellationToken) != structDeclaration)
                return;

            if (structSymbol.AllInterfaces.Any(item => SymbolEqualityComparer.Default.Equals(item, disposableType)))
                return;

            var disposeMethod = structSymbol.GetMembers("Dispose").OfType<IMethodSymbol>().FirstOrDefault(method => method.DeclaredAccessibility == Accessibility.Public && !method.IsStatic && !method.IsVararg && method.Arity == 0 && method.ReturnsVoid && method.Parameters.Length == 0);
            if (disposeMethod != null)
                context.ReportDiagnostic(Diagnostic.Create(Rule, structDeclaration.Identifier.GetLocation(), structDeclaration.Identifier.ValueText));
        }
    }
}