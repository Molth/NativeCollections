using System;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Provides the arithmetic classifications that the checked-arithmetic analyzer
    ///     and the wrapping code fix share.
    /// </summary>
    /// <remarks>
    ///     The helpers decide which operations the project-wide checked context changes. Size arithmetic keeps
    ///     the checked semantics on purpose, because an overflowing allocation size or capacity must throw
    ///     instead of wrapping, and a compile-time constant has to stay a constant because a helper call is
    ///     never one. Both decisions are shared, so the analyzer and the code fix cannot disagree on them.
    /// </remarks>
    internal static class ArithmeticFacts
    {
        /// <summary>
        ///     The lower-case name suffixes that identify a value as
        ///     a byte count, length, capacity, alignment or stride.
        /// </summary>
        /// <remarks>
        ///     Matching by word suffix makes <c>bucketsByteCount</c>, <c>nativeSize</c> and <c>minimumCapacity</c>
        ///     size names while an unrelated id that merely contains those letters is not matched.
        /// </remarks>
        private static readonly string[] SizeNameSuffixes = ["bytecount", "byteoffset", "bytesize", "bytes", "size", "length", "capacity", "alignment", "overhead", "stride", "elementcount"];

        /// <summary>
        ///     Determines whether the expression is an operand of a dynamically bound operation.
        /// </summary>
        /// <param name="expression">The operand to inspect.</param>
        /// <param name="model">The semantic model of the operation.</param>
        /// <returns><see langword="true" /> when overload resolution is deferred; otherwise, <see langword="false" />.</returns>
        public static bool IsDynamicOperand(ExpressionSyntax expression, SemanticModel model) => expression.Parent switch
        {
            BinaryExpressionSyntax binary => model.GetTypeInfo(binary.Left == expression ? binary.Right : binary.Left).Type?.TypeKind == TypeKind.Dynamic,
            ArgumentSyntax { Parent.Parent: { } call } => model.GetOperation(call) is IDynamicInvocationOperation or IDynamicIndexerAccessOperation or IDynamicObjectCreationOperation,
            InitializerExpressionSyntax list when list.IsKind(SyntaxKind.ComplexElementInitializerExpression) => model.GetOperation(list) is IDynamicInvocationOperation,
            AssignmentExpressionSyntax assignment when assignment.Right == expression => model.GetOperation(assignment) is ISimpleAssignmentOperation { Target: IDynamicMemberReferenceOperation or IDynamicIndexerAccessOperation } or ICompoundAssignmentOperation { Target.Type.TypeKind: TypeKind.Dynamic },
            _ => false
        };

        /// <summary>
        ///     Determines whether an implicit enumeration or lifted conversion requires a constant.
        /// </summary>
        /// <param name="expression">The expression that would lose its constant value.</param>
        /// <param name="model">The semantic model of the expression.</param>
        /// <returns>
        ///     <see langword="true" /> when the conversion would stop binding without a constant; otherwise,
        ///     <see langword="false" />.
        /// </returns>
        public static bool RequiresConstantConversion(ExpressionSyntax expression, SemanticModel model)
        {
            for (var current = expression; current != null && model.GetConstantValue(current).HasValue; current = current.Parent as ExpressionSyntax)
            {
                var conversion = model.GetConversion(current);
                if (!conversion.IsImplicit || !(conversion.IsEnumeration || conversion.IsNullable))
                    continue;

                var info = model.GetTypeInfo(current);
                if (info.Type != null && info.ConvertedType != null && !model.Compilation.ClassifyConversion(info.Type, info.ConvertedType).IsImplicit)
                    return true;
            }

            return false;
        }

        /// <summary>
        ///     Determines whether the node participates in size
        ///     arithmetic and must therefore keep the checked semantics.
        /// </summary>
        /// <param name="node">The expression to classify.</param>
        /// <param name="semanticModel">The semantic model used to resolve calls and names.</param>
        /// <returns>
        ///     <see langword="true" /> when the expression is size arithmetic in a checked context; otherwise,
        ///     <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     An expression is size arithmetic when it reads a value that is named like a size, when it
        ///     contains <see langword="sizeof" />, when it feeds a size-like parameter of an allocator or
        ///     of a method whose parameter is named like a size, when it initializes or assigns a size-named
        ///     variable, when it is returned from a size-named member, when it adds a collection count,
        ///     or when it is an array length. The decision is made per operation, so a mixed expression
        ///     still wraps the parts that are not sizes.
        /// </remarks>
        public static bool IsCheckedSizeArithmetic(SyntaxNode node, SemanticModel semanticModel)
        {
            if (!semanticModel.Compilation.Options.CheckOverflow || SyntaxHelpers.IsInsideUncheckedContext(node))
                return false;

            if (ContainsSizeOf(node, semanticModel) || ReadsSizeNamedValue(node, semanticModel) || AddsCollectionCount(node, semanticModel))
                return true;

            for (var current = node.Parent; current != null; current = current.Parent)
            {
                switch (current)
                {
                    case MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax invocation } access when access.Expression.Span.Contains(node.Span):
                        if (semanticModel.GetSymbolInfo(invocation).Symbol is IMethodSymbol { ReducedFrom: { Parameters.Length: > 0 } methodDefinition } && IsSizeName(methodDefinition.Parameters[0].Name))
                            return true;
                        break;

                    case ArgumentSyntax argument:
                        if (argument.Parent is not ArgumentListSyntax { Parent: { } call } || semanticModel.GetSymbolInfo(call).Symbol is not IMethodSymbol method)
                            return false;

                        if (IsSizeApi(method, argument))
                            return true;

                        if (!HelperFacts.IsNumericConversion(method))
                            return false;
                        break;

                    case AnonymousFunctionExpressionSyntax:
                    case InterpolationSyntax:
                    case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.LogicalAndExpression) || binary.IsKind(SyntaxKind.LogicalOrExpression) || binary.IsKind(SyntaxKind.EqualsExpression) || binary.IsKind(SyntaxKind.NotEqualsExpression) || binary.IsKind(SyntaxKind.LessThanExpression) || binary.IsKind(SyntaxKind.LessThanOrEqualExpression) || binary.IsKind(SyntaxKind.GreaterThanExpression) || binary.IsKind(SyntaxKind.GreaterThanOrEqualExpression):
                    case ConditionalExpressionSyntax conditional when conditional.Condition.Span.Contains(node.Span):
                        return false;

                    case EqualsValueClauseSyntax { Parent: PropertyDeclarationSyntax property }:
                        return IsSizeName(property.Identifier.ValueText);

                    case EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax declarator }:
                        return IsSizeName(declarator.Identifier.ValueText);

                    case AssignmentExpressionSyntax assignment:
                        return IsSizeName(GetAssignedName(assignment.Left));

                    case ReturnStatementSyntax:
                    case ArrowExpressionClauseSyntax:
                        return IsSizeName(GetContainingMemberName(node));

                    case ArrayRankSpecifierSyntax:
                        return true;

                    case StatementSyntax:
                    case MemberDeclarationSyntax:
                        return false;
                }
            }

            return false;
        }

        /// <summary>
        ///     Recognizes sums of collection sizes.
        /// </summary>
        /// <param name="node">The operation to classify.</param>
        /// <param name="semanticModel">The semantic model used to resolve collection properties.</param>
        /// <returns>
        ///     <see langword="true" /> when a direct addend reads a collection's <c>Count</c> property; otherwise,
        ///     <see langword="false" />.
        /// </returns>
        private static bool AddsCollectionCount(SyntaxNode node, SemanticModel semanticModel)
        {
            return node switch
            {
                BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.AddExpression) => IsCollectionCount(binary.Left, semanticModel) || IsCollectionCount(binary.Right, semanticModel),
                AssignmentExpressionSyntax assignment when assignment.IsKind(SyntaxKind.AddAssignmentExpression) => IsCollectionCount(assignment.Right, semanticModel),
                _ => false
            };
        }

        /// <summary>
        ///     Checks that the property is the count exposed by a collection interface or implements it.
        /// </summary>
        /// <param name="expression">The addend to inspect.</param>
        /// <param name="semanticModel">The semantic model used to resolve the property.</param>
        /// <returns>
        ///     <see langword="true" /> when the addend reads a collection count; otherwise,
        ///     <see langword="false" />.
        /// </returns>
        private static bool IsCollectionCount(ExpressionSyntax expression, SemanticModel semanticModel)
        {
            expression = SyntaxHelpers.UnwrapParentheses(expression);

            if (GetAssignedName(expression) != "Count" || semanticModel.GetSymbolInfo(expression).Symbol is not IPropertySymbol { Type.SpecialType: SpecialType.System_Int32 } property)
                return false;

            var type = expression is MemberAccessExpressionSyntax access ? semanticModel.GetTypeInfo(access.Expression).Type ?? property.ContainingType : semanticModel.GetEnclosingSymbol(expression.SpanStart)?.ContainingType ?? property.ContainingType;
            if (IsCollectionInterface(property.ContainingType, semanticModel.Compilation))
                return true;

            foreach (var contract in type.AllInterfaces)
            {
                if (IsCollectionInterface(contract, semanticModel.Compilation) && contract.GetMembers("Count").FirstOrDefault() is IPropertySymbol count && SymbolEqualityComparer.Default.Equals(type.FindImplementationForInterfaceMember(count), property))
                    return true;
            }

            return false;
        }

        /// <summary>
        ///     Identifies collection interfaces that declare an integral count.
        /// </summary>
        /// <param name="type">The type to identify.</param>
        /// <param name="compilation">The compilation that defines the collection interfaces.</param>
        /// <returns>
        ///     <see langword="true" /> when this type is a recognized collection interface; otherwise,
        ///     <see langword="false" />.
        /// </returns>
        private static bool IsCollectionInterface(INamedTypeSymbol type, Compilation compilation)
        {
            var definition = type.OriginalDefinition;
            var name = type.MetadataName switch
            {
                "ICollection" => "System.Collections.ICollection",
                "ICollection`1" => "System.Collections.Generic.ICollection`1",
                "IReadOnlyCollection`1" => "System.Collections.Generic.IReadOnlyCollection`1",
                "ICountableIterable`1" => SR.NATIVE_COLLECTIONS_NAMESPACE + ".ICountableIterable`1",
                _ => null
            };
            return name != null && SymbolEqualityComparer.Default.Equals(definition, compilation.GetTypeByMetadataName(name));
        }

        /// <summary>
        ///     Determines whether an expression is or contains a
        ///     <see langword="sizeof" /> or <see cref="Unsafe.SizeOf{T}()" /> operation.
        /// </summary>
        /// <param name="node">The expression to inspect.</param>
        /// <param name="semanticModel">
        ///     The semantic model used to resolve
        ///     <see cref="Unsafe.SizeOf{T}()" />.
        /// </param>
        /// <returns>
        ///     <see langword="true" /> when a size operation is present; otherwise, <see langword="false" />.
        /// </returns>
        private static bool ContainsSizeOf(SyntaxNode node, SemanticModel semanticModel) => node.DescendantNodesAndSelf().Any(child => child is SizeOfExpressionSyntax || (child is InvocationExpressionSyntax invocation && semanticModel.GetSymbolInfo(invocation).Symbol is IMethodSymbol { Name: "SizeOf" } method && HelperFacts.IsFrameworkType(method.ContainingType, SR.UNSAFE_TYPE_NAME)));

        /// <summary>
        ///     Determines whether an expression reads a value whose name
        ///     denotes a size, length, capacity, alignment or offset.
        /// </summary>
        /// <param name="node">The expression to inspect.</param>
        /// <param name="semanticModel">The semantic model used to classify the ids.</param>
        /// <returns>
        ///     <see langword="true" /> when the expression reads a
        ///     size-named value; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     The name decides on its own, so a parameter such as <c>alignment</c> or a local such as <c>byteCount</c>
        ///     marks the arithmetic that uses it as size arithmetic even when the result is assigned to a name
        ///     that does not read like a size. Ids that resolve to a type are skipped, because the wrapper
        ///     type names <c>Isize</c> and <c>Usize</c> end with the <c>size</c> suffix without describing a size.
        /// </remarks>
        private static bool ReadsSizeNamedValue(SyntaxNode node, SemanticModel semanticModel) => node.DescendantNodesAndSelf(child => child is not InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "nameof" } } invocation || semanticModel.GetOperation(invocation) is not INameOfOperation).OfType<SimpleNameSyntax>().Any(identifier => identifier.Parent is not NameColonSyntax && semanticModel.GetSymbolInfo(identifier).Symbol is not INamespaceOrTypeSymbol && IsSizeName(identifier.Identifier.ValueText));

        /// <summary>
        ///     Determines whether the name denotes a size, length, capacity, alignment or offset.
        /// </summary>
        /// <param name="name">The id or parameter name to classify.</param>
        /// <returns>
        ///     <see langword="true" /> when the name ends with one of the
        ///     size suffixes; otherwise, <see langword="false" />.
        /// </returns>
        private static bool IsSizeName(string? name)
        {
            if (string.IsNullOrEmpty(name))
                return false;

            var lowerInvariant = name!.ToLowerInvariant();
            return SizeNameSuffixes.Any(suffix => lowerInvariant.EndsWith(suffix, StringComparison.Ordinal));
        }

        /// <summary>
        ///     Determines whether the argument of the invocation is a size argument.
        /// </summary>
        /// <param name="method">The resolved method or constructor.</param>
        /// <param name="argument">The argument to classify.</param>
        /// <returns>
        ///     <see langword="true" /> when the argument is a size argument; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     Every numeric argument of a memory allocator is a byte count, an alignment or an
        ///     element count, so the allocator types are recognized as a whole. Other calls are
        ///     classified by the name of the bound parameter or of the explicitly named argument.
        ///     The required argument of StringRadixHelpers.Grow is the minimum capacity.
        /// </remarks>
        private static bool IsSizeApi(IMethodSymbol method, ArgumentSyntax argument)
        {
            if (method.ContainingType.Name.EndsWith("MemoryAllocator", StringComparison.Ordinal) && method.ContainingType.ContainingNamespace.ToDisplayString() is SR.NATIVE_COLLECTIONS_NAMESPACE or SR.CODE_ANALYSIS_NAMESPACE)
                return true;

            var argumentIndex = ((ArgumentListSyntax)argument.Parent!).Arguments.IndexOf(argument);
            if (argumentIndex < 0 || method.Parameters.Length == 0)
                return false;

            var parameter = method.Parameters[Math.Min(argumentIndex, method.Parameters.Length - 1)];
            var name = argument.NameColon?.Name.Identifier.ValueText ?? parameter.Name;
            return IsSizeName(name) || (name == "required" && method is { Name: "Grow", IsStatic: true, Arity: 0, ReturnType.SpecialType: SpecialType.System_Int32, Parameters.Length: 2 } && method.Parameters[0] is { Name: "capacity", Type.SpecialType: SpecialType.System_Int32 } && method.Parameters[1] is { Name: "required", Type.SpecialType: SpecialType.System_Int32 } && method.ContainingType.ToDisplayString() == SR.NATIVE_COLLECTIONS_NAMESPACE + ".StringRadixHelpers");
        }

        /// <summary>
        ///     Gets the name that an assignment writes to.
        /// </summary>
        /// <param name="expression">The left side of the assignment.</param>
        /// <returns>
        ///     The id or member name, or <see langword="null" /> when the target has no simple name.
        /// </returns>
        private static string? GetAssignedName(ExpressionSyntax expression) => SyntaxHelpers.UnwrapParentheses(expression) switch
        {
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            MemberAccessExpressionSyntax memberAccess => memberAccess.Name.Identifier.ValueText,
            _ => null
        };

        /// <summary>
        ///     Gets the name of the method, local function, property, constructor or operator that contains the
        ///     node.
        /// </summary>
        /// <param name="node">The node whose containing member is searched.</param>
        /// <returns>The member name, or <see langword="null" /> when the node is not inside a named member.</returns>
        private static string? GetContainingMemberName(SyntaxNode node)
        {
            for (var current = node; current != null; current = current.Parent)
            {
                switch (current)
                {
                    case AnonymousFunctionExpressionSyntax:
                        return null;

                    case LocalFunctionStatementSyntax function:
                        return function.Identifier.ValueText;

                    case MethodDeclarationSyntax method:
                        return method.Identifier.ValueText;

                    case PropertyDeclarationSyntax property:
                        return property.Identifier.ValueText;

                    case ConstructorDeclarationSyntax:
                        return ".ctor";

                    case OperatorDeclarationSyntax:
                    case ConversionOperatorDeclarationSyntax:
                        return "operator";
                }
            }

            return null;
        }

        /// <summary>
        ///     Determines whether the constant expression must stay a compile-time
        ///     constant and therefore must not be replaced by a helper call.
        /// </summary>
        /// <param name="node">The expression to inspect.</param>
        /// <param name="semanticModel">The semantic model used to evaluate the constant.</param>
        /// <returns>
        ///     <see langword="true" /> when the expression must stay constant; otherwise, <see langword="false" />.
        /// </returns>
        public static bool MustKeepConstantExpression(SyntaxNode node, SemanticModel semanticModel) => semanticModel.GetConstantValue(node).HasValue;

        /// <summary>
        ///     Determines whether the node is in a position where the C# language requires a compile-time constant.
        /// </summary>
        /// <param name="syntax">The expression whose position is inspected.</param>
        /// <returns><see langword="true" /> when a constant is required; otherwise, <see langword="false" />.</returns>
        /// <remarks>
        ///     A helper call is never a constant, so an operation in one of these positions can only
        ///     be made explicit with a literal suffix or an explicit cast, which the code fix decides.
        ///     The positions are attribute arguments, switch labels without a <see langword="when" />
        ///     guard, <see langword="goto" /> <see langword="case" /> labels, constant and relational
        ///     patterns, enum member values, parameter default values, fixed buffer sizes, interpolation
        ///     alignment, explicit array dimensions with initializers, and the
        ///     initializers of <see langword="const" /> members.
        /// </remarks>
        public static bool IsRequiredConstantContext(SyntaxNode syntax)
        {
            for (var node = syntax; node != null; node = node.Parent)
            {
                if (node is AttributeArgumentSyntax or ConstantPatternSyntax or RelationalPatternSyntax or EnumMemberDeclarationSyntax or GotoStatementSyntax { Expression: not null })
                    return true;

                if (node is InterpolationAlignmentClauseSyntax or ArrayRankSpecifierSyntax { Parent.Parent: ArrayCreationExpressionSyntax { Initializer: not null } or StackAllocArrayCreationExpressionSyntax { Initializer: not null } })
                    return true;

                if (node is CaseSwitchLabelSyntax)
                    return true;

                if (node is CasePatternSwitchLabelSyntax patternLabel && (patternLabel.WhenClause == null || !patternLabel.WhenClause.Span.Contains(syntax.Span)))
                    return true;

                if (node is ParameterSyntax { Default: not null })
                    return true;

                if (node is VariableDeclaratorSyntax { ArgumentList: not null })
                    return true;

                if (node is VariableDeclaratorSyntax declarator && declarator.Initializer != null && declarator.Initializer.Value.Span.Contains(syntax.Span) && ((declarator.Parent?.Parent is LocalDeclarationStatementSyntax local && local.Modifiers.Any(SyntaxKind.ConstKeyword)) || (declarator.Parent?.Parent is FieldDeclarationSyntax field && field.Modifiers.Any(SyntaxKind.ConstKeyword))))
                    return true;

                if (node is ArrowExpressionClauseSyntax arrow && arrow.Expression.Span.Contains(syntax.Span) && arrow.Parent is PropertyDeclarationSyntax property && property.Modifiers.Any(SyntaxKind.ConstKeyword))
                    return true;
            }

            return false;
        }

        /// <summary>
        ///     Determines whether the node initializes an element of an array or a collection expression
        ///     whose values are emitted as constant data.
        /// </summary>
        /// <param name="syntax">The expression whose position is inspected.</param>
        /// <param name="semanticModel">The semantic model used to evaluate the element.</param>
        /// <returns>
        ///     <see langword="true" /> when the expression initializes a constant data element;
        ///     otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     A helper call is never a constant, so replacing such an element would prevent the compiler
        ///     and the JIT from materializing the values as constant data.
        /// </remarks>
        public static bool IsConstantDataElement(SyntaxNode syntax, SemanticModel semanticModel)
        {
            for (var node = syntax; node is ExpressionSyntax; node = node.Parent)
            {
                if (node.Parent is ExpressionElementSyntax || node.Parent.IsKind(SyntaxKind.ArrayInitializerExpression))
                    return semanticModel.GetConstantValue(node).HasValue;
            }

            return false;
        }
    }
}