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
    ///     Requires a struct that exposes a strongly typed <c>GetEnumerator()</c>
    ///     to implement <c>IIterable&lt;T&gt;</c>.
    /// </summary>
    /// <remarks>
    ///     The library marks an enumerable struct with the marker interface instead of the framework
    ///     enumerable interfaces, so a binding generator can discover the element type without the
    ///     boxing enumerator and the LINQ extension methods that those interfaces bring in. A struct
    ///     that can be enumerated must therefore carry the marker, and the marker also makes the
    ///     element type discoverable without inspecting the enumerator.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer014_StructGetEnumeratorMissingCollection : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The id of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "014";

        /// <summary>
        ///     The title of the rule.
        /// </summary>
        private static readonly LocalizableString Title = "Struct with GetEnumerator should implement IIterable<T>";

        /// <summary>
        ///     The message of the rule; the placeholders are the struct name and the inferred element type name.
        /// </summary>
        private static readonly LocalizableString MessageFormat = "Struct '{0}' has a GetEnumerator method but does not implement IIterable<{1}>";

        /// <summary>
        ///     Flags a struct with a typed <c>GetEnumerator()</c> but without <c>IIterable&lt;T&gt;</c>.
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
        ///     Reports a struct with a typed <c>GetEnumerator()</c> that does not implement
        ///     <c>IIterable&lt;T&gt;</c> for the inferred element type.
        /// </summary>
        /// <param name="context">The syntax context of the struct declaration.</param>
        /// <remarks>
        ///     An enumerator that returns an interface type is skipped, because such a method is a forwarding
        ///     member rather than evidence of a newly introduced collection. The expected element type is taken
        ///     from <c>IIterator&lt;T&gt;</c> when available, then from <c>IPtrIterator&lt;T&gt;</c>, and
        ///     otherwise from the <c>Current</c> property of an enumerator with a <c>MoveNext</c> method. A
        ///     <c>ref struct</c> is skipped when the language version or target framework does not support ref
        ///     struct interfaces, because such a type cannot implement the required interface there.
        /// </remarks>
        private static void AnalyzeStruct(SyntaxNodeAnalysisContext context)
        {
            var structDeclaration = (TypeDeclarationSyntax)context.Node;
            if (context.SemanticModel.GetDeclaredSymbol(structDeclaration) is not { } structSymbol)
                return;

            if (structSymbol.DeclaringSyntaxReferences.Length > 1 && HelperFacts.FirstDeclaration(structSymbol, context.Compilation, context.CancellationToken)?.GetSyntax(context.CancellationToken) != structDeclaration)
                return;

            if (structSymbol.IsRefLikeType && !SupportsRefStructInterfaces(structDeclaration))
                return;

            var getEnumeratorMethod = structSymbol.GetMembers("GetEnumerator").OfType<IMethodSymbol>().FirstOrDefault(method => method.DeclaredAccessibility == Accessibility.Public && !method.IsStatic && !method.IsVararg && method.Parameters.IsEmpty && !method.ReturnsVoid && method.ReturnType.TypeKind != TypeKind.Interface && method.TypeParameters.IsEmpty);
            if (getEnumeratorMethod == null)
                return;

            var elementType = InferElementType(getEnumeratorMethod.ReturnType, context);
            var iterableType = context.Compilation.GetTypeByMetadataName(SR.NATIVE_COLLECTIONS_NAMESPACE + ".IIterable`1");
            if (elementType == null || iterableType == null || elementType.TypeKind is TypeKind.Pointer or TypeKind.FunctionPointer || ((elementType.IsRefLikeType || elementType is ITypeParameterSymbol { AllowsRefLikeType: true }) && (!SupportsRefStructInterfaces(structDeclaration) || !iterableType.TypeParameters[0].AllowsRefLikeType)))
                return;

            foreach (var item in structSymbol.AllInterfaces)
            {
                if (SymbolEqualityComparer.Default.Equals(item.OriginalDefinition, iterableType) && context.Compilation.ClassifyConversion(item.TypeArguments[0], elementType).IsIdentity)
                    return;
            }

            var elementTypeName = elementType.ToMinimalDisplayString(context.SemanticModel, structDeclaration.SpanStart);
            context.ReportDiagnostic(Diagnostic.Create(Rule, structDeclaration.Identifier.GetLocation(), structDeclaration.Identifier.ValueText, elementTypeName));
        }

        /// <summary>
        ///     Determines whether the analyzed branch supports ref struct interfaces.
        /// </summary>
        /// <param name="structDeclaration">The declaration of the analyzed struct.</param>
        /// <returns>
        ///     <see langword="true" /> when a <c>ref struct</c> may implement an interface in the active target
        ///     framework branch; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     The feature was introduced in C# 13. Earlier language versions reject a <c>ref struct</c> with a base
        ///     list, so the required <c>IIterable&lt;T&gt;</c> cannot be implemented there. The library also only
        ///     enables that base list in its <c>NET9_0_OR_GREATER</c> branch; checking the symbol keeps the analyzer
        ///     aligned with the source branch selected for the analyzed target framework.
        /// </remarks>
        private static bool SupportsRefStructInterfaces(TypeDeclarationSyntax structDeclaration) => structDeclaration.SyntaxTree.Options is CSharpParseOptions options && options.LanguageVersion >= LanguageVersion.CSharp13 && options.PreprocessorSymbolNames.Contains("NET9_0_OR_GREATER", StringComparer.Ordinal);

        /// <summary>
        ///     Infers the element type produced by the given enumerator type.
        /// </summary>
        /// <param name="enumeratorType">The return type of the <c>GetEnumerator()</c> method.</param>
        /// <param name="context">
        ///     The context used to resolve <c>NativeCollections.IIterator&lt;T&gt;</c> and
        ///     <c>NativeCollections.IPtrIterator&lt;T&gt;</c>.
        /// </param>
        /// <returns>The inferred element type, or <see langword="null" /> when it cannot be determined.</returns>
        /// <remarks>
        ///     <c>IIterator&lt;T&gt;</c> is preferred, because the library's enumerators expose their
        ///     element type there even when the <c>Current</c> property is inherited from a base
        ///     enumerator. <c>IPtrIterator&lt;T&gt;</c> reports the element type behind a pointer
        ///     <c>Current</c> property, which cannot be used as a generic type argument. When neither
        ///     interface is present the type of the <c>Current</c> property is used.
        /// </remarks>
        private static ITypeSymbol? InferElementType(ITypeSymbol enumeratorType, SyntaxNodeAnalysisContext context)
        {
            var compilation = context.Compilation;
            var iteratorType = compilation.GetTypeByMetadataName(SR.NATIVE_COLLECTIONS_NAMESPACE + ".IIterator`1");
            if (iteratorType != null)
            {
                foreach (var item in enumeratorType.AllInterfaces)
                {
                    if (item.IsGenericType && item.TypeArguments.Length == 1 && SymbolEqualityComparer.Default.Equals(item.OriginalDefinition, iteratorType))
                        return item.TypeArguments[0];
                }
            }

            var pointerIteratorType = compilation.GetTypeByMetadataName(SR.NATIVE_COLLECTIONS_NAMESPACE + ".IPtrIterator`1");
            if (pointerIteratorType != null)
            {
                foreach (var item in enumeratorType.AllInterfaces)
                {
                    if (item.IsGenericType && item.TypeArguments.Length == 1 && SymbolEqualityComparer.Default.Equals(item.OriginalDefinition, pointerIteratorType))
                        return item.TypeArguments[0];
                }
            }

            IPropertySymbol? current = null;
            var canAdvance = false;
            for (var type = enumeratorType; type != null; type = type.BaseType)
            {
                if (current == null)
                {
                    var properties = type is ITypeParameterSymbol ? context.SemanticModel.LookupSymbols(context.Node.SpanStart, type, "Current") : type.GetMembers("Current");
                    foreach (var symbol in properties)
                    {
                        if (symbol is INamedTypeSymbol { Arity: > 0 } or IMethodSymbol { Arity: > 0 } || (symbol.DeclaredAccessibility != Accessibility.Public && !context.SemanticModel.IsAccessible(context.Node.SpanStart, symbol)))
                            continue;

                        if (symbol is not IPropertySymbol { IsStatic: false, GetMethod.DeclaredAccessibility: Accessibility.Public } property)
                            return null;

                        current = property;
                        break;
                    }
                }

                if (!canAdvance)
                {
                    var methods = type is ITypeParameterSymbol ? context.SemanticModel.LookupSymbols(context.Node.SpanStart, type, "MoveNext") : type.GetMembers("MoveNext");
                    foreach (var symbol in methods)
                    {
                        if (symbol is INamedTypeSymbol { Arity: > 0 } or IMethodSymbol { Arity: > 0 } or IMethodSymbol { IsVararg: true } or IMethodSymbol { Parameters.Length: > 0 } || (symbol.DeclaredAccessibility != Accessibility.Public && !context.SemanticModel.IsAccessible(context.Node.SpanStart, symbol)))
                            continue;

                        if (symbol is not IMethodSymbol { DeclaredAccessibility: Accessibility.Public, IsStatic: false, ReturnType.SpecialType: SpecialType.System_Boolean })
                            return null;

                        canAdvance = true;
                        break;
                    }
                }

                if (current != null && canAdvance)
                    return current.Type;
            }

            return null;
        }
    }
}