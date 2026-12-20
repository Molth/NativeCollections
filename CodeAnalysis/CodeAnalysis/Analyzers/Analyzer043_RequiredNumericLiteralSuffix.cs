using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Requires a numeric literal to carry the suffix of the type that it has in its context.
    /// </summary>
    /// <remarks>
    ///     A suffix states the type of a numeric literal at the literal itself. For an unsuffixed literal, the type in the
    ///     context is
    ///     used instead of the type of the token alone, so an integer literal that converts to <see cref="uint" />,
    ///     <see cref="long" /> or <see cref="ulong" /> has to carry the suffix of that type. Without the suffix the reader
    ///     has to derive the type from the surrounding declaration or overload, and the suffix is the only
    ///     spelling that keeps the type with the value.
    ///     <see cref="int" /> and the small and native-sized integral types have no suffix of their own, so a literal
    ///     of one of them is left as written. A hexadecimal or binary literal cannot spell the
    ///     floating-point and decimal suffixes, so those suffixes are only required where the spelling allows.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer043_RequiredNumericLiteralSuffix : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The id of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "043";

        /// <summary>
        ///     The title of the rule.
        /// </summary>
        private static readonly LocalizableString Title = "Numeric literal must carry its type suffix";

        /// <summary>
        ///     The message of the rule; the placeholders are the type and the suffix.
        /// </summary>
        private static readonly LocalizableString MessageFormat = "Numeric literal of type '{0}' must carry the '{1}' suffix";

        /// <summary>
        ///     Flags an unsuffixed numeric literal whose context type has a suffix that can be written.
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
        ///     Reports an unsuffixed numeric literal that a suffix of its context type can spell.
        /// </summary>
        /// <param name="context">The syntax context of the literal.</param>
        private static void AnalyzeLiteral(SyntaxNodeAnalysisContext context)
        {
            var literal = (LiteralExpressionSyntax)context.Node;
            var text = literal.Token.Text;
            if (LiteralFacts.HasLiteralSuffix(text) || IsUnsignedUnaryMinusLiteral(literal, context.SemanticModel, context.CancellationToken))
                return;

            if (context.SemanticModel.GetTypeInfo(literal, context.CancellationToken).ConvertedType is not INamedTypeSymbol type)
                return;

            var suffix = LiteralFacts.GetLiteralSuffix(type.SpecialType);
            if (suffix == null || (IsPrefixed(text) && suffix is "F" or "D" or "M"))
                return;

            context.ReportDiagnostic(Diagnostic.Create(Rule, literal.GetLocation(), type.ToDisplayString(), suffix));
        }

        /// <summary>
        ///     Determines whether the literal has a hexadecimal or binary prefix.
        /// </summary>
        /// <param name="text">The text of the literal.</param>
        /// <returns><see langword="true" /> for a radix prefix; otherwise, <see langword="false" />.</returns>
        private static bool IsPrefixed(string text) => text.Length > 1 && I32.FromCharUnchecked(text[0]) == I32.FromCharUnchecked('0') && (I32.FromCharUnchecked(text[1]) == I32.FromCharUnchecked('x') || I32.FromCharUnchecked(text[1]) == I32.FromCharUnchecked('X') || I32.FromCharUnchecked(text[1]) == I32.FromCharUnchecked('b') || I32.FromCharUnchecked(text[1]) == I32.FromCharUnchecked('B'));

        /// <summary>
        ///     Determines whether an unsigned literal is the operand of a unary minus.
        /// </summary>
        /// <param name="literal">The literal to inspect.</param>
        /// <param name="semanticModel">The semantic model used to resolve the type of the literal.</param>
        /// <param name="cancellationToken">The cancellation token of the analysis.</param>
        /// <returns>
        ///     <see langword="true" /> when adding a signed suffix could change the unsigned unary-minus
        ///     operation; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     Negating a uint normally promotes it to long. Decimal minimum-value spellings
        ///     receive special treatment, so changing the suffix can change the result type.
        /// </remarks>
        private static bool IsUnsignedUnaryMinusLiteral(LiteralExpressionSyntax literal, SemanticModel semanticModel, CancellationToken cancellationToken)
        {
            if (literal.Parent is not PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.UnaryMinusExpression })
                return false;

            var type = semanticModel.GetTypeInfo(literal, cancellationToken).Type;
            return type != null && (type.SpecialType == SpecialType.System_UInt32 || type.SpecialType == SpecialType.System_UInt64);
        }
    }
}