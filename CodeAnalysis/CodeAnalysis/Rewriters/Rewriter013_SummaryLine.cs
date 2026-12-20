using System;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Expands each matching single-line XML summary element into the multi-line documentation style.
    /// </summary>
    /// <remarks>
    ///     Every matching summary element inside a documentation comment is changed, even when other XML
    ///     elements follow it in the same comment. The rewriter keeps the documentation prefix, indentation,
    ///     XML content, trailing whitespace, and source line ending. Other documentation elements and ordinary
    ///     comments are left unchanged.
    /// </remarks>
    internal sealed class Rewriter013_SummaryLine : CSharpSyntaxRewriter
    {
        /// <summary>
        ///     Matches one documentation line whose whole content is a single-line summary element.
        /// </summary>
        /// <remarks>
        ///     The pattern is anchored to the start of a line and keeps the line prefix, the summary content,
        ///     the trailing whitespace, and the line ending as named groups so the replacement can rebuild
        ///     the surrounding text exactly.
        /// </remarks>
        private static readonly Regex Pattern = new(@"(?:^|(?<=\r))(?<prefix>[ \t]*///[ \t]*)<summary>(?<content>[^\r\n]*?)</summary>(?<suffix>[ \t]*)(?<lineEnding>\r\n|\n|\r|$)", RegexOptions.CultureInvariant | RegexOptions.Multiline);

        /// <summary>
        ///     Initializes a new instance that visits documentation comments.
        /// </summary>
        public Rewriter013_SummaryLine() : base(true)
        {
        }

        /// <summary>
        ///     Expands every single-line summary element in a documentation comment when it matches the supported shape.
        /// </summary>
        /// <param name="trivia">The trivia to rewrite.</param>
        /// <returns>The expanded documentation comment, or the original trivia.</returns>
        public override SyntaxTrivia VisitTrivia(SyntaxTrivia trivia)
        {
            if (!IsDocumentationComment(trivia))
                return base.VisitTrivia(trivia);

            var text = trivia.ToFullString();
            if (!Pattern.IsMatch(text))
                return trivia;

            var structure = trivia.GetStructure();
            if (structure == null)
            {
                var source = trivia.Token.LeadingTrivia;
                var start = source.IndexOf(trivia);
                while (start > 0 && (source[start.WrappingSub(1)].IsKind(SyntaxKind.WhitespaceTrivia) || source[start.WrappingSub(1)].IsKind(SyntaxKind.EndOfLineTrivia) || IsDocumentationComment(source[start.WrappingSub(1)])))
                    start = start.WrappingSub(1);

                var prefix = string.Concat(source.Skip(start).TakeWhile(item => item != trivia).Select(static item => item.ToFullString()));
                structure = SyntaxFactory.ParseLeadingTrivia(prefix + text).LastOrDefault(static item => item.HasStructure).GetStructure();
            }

            if (structure == null)
                return trivia;

            var offset = structure.FullSpan.End.WrappingSub(text.Length);
            var replacement = Pattern.Replace(text, match =>
            {
                var position = offset.WrappingAdd(match.Index).WrappingAdd(match.Groups["prefix"].Length);
                return structure.DescendantNodes().OfType<XmlElementSyntax>().Any(element => element.SpanStart == position && element.Span.End == offset.WrappingAdd(match.Groups["suffix"].Index) && element.StartTag.Name.LocalName.ValueText == "summary") ? RewriteMatch(trivia, match) : match.Value;
            });
            return replacement == text ? trivia : SyntaxFactory.ParseLeadingTrivia(replacement)[0];
        }

        /// <summary>
        ///     Determines whether the trivia carries a single-line documentation comment.
        /// </summary>
        /// <param name="trivia">The trivia to classify.</param>
        /// <returns>
        ///     <see langword="true" /> when the trivia is a <c>///</c> documentation comment; otherwise,
        ///     <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     A syntax tree whose <see cref="DocumentationMode" /> is <see cref="DocumentationMode.None" /> lexes a <c>///</c>
        ///     line as an
        ///     ordinary single-line comment, so the trivia kind alone does not identify a documentation
        ///     comment. The text therefore also accepts a single-line comment that starts with exactly
        ///     three slashes; a comment that starts with four slashes is an ordinary comment by language rule.
        /// </remarks>
        private static bool IsDocumentationComment(SyntaxTrivia trivia)
        {
            if (trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia))
                return true;

            var text = trivia.ToFullString();
            return trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) && text.StartsWith("///", StringComparison.Ordinal) && !text.StartsWith("////", StringComparison.Ordinal);
        }

        /// <summary>
        ///     Creates the multi-line form of one summary element.
        /// </summary>
        /// <param name="trivia">The containing documentation comment.</param>
        /// <param name="match">The summary element match.</param>
        /// <returns>The replacement text.</returns>
        private static string RewriteMatch(SyntaxTrivia trivia, Match match)
        {
            var prefix = match.Groups["prefix"].Value;
            var content = match.Groups["content"].Value;
            var suffix = match.Groups["suffix"].Value;
            var lineEnding = match.Groups["lineEnding"].Value;
            var innerLineEnding = lineEnding;
            if (innerLineEnding.Length == 0)
            {
                var source = trivia.SyntaxTree!.GetText();
                var line = source.Lines.GetLineFromPosition(trivia.SpanStart);
                innerLineEnding = source.ToString(line.SpanIncludingLineBreak).Substring(line.Span.Length);
                if (innerLineEnding.Length == 0)
                    innerLineEnding = TriviaHelpers.GetLineEnding(trivia.Token.Parent!);
            }

            var linePrefix = match.Index == 0 ? GetIndentation(trivia) + prefix : prefix;
            return prefix + "<summary>" + innerLineEnding + linePrefix + "    " + content + innerLineEnding + linePrefix + "</summary>" + suffix + lineEnding;
        }

        /// <summary>
        ///     Gets the whitespace before a documentation comment on its source line.
        /// </summary>
        /// <param name="trivia">The documentation comment trivia.</param>
        /// <returns>The source indentation, or an empty string when the source is unavailable.</returns>
        private static string GetIndentation(SyntaxTrivia trivia)
        {
            var indentation = string.Empty;
            foreach (var current in trivia.Token.LeadingTrivia)
            {
                if (current.SpanStart >= trivia.SpanStart)
                    break;

                if (current.IsKind(SyntaxKind.EndOfLineTrivia))
                    indentation = string.Empty;
                else if (current.IsKind(SyntaxKind.WhitespaceTrivia))
                    indentation += current.ToFullString();
                else
                    indentation = string.Empty;
            }

            return indentation;
        }
    }
}