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
    ///     Prohibits constructing <see cref="IntPtr" /> and <see cref="UIntPtr" /> with <see langword="new" />.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer046_NativeIntegerConstruction : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The id of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_PTR + "010";

        /// <summary>
        ///     The title of the rule.
        /// </summary>
        private static readonly LocalizableString Title = "Native integer construction is prohibited";

        /// <summary>
        ///     The message of the rule; the placeholder is the type name.
        /// </summary>
        private static readonly LocalizableString MessageFormat = "Do not use 'new' to construct '{0}'";

        /// <summary>
        ///     Flags construction of <see cref="IntPtr" /> or <see cref="UIntPtr" /> with
        ///     <see langword="new" />.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule = new(DIAGNOSTIC_ID, Title, MessageFormat, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Gets the rule reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        /// <summary>
        ///     Registers the object creation callbacks.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeCreation, SyntaxKind.ObjectCreationExpression, SyntaxKind.ImplicitObjectCreationExpression);
        }

        /// <summary>
        ///     Reports creation of a native integer regardless of the spelling of its type.
        /// </summary>
        /// <param name="context">The syntax context of the object creation.</param>
        private static void AnalyzeCreation(SyntaxNodeAnalysisContext context)
        {
            var creation = (BaseObjectCreationExpressionSyntax)context.Node;
            var type = context.SemanticModel.GetTypeInfo(creation, context.CancellationToken).Type;
            if (type?.SpecialType is SpecialType.System_IntPtr or SpecialType.System_UIntPtr)
                context.ReportDiagnostic(Diagnostic.Create(Rule, creation.GetLocation(), type.Name));
        }
    }
}