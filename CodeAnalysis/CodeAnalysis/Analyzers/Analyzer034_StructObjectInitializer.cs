using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Requires a struct value to be created through a constructor and a static factory instead of an
    ///     object initializer.
    /// </summary>
    /// <remarks>
    ///     An object initializer creates the value first and assigns its members afterwards, so a struct that
    ///     must validate its arguments cannot enforce them while the members are assigned. A constructor takes
    ///     the arguments and a static factory names the produced value, so both can reject an invalid shape
    ///     before the value is used. A reference type is skipped, because the rule describes the value type
    ///     layout of the library.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer034_StructObjectInitializer : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The prefix of the rule of this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "034";

        /// <summary>
        ///     The format used to write the name of the struct type in the message.
        /// </summary>
        private static readonly SymbolDisplayFormat TypeNameFormat = SymbolDisplayFormat.MinimallyQualifiedFormat;

        /// <summary>
        ///     The title of <c>DESIGN034_1</c>.
        /// </summary>
        private static readonly LocalizableString Title001 = "Struct is initialized with an object initializer";

        /// <summary>
        ///     The message of <c>DESIGN034_1</c>, formatted with the type name.
        /// </summary>
        private static readonly LocalizableString MessageFormat001 = "Use a constructor and a static factory to initialize struct '{0}'";

        /// <summary>
        ///     Flags a struct creation that assigns its members with an object or collection initializer.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule001 = new(DIAGNOSTIC_ID + "_1", Title001, MessageFormat001, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Gets the rule reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule001];

        /// <summary>
        ///     Registers the object creation callbacks.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeObjectInitializer, SyntaxKind.ObjectCreationExpression, SyntaxKind.ImplicitObjectCreationExpression);
        }

        /// <summary>
        ///     Reports a struct creation that carries an initializer.
        /// </summary>
        /// <param name="context">The syntax context of the object creation.</param>
        /// <remarks>
        ///     Only a creation with an initializer is reported, so a creation that passes its arguments to a
        ///     constructor already follows the rule. The created type is read from the semantic model, so a
        ///     target-typed <c>new()</c> creation is classified the same way as an explicit one.
        /// </remarks>
        private static void AnalyzeObjectInitializer(SyntaxNodeAnalysisContext context)
        {
            var creation = (BaseObjectCreationExpressionSyntax)context.Node;
            if (creation.Initializer == null)
                return;

            if (context.SemanticModel.GetTypeInfo(creation, context.CancellationToken).Type is not INamedTypeSymbol { TypeKind: TypeKind.Struct } type)
                return;

            context.ReportDiagnostic(Diagnostic.Create(Rule001, creation.GetLocation(), type.ToDisplayString(TypeNameFormat)));
        }
    }
}