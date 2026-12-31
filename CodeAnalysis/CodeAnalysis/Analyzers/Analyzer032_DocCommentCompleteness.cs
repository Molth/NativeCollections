using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Requires each documentable source declaration to carry the required documentation elements.
    /// </summary>
    /// <remarks>
    ///     A complete comment contains a <c>&lt;summary&gt;</c> element and documents every parameter, every
    ///     type parameter and, for a non-obsolete value-returning method or operator, the returned value.
    ///     This analyzer checks element presence, not ordering; ordering is checked separately. The check
    ///     runs on the declared symbol, so a partial declaration is documented once across its parts, and
    ///     implicitly declared members are not reported.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer032_DocCommentCompleteness : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The prefix shared by the five rules of this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "032";

        /// <summary>
        ///     The title of <c>DESIGN032_1</c>.
        /// </summary>
        private static readonly LocalizableString Title001 = "Member is missing a documentation comment";

        /// <summary>
        ///     The message of <c>DESIGN032_1</c>; the placeholder is the member name.
        /// </summary>
        private static readonly LocalizableString MessageFormat001 = "Member '{0}' has no documentation comment";

        /// <summary>
        ///     Flags a documentable member without any documentation comment.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule001 = new(DIAGNOSTIC_ID + "_1", Title001, MessageFormat001, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     The title of <c>DESIGN032_2</c>.
        /// </summary>
        private static readonly LocalizableString Title002 = "Documentation comment is missing the summary";

        /// <summary>
        ///     The message of <c>DESIGN032_2</c>; the placeholder is the member name.
        /// </summary>
        private static readonly LocalizableString MessageFormat002 = "Member '{0}' has no <summary> element";

        /// <summary>
        ///     Flags a documentation comment without a <c>&lt;summary&gt;</c> element.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule002 = new(DIAGNOSTIC_ID + "_2", Title002, MessageFormat002, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     The title of <c>DESIGN032_3</c>.
        /// </summary>
        private static readonly LocalizableString Title003 = "Documentation comment is missing a parameter";

        /// <summary>
        ///     The message of <c>DESIGN032_3</c>; the placeholders are the member name and the parameter name.
        /// </summary>
        private static readonly LocalizableString MessageFormat003 = "Member '{0}' has no <param> element for parameter '{1}'";

        /// <summary>
        ///     Flags a parameter without a <c>&lt;param&gt;</c> element.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule003 = new(DIAGNOSTIC_ID + "_3", Title003, MessageFormat003, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     The title of <c>DESIGN032_4</c>.
        /// </summary>
        private static readonly LocalizableString Title004 = "Documentation comment is missing a type parameter";

        /// <summary>
        ///     The message of <c>DESIGN032_4</c>; the placeholders are the member name and the type parameter name.
        /// </summary>
        private static readonly LocalizableString MessageFormat004 = "Member '{0}' has no <typeparam> element for type parameter '{1}'";

        /// <summary>
        ///     Flags a type parameter without a <c>&lt;typeparam&gt;</c> element.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule004 = new(DIAGNOSTIC_ID + "_4", Title004, MessageFormat004, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     The title of <c>DESIGN032_5</c>.
        /// </summary>
        private static readonly LocalizableString Title005 = "Documentation comment is missing the return value";

        /// <summary>
        ///     The message of <c>DESIGN032_5</c>; the placeholder is the member name.
        /// </summary>
        private static readonly LocalizableString MessageFormat005 = "Member '{0}' has no <returns> element";

        /// <summary>
        ///     Flags a non-obsolete value-returning method or operator without a <c>&lt;returns&gt;</c>
        ///     element.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule005 = new(DIAGNOSTIC_ID + "_5", Title005, MessageFormat005, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Gets the five rules reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule001, Rule002, Rule003, Rule004, Rule005];

        /// <summary>
        ///     Registers the symbol callback.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSymbolAction(AnalyzeSymbol, SymbolKind.NamedType, SymbolKind.Method, SymbolKind.Property, SymbolKind.Field, SymbolKind.Event);
        }

        /// <summary>
        ///     Reports the missing parts of the documentation comment of one member.
        /// </summary>
        /// <param name="context">The symbol context of the declaration.</param>
        /// <remarks>
        ///     The documentation comment of the symbol is parsed once, so the check does not depend on the
        ///     trivia of a single declaration and a partial type is documented across all of its parts. A
        ///     compilation that does not parse documentation has no symbol documentation to inspect, so
        ///     the analysis is skipped for it.
        /// </remarks>
        private static void AnalyzeSymbol(SymbolAnalysisContext context)
        {
            var symbol = context.Symbol is IMethodSymbol { MethodKind: MethodKind.Constructor, PartialDefinitionPart: { } definition } ? definition : context.Symbol;
            if (symbol.IsImplicitlyDeclared || symbol.DeclaringSyntaxReferences.Length == 0 || !IsDocumentable(symbol))
                return;

            if (symbol is IMethodSymbol { PartialDefinitionPart: not null } or IPropertySymbol { PartialDefinitionPart: not null } or IEventSymbol { PartialDefinitionPart: not null })
                return;

            if ((symbol is IMethodSymbol { MethodKind: MethodKind.Constructor } && symbol.DeclaringSyntaxReferences[0].GetSyntax(context.CancellationToken) is TypeDeclarationSyntax) || (symbol is IPropertySymbol && symbol.DeclaringSyntaxReferences[0].GetSyntax(context.CancellationToken) is ParameterSyntax))
                return;

            if (symbol.DeclaringSyntaxReferences.All(static reference => reference.SyntaxTree.Options.DocumentationMode == DocumentationMode.None))
                return;

            var tree = HelperFacts.FirstDeclaration(symbol, context.Compilation, context.CancellationToken)?.SyntaxTree;
            var location = symbol.Locations.FirstOrDefault(item => item.IsInSource && item.SourceTree == tree);
            if (location == null)
                return;

            if (symbol.GetDocumentationCommentXml(expandIncludes: true, cancellationToken: context.CancellationToken) is not { Length: > 0 } xml)
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule001, location, GetDisplayName(symbol)));
                return;
            }

            XElement member;
            try
            {
                member = XElement.Parse(xml);
            }
            catch (XmlException)
            {
                return;
            }

            var displayName = GetDisplayName(symbol);
            if (member.Element("summary") == null)
                context.ReportDiagnostic(Diagnostic.Create(Rule002, location, displayName));

            var documentedParameters = GetDocumentedNames(member, "param");
            foreach (var parameter in GetParameters(symbol))
            {
                if (!documentedParameters.Contains(parameter.Name))
                    context.ReportDiagnostic(Diagnostic.Create(Rule003, location, displayName, parameter.Name));
            }

            var documentedTypeParameters = GetDocumentedNames(member, "typeparam");
            foreach (var typeParameter in GetTypeParameters(symbol))
            {
                if (!documentedTypeParameters.Contains(typeParameter.Name))
                    context.ReportDiagnostic(Diagnostic.Create(Rule004, location, displayName, typeParameter.Name));
            }

            if (RequiresReturns(symbol) && !IsObsolete(symbol, context.Compilation) && member.Element("returns") == null)
                context.ReportDiagnostic(Diagnostic.Create(Rule005, location, displayName));
        }

        /// <summary>
        ///     Determines whether a symbol is a member that must carry a documentation comment.
        /// </summary>
        /// <param name="symbol">The declared symbol.</param>
        /// <returns><see langword="true" /> when the declaration requires documentation; otherwise, <see langword="false" />.</returns>
        /// <remarks>
        ///     Namespaces, parameters, local functions, anonymous functions and property or event accessors
        ///     are not members of a type, so they are exempt from the rule.
        /// </remarks>
        private static bool IsDocumentable(ISymbol symbol) => symbol switch
        {
            INamedTypeSymbol type => type.TypeKind is TypeKind.Class or TypeKind.Struct or TypeKind.Interface or TypeKind.Enum or TypeKind.Delegate,
            IMethodSymbol method => method.MethodKind is MethodKind.Ordinary or MethodKind.Constructor or MethodKind.StaticConstructor or MethodKind.Destructor or MethodKind.UserDefinedOperator or MethodKind.Conversion or MethodKind.ExplicitInterfaceImplementation,
            IPropertySymbol or IFieldSymbol or IEventSymbol => true,
            _ => false
        };

        /// <summary>
        ///     Gets the parameters that the documentation comment must describe.
        /// </summary>
        /// <param name="symbol">The declared symbol.</param>
        /// <returns>The parameters of a method, an indexer, a delegate type or a primary constructor; otherwise, an empty array.</returns>
        private static ImmutableArray<IParameterSymbol> GetParameters(ISymbol symbol) => symbol switch
        {
            IMethodSymbol method => method.Parameters,
            IPropertySymbol property => property.Parameters,
            INamedTypeSymbol { TypeKind: TypeKind.Delegate, DelegateInvokeMethod: { } invoke } => invoke.Parameters,
            INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct } type => type.InstanceConstructors.FirstOrDefault(static constructor => !constructor.IsImplicitlyDeclared && constructor.Parameters.Length > 0 && constructor.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is TypeDeclarationSyntax)?.Parameters ?? [],
            _ => []
        };

        /// <summary>
        ///     Gets the type parameters that the documentation comment must describe.
        /// </summary>
        /// <param name="symbol">The declared symbol.</param>
        /// <returns>The type parameters of a generic type or method; otherwise, an empty array.</returns>
        private static ImmutableArray<ITypeParameterSymbol> GetTypeParameters(ISymbol symbol) => symbol switch
        {
            INamedTypeSymbol type => type.TypeParameters,
            IMethodSymbol method => method.TypeParameters,
            _ => []
        };

        /// <summary>
        ///     Determines whether a symbol documents a returned value.
        /// </summary>
        /// <param name="symbol">The declared symbol.</param>
        /// <returns><see langword="true" /> when the member returns a value; otherwise, <see langword="false" />.</returns>
        /// <remarks>
        ///     Only methods and operators document a returned value. A property documents it with
        ///     <c>&lt;value&gt;</c>, an indexer describes it in the summary, and a delegate describes
        ///     it with its signature.
        /// </remarks>
        private static bool RequiresReturns(ISymbol symbol) => symbol is IMethodSymbol { ReturnsVoid: false } method && method.MethodKind is MethodKind.Ordinary or MethodKind.ExplicitInterfaceImplementation or MethodKind.UserDefinedOperator or MethodKind.Conversion;

        /// <summary>
        ///     Determines whether a symbol is obsolete.
        /// </summary>
        /// <param name="symbol">The declared symbol.</param>
        /// <param name="compilation">The compilation providing the obsolete attribute.</param>
        /// <returns>
        ///     <see langword="true" /> when the member carries <see cref="ObsoleteAttribute" />; otherwise,
        ///     <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     An obsolete member is kept for compatibility and typically throws instead of returning a
        ///     value, so the documentation convention describes its summary and exception without a
        ///     returned value.
        /// </remarks>
        private static bool IsObsolete(ISymbol symbol, Compilation compilation) => symbol.GetAttributes().Any(attribute => attribute.AttributeClass is { } type && SymbolEqualityComparer.Default.Equals(type, compilation.GetTypeByMetadataName("System.ObsoleteAttribute")));

        /// <summary>
        ///     Gets the names of the elements of a documentation comment that carry a <c>name</c> attribute.
        /// </summary>
        /// <param name="member">The <c>member</c> element of the documentation comment.</param>
        /// <param name="tagName">The local name of the elements to read.</param>
        /// <returns>The documented names.</returns>
        private static HashSet<string> GetDocumentedNames(XElement member, string tagName)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var element in member.Elements(tagName))
            {
                if (element.Attribute("name")?.Value is { Length: > 0 } name)
                {
                    if (name.IndexOf('\\') >= 0 && I32.FromCharUnchecked(name[0]) != I32.FromCharUnchecked('@') && SyntaxFactory.ParseToken(name) is { ContainsDiagnostics: false } token && token.IsKind(SyntaxKind.IdentifierToken) && token.Span.Length == name.Length)
                        name = token.ValueText;

                    names.Add(name);
                }
            }

            return names;
        }

        /// <summary>
        ///     Gets the name of a symbol for the diagnostic message.
        /// </summary>
        /// <param name="symbol">The declared symbol.</param>
        /// <returns>The name of the member, or the containing type name for a constructor or destructor.</returns>
        private static string GetDisplayName(ISymbol symbol) => symbol is IMethodSymbol { MethodKind: MethodKind.Constructor or MethodKind.StaticConstructor or MethodKind.Destructor } ? symbol.ContainingType.Name : symbol.Name;
    }
}