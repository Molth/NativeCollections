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
    ///     Requires the <c>&lt;param&gt;</c> and <c>&lt;typeparam&gt;</c> elements of a documentation
    ///     comment to follow the order of the declaration, with the type parameters below the parameters.
    /// </summary>
    /// <remarks>
    ///     The tags read as a list of the declaration's parameters and type parameters, so a reader can match
    ///     each tag to its element by position. The type parameters follow the parameters, because the
    ///     parameters describe the call and the type parameters describe its generic arguments. A comment
    ///     that reorders the tags breaks that reading order, so the analyzer reports the declaration and
    ///     leaves the tag text unchanged.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer033_DocCommentParameterOrder : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The prefix shared by the three rules of this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "033";

        /// <summary>
        ///     The title of <c>DESIGN033_1</c>.
        /// </summary>
        private static readonly LocalizableString Title001 = "Param tags are not in parameter order";

        /// <summary>
        ///     The message of <c>DESIGN033_1</c>.
        /// </summary>
        private static readonly LocalizableString MessageFormat001 = "Move the <param> elements into the order of the parameters";

        /// <summary>
        ///     Flags a documentation comment whose <c>&lt;param&gt;</c> elements follow a different order.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule001 = new(DIAGNOSTIC_ID + "_1", Title001, MessageFormat001, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     The title of <c>DESIGN033_2</c>.
        /// </summary>
        private static readonly LocalizableString Title002 = "Typeparam tags are not in type parameter order";

        /// <summary>
        ///     The message of <c>DESIGN033_2</c>.
        /// </summary>
        private static readonly LocalizableString MessageFormat002 = "Move the <typeparam> elements into the order of the type parameters";

        /// <summary>
        ///     Flags a documentation comment whose <c>&lt;typeparam&gt;</c> elements follow a different order.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule002 = new(DIAGNOSTIC_ID + "_2", Title002, MessageFormat002, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     The title of <c>DESIGN033_3</c>.
        /// </summary>
        private static readonly LocalizableString Title003 = "Typeparam tags are above the param tags";

        /// <summary>
        ///     The message of <c>DESIGN033_3</c>.
        /// </summary>
        private static readonly LocalizableString MessageFormat003 = "Move the <typeparam> elements below the <param> elements";

        /// <summary>
        ///     Flags a documentation comment whose <c>&lt;typeparam&gt;</c> elements precede a <c>&lt;param&gt;</c> element.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule003 = new(DIAGNOSTIC_ID + "_3", Title003, MessageFormat003, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Gets the three rules reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule001, Rule002, Rule003];

        /// <summary>
        ///     Registers the declaration callbacks.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeDeclaration, SyntaxKind.MethodDeclaration, SyntaxKind.ConstructorDeclaration, SyntaxKind.OperatorDeclaration, SyntaxKind.ConversionOperatorDeclaration, SyntaxKind.IndexerDeclaration, SyntaxKind.DelegateDeclaration, SyntaxKind.ClassDeclaration, SyntaxKind.StructDeclaration, SyntaxKind.InterfaceDeclaration, SyntaxKind.RecordDeclaration, SyntaxKind.RecordStructDeclaration);
        }

        /// <summary>
        ///     Reports the tag lists of a declaration that do not follow the declaration order.
        /// </summary>
        /// <param name="context">The syntax context of the declaration.</param>
        /// <remarks>
        ///     A declaration without a documentation comment, or with fewer than two documented elements,
        ///     cannot be out of order, so it is skipped.
        /// </remarks>
        private static void AnalyzeDeclaration(SyntaxNodeAnalysisContext context)
        {
            var node = context.Node;
            var documentation = SyntaxHelpers.DocumentationContent(node.GetFirstToken()).ToList();
            if (documentation.Count == 0)
                return;

            var parameterNames = GetParameterNames(node);
            if (parameterNames.Count > 1 && !IsOrdered(GetDocumentedNames(documentation, "param"), parameterNames))
                context.ReportDiagnostic(Diagnostic.Create(Rule001, GetIdentifierLocation(node) ?? node.GetLocation()));

            var typeParameterNames = GetTypeParameterNames(node);
            if (typeParameterNames.Count > 1 && !IsOrdered(GetDocumentedNames(documentation, "typeparam"), typeParameterNames))
                context.ReportDiagnostic(Diagnostic.Create(Rule002, GetIdentifierLocation(node) ?? node.GetLocation()));

            var firstTypeparamIndex = documentation.FindIndex(static item => GetTagName(item) == "typeparam");
            if (firstTypeparamIndex >= 0 && firstTypeparamIndex < documentation.FindLastIndex(static item => GetTagName(item) == "param"))
                context.ReportDiagnostic(Diagnostic.Create(Rule003, GetIdentifierLocation(node) ?? node.GetLocation()));
        }

        /// <summary>
        ///     Gets the documented names of a tag in the order in which they appear.
        /// </summary>
        /// <param name="documentation">The documentation comment of the declaration.</param>
        /// <param name="tagName">The local name of the elements to read.</param>
        /// <returns>The documented names in comment order.</returns>
        private static List<string> GetDocumentedNames(List<XmlNodeSyntax> documentation, string tagName)
        {
            var names = new List<string>();
            foreach (var node in documentation)
            {
                var name = node switch
                {
                    XmlElementSyntax element when element.StartTag.Name.Prefix == null && element.StartTag.Name.LocalName.ValueText == tagName => GetNameAttribute(element.StartTag.Attributes),
                    XmlEmptyElementSyntax empty when empty.Name.Prefix == null && empty.Name.LocalName.ValueText == tagName => GetNameAttribute(empty.Attributes),
                    _ => null
                };

                if (name != null)
                    names.Add(name);
            }

            return names;
        }

        /// <summary>
        ///     Gets the local name of a top-level XML element.
        /// </summary>
        /// <param name="node">The XML node to inspect.</param>
        /// <returns>The local name, or <see langword="null" /> for other nodes.</returns>
        private static string? GetTagName(XmlNodeSyntax node) => node switch
        {
            XmlElementSyntax element when element.StartTag.Name.Prefix == null => element.StartTag.Name.LocalName.ValueText,
            XmlEmptyElementSyntax empty when empty.Name.Prefix == null => empty.Name.LocalName.ValueText,
            _ => null
        };

        /// <summary>
        ///     Gets the value of the <c>name</c> attribute of a tag.
        /// </summary>
        /// <param name="attributes">The attributes of the tag.</param>
        /// <returns>The documented name, or <see langword="null" /> when the tag has no name attribute.</returns>
        private static string? GetNameAttribute(SyntaxList<XmlAttributeSyntax> attributes)
        {
            foreach (var attribute in attributes)
            {
                if (attribute is XmlNameAttributeSyntax { Name.LocalName.ValueText: "name" } nameAttribute)
                    return nameAttribute.Identifier.Identifier.ValueText;
            }

            return null;
        }

        /// <summary>
        ///     Determines whether the documented names follow the declaration order.
        /// </summary>
        /// <param name="documented">The documented names in comment order.</param>
        /// <param name="declared">The declared names in declaration order.</param>
        /// <returns>
        ///     <see langword="true" /> when the shared names are in the same relative order; otherwise,
        ///     <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     A name that the declaration does not contain is ignored, so the compiler reports the unknown
        ///     name and this analyzer reports only the ordering of the documented subset.
        /// </remarks>
        private static bool IsOrdered(List<string> documented, List<string> declared)
        {
            var previous = -1;
            foreach (var name in documented)
            {
                var index = declared.IndexOf(name);
                if (index < 0)
                    continue;

                if (index < previous)
                    return false;

                previous = index;
            }

            return true;
        }

        /// <summary>
        ///     Gets the parameter names of a declaration in declaration order.
        /// </summary>
        /// <param name="node">The declaration node.</param>
        /// <returns>The parameter names, or an empty list when the declaration has no parameter list.</returns>
        private static List<string> GetParameterNames(SyntaxNode node)
        {
            BaseParameterListSyntax? parameterList = node switch
            {
                TypeDeclarationSyntax type => type.ParameterList,
                MethodDeclarationSyntax method => method.ParameterList,
                ConstructorDeclarationSyntax constructor => constructor.ParameterList,
                OperatorDeclarationSyntax operatorDeclaration => operatorDeclaration.ParameterList,
                ConversionOperatorDeclarationSyntax conversion => conversion.ParameterList,
                IndexerDeclarationSyntax indexer => indexer.ParameterList,
                DelegateDeclarationSyntax delegateDeclaration => delegateDeclaration.ParameterList,
                _ => null
            };

            return parameterList == null ? [] : parameterList.Parameters.Select(static parameter => parameter.Identifier.ValueText).ToList();
        }

        /// <summary>
        ///     Gets the type parameter names of a declaration in declaration order.
        /// </summary>
        /// <param name="node">The declaration node.</param>
        /// <returns>The type parameter names, or an empty list when the declaration has no type parameter list.</returns>
        private static List<string> GetTypeParameterNames(SyntaxNode node)
        {
            var typeParameterList = node switch
            {
                TypeDeclarationSyntax typeDeclaration => typeDeclaration.TypeParameterList,
                DelegateDeclarationSyntax delegateDeclaration => delegateDeclaration.TypeParameterList,
                MethodDeclarationSyntax method => method.TypeParameterList,
                _ => null
            };

            return typeParameterList == null ? [] : typeParameterList.Parameters.Select(static parameter => parameter.Identifier.ValueText).ToList();
        }

        /// <summary>
        ///     Gets the location of the name of a declaration.
        /// </summary>
        /// <param name="node">The declaration node.</param>
        /// <returns>The location of the declared name, or <see langword="null" /> when the shape is not recognized.</returns>
        private static Location? GetIdentifierLocation(SyntaxNode node) => node switch
        {
            BaseTypeDeclarationSyntax type => type.Identifier.GetLocation(),
            DelegateDeclarationSyntax delegateDeclaration => delegateDeclaration.Identifier.GetLocation(),
            MethodDeclarationSyntax method => method.Identifier.GetLocation(),
            ConstructorDeclarationSyntax constructor => constructor.Identifier.GetLocation(),
            OperatorDeclarationSyntax operatorDeclaration => operatorDeclaration.OperatorToken.GetLocation(),
            ConversionOperatorDeclarationSyntax conversion => conversion.Type.GetLocation(),
            IndexerDeclarationSyntax indexer => indexer.ThisKeyword.GetLocation(),
            _ => null
        };
    }
}