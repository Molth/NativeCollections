using System;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Requires the pointer width to be checked with <see cref="Environment.Is64BitProcess" /> instead of
    ///     comparing a native-sized type with <c>4</c> or <c>8</c>.
    /// </summary>
    /// <remarks>
    ///     <see cref="Environment.Is64BitProcess" /> expresses the intent directly and gives the project
    ///     a consistent way to test the process bitness. In .NET, its getter compares <see cref="IntPtr.Size" />
    ///     with <c>8</c>.
    ///     <para>
    ///         With tiered compilation, CoreCLR may emit a call to the getter in Tier 0 even when it folds
    ///         <c>Unsafe.SizeOf&lt;nint&gt;() == 8</c> immediately. When recompiling a hot caller at Tier 1,
    ///         the JIT can inline the getter, fold both checks to the same constant and eliminate the unused
    ///         branch. Tier 0 code size alone therefore cannot predict steady-state performance.
    ///     </para>
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer040_NativeSizeComparison : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The id of the rule reported by this analyzer.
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
        ///     Flags an equality or inequality comparison between a native size and <c>4</c> or <c>8</c>.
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
            if (context.SemanticModel.GetOperation(binary) is not IBinaryOperation { OperatorMethod: null } || context.SemanticModel.GetConversion(binary.Left).IsUserDefined || context.SemanticModel.GetConversion(binary.Right).IsUserDefined)
                return;

            var isEqual = binary.IsKind(SyntaxKind.EqualsExpression);
            var left = SyntaxHelpers.UnwrapContext(binary.Left);
            var right = SyntaxHelpers.UnwrapContext(binary.Right);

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
                byte or sbyte or char or float or double or decimal when constant.Value is 4F or 4D or 4M or '\u0004' or (byte)4 or (sbyte)4 => 4,
                byte or sbyte or char or float or double or decimal when constant.Value is 8F or 8D or 8M or '\u0008' or (byte)8 or (sbyte)8 => 8,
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
        ///     <see cref="Unsafe.SizeOf{T}()" /> for <see cref="nint" /> or <see cref="nuint" />,
        ///     <see cref="IntPtr.Size" /> or <see cref="UIntPtr.Size" />; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     The operand type is resolved semantically, so the <see cref="nint" /> and <see cref="nuint" /> names,
        ///     their aliases and a qualified name are recognized alike.
        /// </remarks>
        private static bool IsNativeSize(ExpressionSyntax expression, SemanticModel semanticModel)
        {
            while (expression is CastExpressionSyntax cast && semanticModel.GetOperation(cast) is IConversionOperation { OperatorMethod: null, Type: { } target } && (NumericFacts.IsIntegral(target) || target.SpecialType is SpecialType.System_Single or SpecialType.System_Double or SpecialType.System_Decimal))
                expression = SyntaxHelpers.UnwrapContext(cast.Expression);

            if (expression is SizeOfExpressionSyntax sizeOf)
                return IsNativeType(semanticModel.GetTypeInfo(sizeOf.Type).Type);

            if (expression is InvocationExpressionSyntax invocation && semanticModel.GetSymbolInfo(invocation).Symbol is IMethodSymbol { Name: "SizeOf", Parameters.Length: 0, TypeArguments.Length: 1 } method)
                return HelperFacts.IsFrameworkType(method.ContainingType, SR.UNSAFE_TYPE_NAME) && IsNativeType(method.TypeArguments[0]);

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