using System;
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
    ///     Requires applicable public classes and structs to provide a usable
    ///     <see cref="object.ToString()" /> override. A compiler-generated record override is accepted.
    /// </summary>
    /// <remarks>
    ///     The default implementation on <see cref="object" /> prints the type name, which can make logs and failure
    ///     messages hard to read. The override may name the type — as a literal, a <see langword="nameof" />
    ///     or an <c>SR.Format</c> format that starts with the type name — or it may describe the value
    ///     that the type wraps, such as the text of a string type or the elapsed time of a stopwatch type.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer010_PublicTypeMissingToString : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The id of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "010";

        /// <summary>
        ///     The title of the rule.
        /// </summary>
        private static readonly LocalizableString Title = "Public type should override ToString()";

        /// <summary>
        ///     The message of the rule; the placeholder is the type name.
        /// </summary>
        private static readonly LocalizableString MessageFormat = "Type '{0}' does not override ToString() or the override does not describe the type";

        /// <summary>
        ///     Flags a public type without a usable <see cref="object.ToString()" /> override.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule = new(DIAGNOSTIC_ID, Title, MessageFormat, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     The nested collection type names that are exempt from the rule.
        /// </summary>
        /// <remarks>
        ///     These types are implementation details of their owning collection and are
        ///     never formatted directly, so requiring an override would only add dead code.
        /// </remarks>
        private static readonly string[] IgnoredNames = ["Enumerator", "KeyCollection", "ValueCollection", "UnorderedItemsCollection", "OrderedKeyCollection", "OrderedValueCollection", "OrderedKeyValuePairCollection"];

        /// <summary>
        ///     Gets the rule reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        /// <summary>
        ///     Registers the class and struct callbacks.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeTypeDeclaration, SyntaxKind.ClassDeclaration, SyntaxKind.StructDeclaration, SyntaxKind.RecordDeclaration, SyntaxKind.RecordStructDeclaration);
        }

        /// <summary>
        ///     Reports a public type whose <see cref="object.ToString()" /> override is missing or does not describe the type.
        /// </summary>
        /// <param name="context">The syntax context of the type declaration.</param>
        /// <remarks>
        ///     Static types, attribute types and nested types of non-public types are skipped.
        /// </remarks>
        private static void AnalyzeTypeDeclaration(SyntaxNodeAnalysisContext context)
        {
            var typeDeclaration = (TypeDeclarationSyntax)context.Node;
            if (context.SemanticModel.GetDeclaredSymbol(typeDeclaration) is not { IsStatic: false, DeclaredAccessibility: Accessibility.Public } typeSymbol)
                return;

            if (HelperFacts.FirstDeclaration(typeSymbol, context.Compilation, context.CancellationToken)?.GetSyntax(context.CancellationToken) is not TypeDeclarationSyntax primary)
                return;

            var attributeType = context.Compilation.GetTypesByMetadataName("System.Attribute").FirstOrDefault(static candidate => HelperFacts.IsFrameworkType(candidate, "System.Attribute"));
            if (attributeType != null && InheritsFrom(typeSymbol, attributeType))
                return;

            if (typeSymbol.ContainingType != null && IgnoredNames.Contains(typeSymbol.Name))
                return;

            for (var parent = typeSymbol.ContainingType; parent != null; parent = parent.ContainingType)
            {
                if (parent.DeclaredAccessibility != Accessibility.Public)
                    return;
            }

            var toStringMethod = typeSymbol.GetMembers("ToString").OfType<IMethodSymbol>().FirstOrDefault(method => method is { IsStatic: false, IsOverride: true, Arity: 0, Parameters.Length: 0, ReturnType.SpecialType: SpecialType.System_String } && method.DeclaredAccessibility == Accessibility.Public);
            if (toStringMethod is { IsImplicitlyDeclared: true } && typeSymbol.IsRecord)
                return;

            var slot = toStringMethod;
            while (slot?.OverriddenMethod is { } overridden)
                slot = overridden;

            if (slot?.ContainingType.SpecialType != SpecialType.System_Object || (toStringMethod?.PartialImplementationPart ?? toStringMethod)?.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(context.CancellationToken) is not MethodDeclarationSyntax methodSyntax)
            {
                if (typeDeclaration == primary)
                    Report(context, primary);

                return;
            }

            if (methodSyntax.Parent == typeDeclaration && GetReturnedExpressions(methodSyntax).Any(expression => !IsAcceptableRepresentation(expression, typeSymbol, context.SemanticModel)))
                Report(context, primary);
        }

        /// <summary>
        ///     Gets the expressions that the <see cref="object.ToString()" /> body returns.
        /// </summary>
        /// <param name="methodSyntax">The <see cref="object.ToString()" /> declaration.</param>
        /// <returns>The returned expressions, which may be empty when the body has no return statement.</returns>
        /// <remarks>
        ///     Both the expression body and every return statement of a block body are inspected, because
        ///     an implementation may branch on the type generic argument before it composes the result.
        /// </remarks>
        private static ImmutableArray<ExpressionSyntax> GetReturnedExpressions(MethodDeclarationSyntax methodSyntax)
        {
            var expressionBody = methodSyntax.ExpressionBody?.Expression;
            if (expressionBody != null)
                return [expressionBody];

            return methodSyntax.DescendantNodes(static node => node is not (LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax)).OfType<ReturnStatementSyntax>().Select(statement => statement.Expression).OfType<ExpressionSyntax>().ToImmutableArray();
        }

        /// <summary>
        ///     Determines whether the returned expression is a usable representation of the value.
        /// </summary>
        /// <param name="expression">The expression returned by <see cref="object.ToString()" />.</param>
        /// <param name="typeSymbol">The type that declares <see cref="object.ToString()" />.</param>
        /// <param name="model">The semantic model of the implementation.</param>
        /// <returns>
        ///     <see langword="true" /> when the expression describes the value; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     The inherited implementation is rejected, and so is a literal or a format string
        ///     that does not start with the type name, because both read as the name of another
        ///     type. Any other expression — a delegation to the wrapped value, an interpolation
        ///     or a conditional composition — is accepted as an intentional representation.
        /// </remarks>
        private static bool IsAcceptableRepresentation(ExpressionSyntax expression, INamedTypeSymbol typeSymbol, SemanticModel model)
        {
            expression = UnwrapRepresentation(expression);
            if (expression is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression))
                return literal.Token.ValueText.StartsWith(typeSymbol.Name, StringComparison.Ordinal);

            if (expression is not InvocationExpressionSyntax invocation || model.GetSymbolInfo(invocation).Symbol is not IMethodSymbol method)
                return true;

            if (invocation.Expression is MemberAccessExpressionSyntax { Expression: BaseExpressionSyntax } && method is { Name: "ToString", Parameters.Length: 0, Arity: 0 })
                return false;

            if (method is not { IsStatic: true, Name: "Format" } || method.ContainingType.ToDisplayString() != SR.NATIVE_COLLECTIONS_NAMESPACE + ".SR" || method.Parameters.FirstOrDefault(static parameter => parameter.Name == "format") is not { } format || HelperFacts.GetArgument(invocation, method, format.Ordinal) is not { } argument)
                return true;

            return UnwrapRepresentation(argument.Expression) is not LiteralExpressionSyntax formatLiteral || !formatLiteral.IsKind(SyntaxKind.StringLiteralExpression) || formatLiteral.Token.ValueText.StartsWith(typeSymbol.Name, StringComparison.Ordinal);
        }

        /// <summary>
        ///     Removes grouping and null suppression from a representation.
        /// </summary>
        /// <param name="expression">The returned expression or format argument.</param>
        /// <returns>The expression that supplies the value.</returns>
        private static ExpressionSyntax UnwrapRepresentation(ExpressionSyntax expression)
        {
            while (SyntaxHelpers.UnwrapParentheses(expression) is PostfixUnaryExpressionSyntax postfix && postfix.IsKind(SyntaxKind.SuppressNullableWarningExpression))
                expression = postfix.Operand;

            return SyntaxHelpers.UnwrapParentheses(expression);
        }

        /// <summary>
        ///     Determines whether a type derives from the specified base type.
        /// </summary>
        /// <param name="type">The type to inspect.</param>
        /// <param name="baseType">The base type to find.</param>
        /// <returns>
        ///     <see langword="true" /> when the base type occurs in the inheritance chain; otherwise,
        ///     <see langword="false" />.
        /// </returns>
        private static bool InheritsFrom(INamedTypeSymbol type, INamedTypeSymbol baseType)
        {
            for (var current = type; current != null; current = current.BaseType)
            {
                if (SymbolEqualityComparer.Default.Equals(current, baseType))
                    return true;
            }

            return false;
        }

        /// <summary>
        ///     Reports <c>DESIGN010</c> on the id of the type.
        /// </summary>
        /// <param name="context">The syntax context of the type declaration.</param>
        /// <param name="typeDeclaration">The type that misses or mistypes the override.</param>
        private static void Report(SyntaxNodeAnalysisContext context, TypeDeclarationSyntax typeDeclaration) => context.ReportDiagnostic(Diagnostic.Create(Rule, typeDeclaration.Identifier.GetLocation(), typeDeclaration.Identifier.ValueText));
    }
}