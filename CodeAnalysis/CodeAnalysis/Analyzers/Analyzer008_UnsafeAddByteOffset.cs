using System;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Requires byte references passed to
    ///     <see cref="Unsafe.Add{T}(ref T, IntPtr)" /> to use
    ///     <see cref="Unsafe.AddByteOffset{T}(ref T, IntPtr)" />.
    /// </summary>
    /// <remarks>
    ///     <see cref="Unsafe.Add{T}(ref T, IntPtr)" /> expresses an element offset,
    ///     while a byte reference has one-byte elements.
    ///     The byte-offset helper makes that intent explicit and keeps the operation independent of the
    ///     element-size scaling used by the ordinary overload. The <c>UnsafeHelpers</c> wrapper of the
    ///     analyzed library forwards to the same BCL overload, so it is reported by the same rule.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer008_UnsafeAddByteOffset : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The id of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_PTR + "008";

        /// <summary>
        ///     The title of the rule.
        /// </summary>
        private static readonly LocalizableString Title = "Use Unsafe.AddByteOffset for byte references";

        /// <summary>
        ///     The message of the rule; the placeholder is the host type of the helper.
        /// </summary>
        private static readonly LocalizableString MessageFormat = "Use {0}.AddByteOffset when {0}.Add operates on byte";

        /// <summary>
        ///     Flags a two-parameter <c>Unsafe.Add</c> or <c>UnsafeHelpers.Add</c> invocation with
        ///     <see cref="byte" /> as the type argument, including the
        ///     <see cref="Unsafe.Add{T}(ref T, IntPtr)" /> overload.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule = new(DIAGNOSTIC_ID, Title, MessageFormat, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Gets the rule reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        /// <summary>
        ///     Registers the invocation callback.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.EnableConcurrentExecution();
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
        }

        /// <summary>
        ///     Reports a two-parameter <c>Unsafe.Add</c> or <c>UnsafeHelpers.Add</c> invocation with
        ///     <see cref="byte" /> as the type argument, including the
        ///     <see cref="Unsafe.Add{T}(ref T, IntPtr)" /> overload.
        /// </summary>
        /// <param name="context">The syntax context of the invocation.</param>
        /// <remarks>
        ///     The check runs on the resolved method symbol, so a local type named
        ///     <see cref="Unsafe" />, an
        ///     unrelated <c>Add</c> method, and an
        ///     <see cref="Unsafe.Add{T}(ref T, IntPtr)" /> instantiated with another type
        ///     are
        ///     ignored. <c>UnsafeHelpers.Add</c> of the analyzed library forwards to the same BCL overload,
        ///     so its element-offset helpers are reported as well.
        /// </remarks>
        private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
        {
            var invocation = (InvocationExpressionSyntax)context.Node;
            if (context.SemanticModel.GetSymbolInfo(invocation).Symbol is not IMethodSymbol { Name: "Add", Parameters.Length: 2 } method)
                return;

            var containingType = method.ContainingType.ToDisplayString();
            if ((!HelperFacts.IsFrameworkType(method.ContainingType, SR.UNSAFE_TYPE_NAME) && containingType != SR.UNSAFE_HELPERS_TYPE_NAME) || method.TypeArguments.Length != 1 || method.TypeArguments[0].SpecialType != SpecialType.System_Byte)
                return;

            var location = invocation.Expression is MemberAccessExpressionSyntax memberAccess ? memberAccess.Name.GetLocation() : invocation.GetLocation();
            context.ReportDiagnostic(Diagnostic.Create(Rule, location, method.ContainingType.Name));
        }
    }
}