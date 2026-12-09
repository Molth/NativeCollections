using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Prohibits direct recursion in methods, constructors, operators, properties, indexers, accessors and local
    ///     functions.
    /// </summary>
    /// <remarks>
    ///     Every native collection in this library is written to be allocation free and to run in constant
    ///     stack depth. A self call is almost always an accidental copy of the intended loop body and cannot
    ///     be bounded at the call site, so it is treated as an error rather than as a style suggestion.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer021_Recursion : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The identifier of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "021";

        /// <summary>
        ///     The title of the rule.
        /// </summary>
        private static readonly LocalizableString Title = "Direct recursion is prohibited";

        /// <summary>
        ///     The message of the rule; the placeholder is the name of the recursive member.
        /// </summary>
        private static readonly LocalizableString MessageFormat = "'{0}' calls itself recursively";

        /// <summary>
        ///     Flags an invocation that resolves to the member that contains it.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule = new(DIAGNOSTIC_ID, Title, MessageFormat, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Gets the rule reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        /// <summary>
        ///     Registers the callbacks for every member kind that can contain an invocation.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeMethod, SyntaxKind.MethodDeclaration);
            context.RegisterSyntaxNodeAction(AnalyzeConstructor, SyntaxKind.ConstructorDeclaration);
            context.RegisterSyntaxNodeAction(AnalyzeOperator, SyntaxKind.OperatorDeclaration);
            context.RegisterSyntaxNodeAction(AnalyzeConversionOperator, SyntaxKind.ConversionOperatorDeclaration);
            context.RegisterSyntaxNodeAction(AnalyzeAccessor, SyntaxKind.GetAccessorDeclaration, SyntaxKind.SetAccessorDeclaration, SyntaxKind.AddAccessorDeclaration, SyntaxKind.RemoveAccessorDeclaration);
            context.RegisterSyntaxNodeAction(AnalyzeLocalFunction, SyntaxKind.LocalFunctionStatement);
            context.RegisterSyntaxNodeAction(AnalyzeProperty, SyntaxKind.PropertyDeclaration);
            context.RegisterSyntaxNodeAction(AnalyzeIndexer, SyntaxKind.IndexerDeclaration);
        }

        /// <summary>
        ///     Checks a method body for a self call.
        /// </summary>
        /// <param name="context">The syntax context of the method declaration.</param>
        private static void AnalyzeMethod(SyntaxNodeAnalysisContext context)
        {
            var method = (MethodDeclarationSyntax)context.Node;
            if (method.Body == null && method.ExpressionBody == null)
                return;

            if (context.SemanticModel.GetDeclaredSymbol(method) is { } methodSymbol)
                CheckForRecursion(context, method.Body ?? (CSharpSyntaxNode?)method.ExpressionBody, methodSymbol, method.Identifier.ValueText);
        }

        /// <summary>
        ///     Checks a constructor body for a self call.
        /// </summary>
        /// <param name="context">The syntax context of the constructor declaration.</param>
        /// <remarks>
        ///     A constructor initializer such as <c>this(...)</c> is not part of the
        ///     body and is therefore not visited; it is a delegation, not recursion.
        /// </remarks>
        private static void AnalyzeConstructor(SyntaxNodeAnalysisContext context)
        {
            var constructor = (ConstructorDeclarationSyntax)context.Node;
            if (constructor.Body == null && constructor.ExpressionBody == null)
                return;

            if (context.SemanticModel.GetDeclaredSymbol(constructor) is { } constructorSymbol)
                CheckForRecursion(context, constructor.Body ?? (CSharpSyntaxNode?)constructor.ExpressionBody, constructorSymbol, constructor.Identifier.ValueText);
        }

        /// <summary>
        ///     Checks an operator body for a self call.
        /// </summary>
        /// <param name="context">The syntax context of the operator declaration.</param>
        private static void AnalyzeOperator(SyntaxNodeAnalysisContext context)
        {
            var operatorDeclaration = (OperatorDeclarationSyntax)context.Node;
            if (operatorDeclaration.Body == null && operatorDeclaration.ExpressionBody == null)
                return;

            if (context.SemanticModel.GetDeclaredSymbol(operatorDeclaration) is { } operatorSymbol)
                CheckForRecursion(context, operatorDeclaration.Body ?? (CSharpSyntaxNode?)operatorDeclaration.ExpressionBody, operatorSymbol, operatorDeclaration.OperatorToken.Text);
        }

        /// <summary>
        ///     Checks a conversion operator body for a self call.
        /// </summary>
        /// <param name="context">The syntax context of the conversion operator declaration.</param>
        private static void AnalyzeConversionOperator(SyntaxNodeAnalysisContext context)
        {
            var conversion = (ConversionOperatorDeclarationSyntax)context.Node;
            if (conversion.Body == null && conversion.ExpressionBody == null)
                return;

            if (context.SemanticModel.GetDeclaredSymbol(conversion) is { } conversionSymbol)
                CheckForRecursion(context, conversion.Body ?? (CSharpSyntaxNode?)conversion.ExpressionBody, conversionSymbol, conversion.ImplicitOrExplicitKeyword.Text);
        }

        /// <summary>
        ///     Checks an accessor body for a self call.
        /// </summary>
        /// <param name="context">The syntax context of the accessor declaration.</param>
        /// <remarks>
        ///     The reported name is the name of the property or event that owns the accessor,
        ///     because the accessor itself has no identifier that a user could recognize.
        /// </remarks>
        private static void AnalyzeAccessor(SyntaxNodeAnalysisContext context)
        {
            var accessor = (AccessorDeclarationSyntax)context.Node;
            if (accessor.Body == null && accessor.ExpressionBody == null)
                return;

            var memberName = accessor.Parent?.Parent switch
            {
                PropertyDeclarationSyntax property => property.Identifier.ValueText,
                EventDeclarationSyntax eventDeclaration => eventDeclaration.Identifier.ValueText,
                _ => "accessor"
            };

            if (context.SemanticModel.GetDeclaredSymbol(accessor) is { } accessorSymbol)
                CheckForRecursion(context, accessor.Body ?? (CSharpSyntaxNode?)accessor.ExpressionBody, accessorSymbol, memberName);
        }

        /// <summary>
        ///     Checks a local function body for a self call.
        /// </summary>
        /// <param name="context">The syntax context of the local function statement.</param>
        private static void AnalyzeLocalFunction(SyntaxNodeAnalysisContext context)
        {
            var localFunction = (LocalFunctionStatementSyntax)context.Node;
            if (localFunction.Body == null && localFunction.ExpressionBody == null)
                return;

            if (context.SemanticModel.GetDeclaredSymbol(localFunction) is { } localFunctionSymbol)
                CheckForRecursion(context, localFunction.Body ?? (CSharpSyntaxNode?)localFunction.ExpressionBody, localFunctionSymbol, localFunction.Identifier.ValueText);
        }

        /// <summary>
        ///     Checks an expression-bodied property for a self-reference.
        /// </summary>
        /// <param name="context">The syntax context of the property declaration.</param>
        /// <remarks>
        ///     An expression-bodied property has no accessor syntax node, so it needs a declaration callback of its
        ///     own. The getter is the member that recurses when the property name appears in the expression.
        /// </remarks>
        private static void AnalyzeProperty(SyntaxNodeAnalysisContext context)
        {
            var property = (PropertyDeclarationSyntax)context.Node;
            if (property.ExpressionBody == null || context.SemanticModel.GetDeclaredSymbol(property) is not IPropertySymbol { GetMethod: not null } propertySymbol)
                return;

            ReportRecursivePropertyReferences(context, property.ExpressionBody.Expression, propertySymbol, property.Identifier.ValueText);
        }

        /// <summary>
        ///     Checks an expression-bodied indexer for a self-reference.
        /// </summary>
        /// <param name="context">The syntax context of the indexer declaration.</param>
        /// <remarks>
        ///     An expression-bodied indexer has no accessor syntax node, so its element access must be checked at the
        ///     declaration level just like an expression-bodied named property.
        /// </remarks>
        private static void AnalyzeIndexer(SyntaxNodeAnalysisContext context)
        {
            var indexer = (IndexerDeclarationSyntax)context.Node;
            if (indexer.ExpressionBody == null || context.SemanticModel.GetDeclaredSymbol(indexer) is not IPropertySymbol { GetMethod: not null } indexerSymbol)
                return;

            ReportRecursivePropertyReferences(context, indexer.ExpressionBody.Expression, indexerSymbol, "this[]");
        }

        /// <summary>
        ///     Reports references to the property getter currently being declared.
        /// </summary>
        /// <param name="context">The syntax context of the property-like declaration.</param>
        /// <param name="expression">The expression body to inspect.</param>
        /// <param name="property">The declared property symbol.</param>
        /// <param name="displayName">The name written in the diagnostic.</param>
        private static void ReportRecursivePropertyReferences(SyntaxNodeAnalysisContext context, ExpressionSyntax expression, IPropertySymbol property, string displayName)
        {
            var reported = new HashSet<int>();
            foreach (var node in expression.DescendantNodesAndSelf())
            {
                var symbol = node switch
                {
                    IdentifierNameSyntax identifier => GetPropertyReferenceSymbol(context.SemanticModel, identifier),
                    MemberAccessExpressionSyntax memberAccess => context.SemanticModel.GetSymbolInfo(memberAccess).Symbol,
                    ElementAccessExpressionSyntax elementAccess => context.SemanticModel.GetSymbolInfo(elementAccess).Symbol,
                    _ => null
                };

                if (SymbolEqualityComparer.Default.Equals(symbol, property) && reported.Add(node.SpanStart))
                    context.ReportDiagnostic(Diagnostic.Create(Rule, node.GetLocation(), displayName));
            }
        }

        /// <summary>
        ///     Gets an identifier's property symbol unless it is the name part of a larger member access.
        /// </summary>
        /// <param name="semanticModel">The semantic model of the property-like declaration.</param>
        /// <param name="identifier">The identifier to inspect.</param>
        /// <returns>The referenced symbol, or <see langword="null" /> for a member-access name.</returns>
        private static ISymbol? GetPropertyReferenceSymbol(SemanticModel semanticModel, IdentifierNameSyntax identifier)
        {
            if ((identifier.Parent is MemberAccessExpressionSyntax access && access.Name == identifier) || (identifier.Parent is MemberBindingExpressionSyntax binding && binding.Name == identifier))
                return null;

            return semanticModel.GetSymbolInfo(identifier).Symbol;
        }

        /// <summary>
        ///     Reports every self-reference inside the given body that resolves to the declaring member.
        /// </summary>
        /// <param name="context">The syntax context of the member declaration.</param>
        /// <param name="body">The body or expression body to search.</param>
        /// <param name="member">The symbol of the member that must not call itself.</param>
        /// <param name="displayName">The member name reported in the message.</param>
        /// <remarks>
        ///     Symbol equality is used instead of a name comparison, so an overload with a different
        ///     signature is not reported and a call through a receiver of the same type is.
        /// </remarks>
        private static void CheckForRecursion(SyntaxNodeAnalysisContext context, CSharpSyntaxNode? body, IMethodSymbol member, string displayName)
        {
            if (body == null)
                return;

            var reported = new HashSet<int>();
            foreach (var node in body.DescendantNodesAndSelf())
            {
                var symbol = node switch
                {
                    InvocationExpressionSyntax invocation => GetInvokedSymbol(context.SemanticModel, invocation),
                    BinaryExpressionSyntax or PrefixUnaryExpressionSyntax or PostfixUnaryExpressionSyntax or CastExpressionSyntax => GetOperatorSymbol(context.SemanticModel, node),
                    MemberAccessExpressionSyntax memberAccess => context.SemanticModel.GetSymbolInfo(memberAccess).Symbol,
                    MemberBindingExpressionSyntax memberBinding => context.SemanticModel.GetSymbolInfo(memberBinding).Symbol,
                    ElementAccessExpressionSyntax elementAccess => context.SemanticModel.GetSymbolInfo(elementAccess).Symbol,
                    IdentifierNameSyntax identifier => GetSimpleMemberSymbol(context.SemanticModel, identifier),
                    _ => null
                };

                if (IsRecursiveMember(symbol, member) && reported.Add(node.SpanStart))
                    context.ReportDiagnostic(Diagnostic.Create(Rule, node.GetLocation(), displayName));
            }
        }

        /// <summary>
        ///     Gets the method or property reached by an invocation.
        /// </summary>
        /// <param name="semanticModel">The semantic model of the containing declaration.</param>
        /// <param name="invocation">The invocation to inspect.</param>
        /// <returns>The resolved method or property, or <see langword="null" /> when the invocation is unresolved.</returns>
        private static ISymbol? GetInvokedSymbol(SemanticModel semanticModel, InvocationExpressionSyntax invocation)
        {
            var symbol = semanticModel.GetSymbolInfo(invocation).Symbol;
            if (symbol is not IMethodSymbol { MethodKind: MethodKind.DelegateInvoke })
                return symbol;

            return semanticModel.GetSymbolInfo(invocation.Expression).Symbol ?? symbol;
        }

        /// <summary>
        ///     Gets a direct property or event reference without treating a method group as a recursive call.
        /// </summary>
        /// <param name="semanticModel">The semantic model of the containing declaration.</param>
        /// <param name="identifier">The identifier to inspect.</param>
        /// <returns>The referenced property or event, or <see langword="null" /> for another identifier kind.</returns>
        private static ISymbol? GetSimpleMemberSymbol(SemanticModel semanticModel, IdentifierNameSyntax identifier)
        {
            if (identifier.Parent is InvocationExpressionSyntax || (identifier.Parent is MemberAccessExpressionSyntax access && access.Name == identifier) || (identifier.Parent is MemberBindingExpressionSyntax binding && binding.Name == identifier))
                return null;

            var symbol = semanticModel.GetSymbolInfo(identifier).Symbol;
            return symbol is IPropertySymbol or IEventSymbol ? symbol : null;
        }

        /// <summary>
        ///     Gets a user-defined operator or conversion method from an operation or symbol lookup.
        /// </summary>
        /// <param name="semanticModel">The semantic model of the containing declaration.</param>
        /// <param name="node">The operator or conversion syntax.</param>
        /// <returns>The resolved operator method, or <see langword="null" /> when the operation is built in.</returns>
        private static IMethodSymbol? GetOperatorSymbol(SemanticModel semanticModel, SyntaxNode node)
        {
            if (semanticModel.GetSymbolInfo(node).Symbol is IMethodSymbol symbol)
                return symbol;

            return semanticModel.GetOperation(node) switch
            {
                IBinaryOperation binary => binary.OperatorMethod,
                IUnaryOperation unary => unary.OperatorMethod,
                IConversionOperation conversion => conversion.OperatorMethod,
                _ => null
            };
        }

        /// <summary>
        ///     Determines whether a resolved symbol invokes the member currently being analyzed.
        /// </summary>
        /// <param name="symbol">The symbol referenced by the syntax.</param>
        /// <param name="member">The declaring member currently being analyzed.</param>
        /// <returns><see langword="true" /> when the reference reaches the current member; otherwise, <see langword="false" />.</returns>
        private static bool IsRecursiveMember(ISymbol? symbol, IMethodSymbol member)
        {
            if (symbol is IMethodSymbol method)
                return SymbolEqualityComparer.Default.Equals(method, member);

            if (symbol is IPropertySymbol property)
                return SymbolEqualityComparer.Default.Equals(property.GetMethod, member) || SymbolEqualityComparer.Default.Equals(property.SetMethod, member) || (SymbolEqualityComparer.Default.Equals(property.ContainingType, member.ContainingType) && (member.Name == "get_" + property.MetadataName || member.Name == "set_" + property.MetadataName));

            if (symbol is IEventSymbol eventSymbol)
                return SymbolEqualityComparer.Default.Equals(eventSymbol.AddMethod, member) || SymbolEqualityComparer.Default.Equals(eventSymbol.RemoveMethod, member) || (SymbolEqualityComparer.Default.Equals(eventSymbol.ContainingType, member.ContainingType) && (member.Name == "add_" + eventSymbol.MetadataName || member.Name == "remove_" + eventSymbol.MetadataName));

            return false;
        }
    }
}