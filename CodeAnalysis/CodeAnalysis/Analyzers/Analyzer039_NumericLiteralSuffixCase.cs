using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Requires the type suffix of a numeric literal to be written in uppercase.
    /// </summary>
    /// <remarks>
    ///     The suffix spells a type, and every type name in the source is written in the case that the type
    ///     declares. The case of the suffix letters is otherwise meaningless, so a single case keeps the
    ///     spelling consistent and avoids the easily confused <c>0l</c> and <c>0L</c>.
    ///     A hexadecimal literal shares the letters <c>a</c> to <c>f</c> with the floating-point and decimal
    ///     suffixes, so those suffixes are only recognized in a literal without a radix prefix.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer039_NumericLiteralSuffixCase : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The identifier of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "039";

        /// <summary>
        ///     The title of the rule.
        /// </summary>
        private static readonly LocalizableString Title = "Numeric literal suffix must be uppercase";

        /// <summary>
        ///     The message of the rule; the placeholder is the suffix as it is written.
        /// </summary>
        private static readonly LocalizableString MessageFormat = "Numeric literal suffix '{0}' must be uppercase";

        /// <summary>
        ///     Flags a numeric literal whose type suffix is not written in uppercase.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule = new(DIAGNOSTIC_ID, Title, MessageFormat, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Gets the rule reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        /// <summary>
        ///     Registers the numeric literal callback.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeLiteral, SyntaxKind.NumericLiteralExpression);
        }

        /// <summary>
        ///     Reports a numeric literal whose suffix contains a lowercase letter.
        /// </summary>
        /// <param name="context">The syntax context of the literal.</param>
        private static void AnalyzeLiteral(SyntaxNodeAnalysisContext context)
        {
            var literal = (LiteralExpressionSyntax)context.Node;
            var text = literal.Token.Text;
            if (!TryGetSuffix(text, out var suffix) || !HasLowercase(suffix))
                return;

            var start = literal.Token.SpanStart + text.Length - suffix.Length;
            context.ReportDiagnostic(Diagnostic.Create(Rule, Location.Create(literal.SyntaxTree, new TextSpan(start, suffix.Length)), suffix));
        }

        /// <summary>
        ///     Gets the type suffix of a numeric literal.
        /// </summary>
        /// <param name="text">The text of the literal.</param>
        /// <param name="suffix">The suffix that the literal carries.</param>
        /// <returns>
        ///     <see langword="true" /> when the literal carries a suffix; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     The unsigned and long suffixes cannot be spelled by a digit of a prefixed literal, so they are
        ///     recognized in every spelling. The floating-point and decimal suffixes share their letters with
        ///     the hexadecimal digits, so they are only recognized in a literal without a radix prefix.
        /// </remarks>
        private static bool TryGetSuffix(string text, out string suffix)
        {
            suffix = string.Empty;
            if (text.Length == 0)
                return false;

            var last = text[text.Length - 1];
            if ("uUlL".IndexOf(last) >= 0)
            {
                var length = text.Length > 1 && "uUlL".IndexOf(text[text.Length - 2]) >= 0 ? 2 : 1;
                suffix = text.Substring(text.Length - length, length);
                return true;
            }

            if ("fFdDmM".IndexOf(last) < 0)
                return false;

            var prefixed = text.Length > 1 && I32.FromCharUnchecked(text[0]) == I32.FromCharUnchecked('0') && (I32.FromCharUnchecked(text[1]) == I32.FromCharUnchecked('x') || I32.FromCharUnchecked(text[1]) == I32.FromCharUnchecked('X') || I32.FromCharUnchecked(text[1]) == I32.FromCharUnchecked('b') || I32.FromCharUnchecked(text[1]) == I32.FromCharUnchecked('B'));
            if (prefixed)
                return false;

            suffix = text.Substring(text.Length - 1, 1);
            return true;
        }

        /// <summary>
        ///     Determines whether the text contains a lowercase letter.
        /// </summary>
        /// <param name="text">The text to inspect.</param>
        /// <returns><see langword="true" /> when a lowercase letter is found; otherwise, <see langword="false" />.</returns>
        private static bool HasLowercase(string text)
        {
            foreach (var character in text)
            {
                if (I32.FromCharUnchecked(character) >= I32.FromCharUnchecked('a') && I32.FromCharUnchecked(character) <= I32.FromCharUnchecked('z'))
                    return true;
            }

            return false;
        }
    }
}