using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Requires the pointer width to be checked with <see cref="Environment.Is64BitProcess" /> instead of
    ///     comparing a native-sized type with <c>4</c> or <c>8</c>.
    /// </summary>
    /// <remarks>
    ///     <c>Unsafe.SizeOf&lt;nint&gt;()</c>, <c>Unsafe.SizeOf&lt;nuint&gt;()</c>, <c>sizeof(nint)</c>,
    ///     <c>sizeof(nuint)</c>, <c>IntPtr.Size</c> and <c>UIntPtr.Size</c> all state the pointer width, so
    ///     comparing the result with <c>4</c> or <c>8</c> repeats the same check in several spellings. The
    ///     runtime already exposes the decision as a single property, so every form of the comparison is
    ///     redirected to it.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer040_NativeSizeComparison : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The identifier of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "040";

        /// <summary>
        ///     The title of the rule.
        /// </summary>
        private static readonly LocalizableString Title = "Use Environment.Is64BitProcess for the native size check";

        /// <summary>
        ///     The message of the rule; the placeholders are the replacement condition and the compared size.
        /// </summary>
        private static readonly LocalizableString MessageFormat = "Use {0} instead of comparing the native size with {1}";

        /// <summary>
        ///     Flags an equality comparison between a native size and <c>4</c> or <c>8</c>.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule = new(DIAGNOSTIC_ID, Title, MessageFormat, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Gets the rule reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        /// <summary>
        ///     Registers the equality and inequality callbacks.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeBinary, SyntaxKind.EqualsExpression, SyntaxKind.NotEqualsExpression);
        }

        /// <summary>
        ///     Reports a comparison whose other operand is <c>4</c> or <c>8</c>.
        /// </summary>
        /// <param name="context">The syntax context of the comparison.</param>
        private static void AnalyzeBinary(SyntaxNodeAnalysisContext context)
        {
            var binary = (BinaryExpressionSyntax)context.Node;
            var isEqual = binary.IsKind(SyntaxKind.EqualsExpression);
            var left = SyntaxHelpers.UnwrapParentheses(binary.Left);
            var right = SyntaxHelpers.UnwrapParentheses(binary.Right);

            if (IsNativeSize(left, context.SemanticModel))
            {
                ReportIfSize(context, binary, right, isEqual);
                return;
            }

            if (IsNativeSize(right, context.SemanticModel))
                ReportIfSize(context, binary, left, isEqual);
        }

        /// <summary>
        ///     Reports the comparison when the other operand is the constant <c>4</c> or <c>8</c>.
        /// </summary>
        /// <param name="context">The syntax context of the comparison.</param>
        /// <param name="binary">The comparison to report.</param>
        /// <param name="operand">The operand that is not the native size.</param>
        /// <param name="isEqual">Whether the comparison is an equality instead of an inequality.</param>
        private static void ReportIfSize(SyntaxNodeAnalysisContext context, BinaryExpressionSyntax binary, ExpressionSyntax operand, bool isEqual)
        {
            var constant = context.SemanticModel.GetConstantValue(operand);
            if (!constant.HasValue)
                return;

            var size = constant.Value switch
            {
                int value => value,
                uint value when value is 4U or 8U => value == 4U ? 4 : 8,
                long value when value is 4L or 8L => value == 4L ? 4 : 8,
                ulong value when value is 4UL or 8UL => value == 4UL ? 4 : 8,
                short value when value is 4 => 4,
                short value when value is 8 => 8,
                ushort value when value is 4 => 4,
                ushort value when value is 8 => 8,
                _ => 0
            };
            if (size is not (4 or 8))
                return;

            var is64Bit = isEqual == (size == 8);
            context.ReportDiagnostic(Diagnostic.Create(Rule, binary.GetLocation(), is64Bit ? "Environment.Is64BitProcess" : "!Environment.Is64BitProcess", size.ToString()));
        }

        /// <summary>
        ///     Determines whether the expression reads the size of a native-sized type.
        /// </summary>
        /// <param name="expression">The expression to inspect.</param>
        /// <param name="semanticModel">The semantic model that resolves the expression.</param>
        /// <returns>
        ///     <see langword="true" /> when the expression is <c>sizeof(nint)</c>, <c>sizeof(nuint)</c>,
        ///     <c>Unsafe.SizeOf&lt;nint&gt;()</c>, <c>Unsafe.SizeOf&lt;nuint&gt;()</c>, <c>IntPtr.Size</c> or
        ///     <c>UIntPtr.Size</c>; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     The operand type is resolved semantically, so the <see cref="IntPtr" /> and <see cref="UIntPtr" /> names,
        ///     their aliases and a qualified name are recognized alike.
        /// </remarks>
        private static bool IsNativeSize(ExpressionSyntax expression, SemanticModel semanticModel)
        {
            if (expression is SizeOfExpressionSyntax sizeOf)
                return IsNativeType(semanticModel.GetTypeInfo(sizeOf.Type).Type);

            if (expression is InvocationExpressionSyntax invocation && semanticModel.GetSymbolInfo(invocation).Symbol is IMethodSymbol { Name: "SizeOf", Parameters.Length: 0, TypeArguments.Length: 1 } method)
                return method.ContainingType.ToDisplayString() == SR.UNSAFE_TYPE_NAME && IsNativeType(method.TypeArguments[0]);

            return semanticModel.GetSymbolInfo(expression).Symbol is IPropertySymbol { Name: "Size", IsStatic: true, Parameters.Length: 0 } property && IsNativeType(property.ContainingType);
        }

        /// <summary>
        ///     Determines whether the type is the signed or unsigned native-sized integer type.
        /// </summary>
        /// <param name="type">The type to inspect.</param>
        /// <returns><see langword="true" /> when the type is native-sized; otherwise, <see langword="false" />.</returns>
        private static bool IsNativeType(ITypeSymbol? type) => type is { SpecialType: SpecialType.System_IntPtr or SpecialType.System_UIntPtr };
    }
}