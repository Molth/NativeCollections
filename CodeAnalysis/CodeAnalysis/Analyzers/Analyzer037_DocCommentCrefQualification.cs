using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Requires the <c>cref</c> attribute of a documentation comment to name its target without
    ///     a namespace qualification.
    /// </summary>
    /// <remarks>
    ///     A cref is resolved against the documentation context, so the namespace is redundant at the
    ///     declaration site and hides the type or member name that the reader is looking for. Member
    ///     and nested-type qualifications stay allowed, because they are part of the target name rather
    ///     than of its namespace. The prefix that the compiler accepts in front of a cref identifier
    ///     (for example <c>T:</c>) is ignored when the qualification is checked.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer037_DocCommentCrefQualification : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The identifier of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "037";

        /// <summary>
        ///     The title of the rule.
        /// </summary>
        private static readonly LocalizableString Title = "Documentation comment cref is namespace-qualified";

        /// <summary>
        ///     The message of the rule, formatted with the namespace prefix that the cref writes.
        /// </summary>
        private static readonly LocalizableString MessageFormat = "Remove the namespace qualification '{0}' from the cref";

        /// <summary>
        ///     Flags a cref attribute whose target is written with a namespace qualification.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule = new(DIAGNOSTIC_ID, Title, MessageFormat, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Gets the rule reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        /// <summary>
        ///     Registers the cref attribute callback.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSemanticModelAction(AnalyzeDocumentationComments);
        }

        /// <summary>
        ///     Reports namespace-qualified crefs in the structured trivia of the syntax tree.
        /// </summary>
        /// <param name="context">The semantic model context of the compilation unit.</param>
        private static void AnalyzeDocumentationComments(SemanticModelAnalysisContext context)
        {
            var root = context.SemanticModel.SyntaxTree.GetRoot(context.CancellationToken);
            foreach (var trivia in root.DescendantTrivia(descendIntoTrivia: true))
            {
                if (trivia.GetStructure() is not DocumentationCommentTriviaSyntax documentation)
                    continue;

                foreach (var attribute in documentation.DescendantNodes().OfType<XmlCrefAttributeSyntax>())
                    AnalyzeCrefAttribute(context, context.SemanticModel, attribute.Cref.ToFullString(), attribute.GetLocation());
            }
        }

        /// <summary>
        ///     Reports the cref when its leading name resolves to a namespace.
        /// </summary>
        /// <param name="context">The semantic model context of the compilation unit.</param>
        /// <param name="semanticModel">The semantic model that resolves the cref.</param>
        /// <param name="text">The text of the cref attribute.</param>
        /// <param name="location">The location of the cref attribute.</param>
        /// <remarks>
        ///     Only the first name of the cref is bound, because a namespace qualification always starts
        ///     with a namespace name. A name that resolves to a type or to a member is the start of a
        ///     nested-type or member path, which the rule allows.
        /// </remarks>
        private static void AnalyzeCrefAttribute(SemanticModelAnalysisContext context, SemanticModel semanticModel, string text, Location location)
        {
            if (text.Length > 2 && text[1] is ':')
                text = text.Substring(2);

            if (text.StartsWith("global::", StringComparison.Ordinal))
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule, location, "global"));
                return;
            }

            var separator = text.IndexOf('.');
            if (separator <= 0)
                return;

            var first = text.Substring(0, separator);
            if (!first.Any(static character => character.Equals('{') || character.Equals('(')) && IsNamespace(semanticModel, location.SourceSpan.Start, first))
                context.ReportDiagnostic(Diagnostic.Create(Rule, location, first));
        }

        /// <summary>
        ///     Determines whether a name resolves to a namespace at a position.
        /// </summary>
        /// <param name="semanticModel">The semantic model that resolves the cref.</param>
        /// <param name="position">The position of the cref in the syntax tree.</param>
        /// <param name="name">The leading name of the cref.</param>
        /// <returns><see langword="true" /> when the name resolves to a namespace; otherwise, <see langword="false" />.</returns>
        private static bool IsNamespace(SemanticModel semanticModel, int position, string name)
        {
            foreach (var symbol in semanticModel.LookupNamespacesAndTypes(position, name: name))
            {
                if (symbol is INamespaceSymbol)
                    return true;
            }

            return false;
        }
    }
}