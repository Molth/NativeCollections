using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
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
    ///     A self call is almost always an accidental copy of the intended loop body and cannot
    ///     be bounded at the call site, so it is treated as an error rather than as a style suggestion.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer021_Recursion : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The id of the rule reported by this analyzer.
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
        ///     Flags direct recursion in the containing member.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule = new(DIAGNOSTIC_ID, Title, MessageFormat, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Gets the rule reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        /// <summary>
        ///     Registers the callbacks for the supported member declarations and local functions.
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
            context.RegisterSyntaxNodeAction(AnalyzeAccessor, SyntaxKind.GetAccessorDeclaration, SyntaxKind.SetAccessorDeclaration, SyntaxKind.InitAccessorDeclaration, SyntaxKind.AddAccessorDeclaration, SyntaxKind.RemoveAccessorDeclaration);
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
        ///     Calls in initializer arguments are checked, but the constructor delegation itself is not.
        /// </remarks>
        private static void AnalyzeConstructor(SyntaxNodeAnalysisContext context)
        {
            var constructor = (ConstructorDeclarationSyntax)context.Node;
            if (constructor.Body == null && constructor.ExpressionBody == null)
                return;

            if (context.SemanticModel.GetDeclaredSymbol(constructor) is { } constructorSymbol)
                CheckForRecursion(context, constructor, constructorSymbol, constructor.Identifier.ValueText);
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
        ///     or <c>accessor</c> for an indexer.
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

            CheckForRecursion(context, property.ExpressionBody, propertySymbol.GetMethod, property.Identifier.ValueText);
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

            CheckForRecursion(context, indexer.ExpressionBody, indexerSymbol.GetMethod, "this[]");
        }

        /// <summary>
        ///     Reports direct recursive calls in the given body.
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
            if (body == null || context.SemanticModel.GetOperation(body, context.CancellationToken) is not { } root)
                return;

            var model = context.SemanticModel;
            var declaration = (member.PartialDefinitionPart ?? member).OriginalDefinition;
            var disposalMember = member.Name is "Dispose" or "DisposeAsync" || member.ExplicitInterfaceImplementations.Any(static method => method.Name is "Dispose" or "DisposeAsync");
            foreach (var operation in root.DescendantsAndSelf())
            {
                if (disposalMember)
                {
                    if (operation is IUsingDeclarationOperation local)
                        CheckResources(local.DeclarationGroup, local.IsAsynchronous);
                    else if (operation is IUsingOperation statement)
                        CheckResources(statement.Resources, statement.IsAsynchronous);
                }

                if (operation is ICollectionExpressionOperation { Syntax: CollectionExpressionSyntax collection } collectionOperation)
                {
                    Check(collectionOperation.ConstructMethod, collection);
                    if (member.Name == "Add")
                    {
                        foreach (var element in collection.Elements)
                        {
                            if (element is ExpressionElementSyntax item)
                                Check(LiteralFacts.GetCollectionAdd(item, model), item.Expression);
                            else if (element is SpreadElementSyntax spreadElement && model.GetOperation(spreadElement) is ISpreadOperation { ElementType: { } elementType })
                                Check(LiteralFacts.GetCollectionAdd(spreadElement, model, SyntaxFactory.DefaultExpression(SyntaxFactory.ParseTypeName(elementType.ToMinimalDisplayString(model, spreadElement.SpanStart)))), spreadElement.Expression);
                        }
                    }
                }

                if (member.MethodKind == MethodKind.Conversion)
                {
                    switch (operation)
                    {
                        case IConversionOperation conversion when conversion.GetConversion().IsTupleConversion:
                            CheckTupleConversion(conversion.Operand.Type, conversion.Type, conversion.Syntax, !conversion.IsImplicit);
                            break;

                        case IForEachLoopOperation { Syntax: ForEachStatementSyntax statement }:
                            var info = model.GetForEachStatementInfo(statement);
                            Check(info.ElementConversion.MethodSymbol, statement.Expression);
                            if (info.ElementConversion.IsTupleConversion)
                                CheckTupleConversion(info.ElementType, model.GetTypeInfo(statement.Type).Type, statement.Expression, true);
                            break;

                        case ISpreadOperation spread:
                            Check(spread.ElementConversion.MethodSymbol, spread.Operand.Syntax);
                            break;

                        case ICompoundAssignmentOperation compound:
                            Check(compound.InConversion.MethodSymbol, compound.Syntax);
                            Check(compound.OutConversion.MethodSymbol, compound.Syntax);
                            break;

                        case IIncrementOrDecrementOperation { OperatorMethod: null, Target.Type: INamedTypeSymbol { SpecialType: SpecialType.None } operand } increment:
                            CheckIncrement(operand, increment.Syntax);
                            break;
                    }
                }

                if (operation is IForEachLoopOperation { Syntax: CommonForEachStatementSyntax loop })
                {
                    if ((member.Name == "Deconstruct" || member.MethodKind == MethodKind.Conversion) && loop is ForEachVariableStatementSyntax variables)
                        CheckDeconstruction(model.GetDeconstructionInfo(variables), loop.Expression);
                    else if (IsEnumerationMember())
                        CheckEnumeration(model.GetForEachStatementInfo(loop), loop.Expression);
                }
                else if (operation is ISpreadOperation { Syntax: SpreadElementSyntax spread } && IsEnumerationMember())
                {
                    var statement = SyntaxFactory.ForEachStatement(SyntaxFactory.IdentifierName("var"), SyntaxFactory.Identifier("item"), spread.Expression, SyntaxFactory.Block());
                    if (model.TryGetSpeculativeSemanticModel(spread.SpanStart, statement, out var binding))
                        CheckEnumeration(binding.GetForEachStatementInfo(statement), spread.Expression);
                }
                else if (operation is IDeconstructionAssignmentOperation { Syntax: AssignmentExpressionSyntax deconstruction } && (member.Name == "Deconstruct" || member.MethodKind == MethodKind.Conversion))
                {
                    CheckDeconstruction(model.GetDeconstructionInfo(deconstruction), deconstruction.Right);
                }
                else if (operation is IBinaryOperation { OperatorMethod: { } binary } logical && ((logical.OperatorKind == BinaryOperatorKind.ConditionalAnd && member.Name == "op_False") || (logical.OperatorKind == BinaryOperatorKind.ConditionalOr && member.Name == "op_True")))
                {
                    var test = binary.ContainingType.GetMembers(member.Name).OfType<IMethodSymbol>().FirstOrDefault(candidate => candidate.Parameters.Length == 1 && SymbolEqualityComparer.Default.Equals(candidate.Parameters[0].Type, binary.Parameters[0].Type));
                    Check(test, logical.LeftOperand.Syntax);
                }
                else if (operation is ITupleBinaryOperation { Syntax: BinaryExpressionSyntax comparison } tuple && member.Name is "op_Equality" or "op_Inequality")
                {
                    CheckTuple(comparison, tuple);
                }

                var method = operation switch
                {
                    IAwaitOperation { Syntax: AwaitExpressionSyntax awaitExpression } when member.Name == "GetResult" => model.GetAwaitExpressionInfo(awaitExpression).GetResultMethod,
                    IRecursivePatternOperation pattern when member.Name == "Deconstruct" => pattern.DeconstructSymbol as IMethodSymbol,
                    IImplicitIndexerReferenceOperation index when index.LengthSymbol is IPropertySymbol length && member.Name == length.GetMethod?.Name && UsesLength(index.Argument) => length.GetMethod,
                    IImplicitIndexerReferenceOperation index when index.IndexerSymbol is IPropertySymbol property => GetAccessor(index, property, member),
                    IImplicitIndexerReferenceOperation index => index.IndexerSymbol as IMethodSymbol,
                    IListPatternOperation list when list.LengthSymbol is IPropertySymbol length && member.Name == length.GetMethod?.Name && (list.Patterns.Length != 1 || list.Patterns[0] is not ISlicePatternOperation { Pattern: null or IDiscardPatternOperation }) => length.GetMethod,
                    ISlicePatternOperation { Pattern: not null and not IDiscardPatternOperation, SliceSymbol: IPropertySymbol slice } => slice.GetMethod,
                    ISlicePatternOperation { Pattern: not null and not IDiscardPatternOperation, SliceSymbol: IMethodSymbol slice } => slice,
                    IListPatternOperation list when list.IndexerSymbol is IPropertySymbol indexer && list.Patterns.Any(static pattern => pattern is not (ISlicePatternOperation or IDiscardPatternOperation)) => indexer.GetMethod,
                    IInvocationOperation invocation when invocation.Syntax is not ConstructorInitializerSyntax => invocation.TargetMethod,
                    IObjectCreationOperation creation => creation.Constructor,
                    IUnaryOperation unary => unary.OperatorMethod,
                    IBinaryOperation binary => binary.OperatorMethod,
                    IIncrementOrDecrementOperation increment => increment.OperatorMethod,
                    ICompoundAssignmentOperation compound => compound.OperatorMethod,
                    IConversionOperation conversion => conversion.OperatorMethod,
                    IPropertyReferenceOperation property => GetAccessor(property, property.Property, member),
                    IEventAssignmentOperation { EventReference: IEventReferenceOperation reference } assignment => assignment.Adds ? reference.Event.AddMethod : reference.Event.RemoveMethod,
                    _ => null
                };
                if (method != null)
                {
                    var site = operation switch
                    {
                        IAwaitOperation awaitOperation => awaitOperation.Operation,
                        IPatternOperation { Parent: IIsPatternOperation test } => test.Value,
                        IEventAssignmentOperation assignment => assignment.EventReference,
                        IPropertyReferenceOperation { Parent: IInvocationOperation { TargetMethod.MethodKind: MethodKind.DelegateInvoke } call } when call.Instance == operation => call,
                        _ => operation
                    };
                    Check(method, site.Syntax);
                }

                void Check(IMethodSymbol? candidate, SyntaxNode site)
                {
                    if (candidate == null)
                        return;

                    candidate = candidate.ReducedFrom ?? candidate;
                    if (!SymbolEqualityComparer.Default.Equals(declaration, (candidate.PartialDefinitionPart ?? candidate).OriginalDefinition))
                        return;

                    var parent = operation.Parent;
                    while (parent != null && parent != root && parent is not (ILocalFunctionOperation or IAnonymousFunctionOperation or INameOfOperation))
                        parent = parent.Parent;

                    if (parent == root)
                        context.ReportDiagnostic(Diagnostic.Create(Rule, site.GetLocation(), displayName));
                }

                void CheckResources(IOperation resources, bool asynchronous)
                {
                    if (resources is IVariableDeclarationGroupOperation group)
                    {
                        foreach (var declarationGroup in group.Declarations)
                        {
                            foreach (var variable in declarationGroup.Declarators)
                            {
                                if (variable.Initializer?.Value.Syntax is ExpressionSyntax value)
                                    Check(GetDispose(model, value, variable.Symbol.Type, asynchronous), value);
                            }
                        }
                    }
                    else if (resources.Type != null && resources.Syntax is ExpressionSyntax expression)
                    {
                        Check(GetDispose(model, expression, resources.Type, asynchronous), expression);
                    }
                }

                bool IsEnumerationMember() => disposalMember || member.Name is "GetEnumerator" or "GetAsyncEnumerator" or "MoveNext" or "MoveNextAsync" or "get_Current";

                void CheckEnumeration(ForEachStatementInfo info, ExpressionSyntax collectionExpression)
                {
                    var disposal = info.DisposeMethod;
                    if (disposal?.ContainingType.TypeKind == TypeKind.Interface && info.GetEnumeratorMethod?.ReturnType is { } enumerator && (enumerator.IsValueType || enumerator.IsSealed))
                        disposal = enumerator.FindImplementationForInterfaceMember(disposal) as IMethodSymbol;

                    Check(info.GetEnumeratorMethod, collectionExpression);
                    Check(info.MoveNextMethod, collectionExpression);
                    Check(info.CurrentProperty?.GetMethod, collectionExpression);
                    Check(disposal, collectionExpression);
                }

                void CheckDeconstruction(DeconstructionInfo info, ExpressionSyntax value)
                {
                    Check(info.Method, value);
                    if (info.Nested.IsDefaultOrEmpty)
                        return;

                    var pending = new Stack<(DeconstructionInfo Info, ExpressionSyntax Value)>();
                    pending.Push((info, value));
                    while (pending.Count > 0)
                    {
                        var (current, source) = pending.Pop();
                        var tuple = SyntaxHelpers.UnwrapParentheses(source) as TupleExpressionSyntax;
                        for (var i = 0; i < current.Nested.Length; i = i.WrappingAdd(1))
                        {
                            var item = current.Nested[i];
                            var element = tuple != null && i < tuple.Arguments.Count ? tuple.Arguments[i].Expression : source;
                            Check(item.Method, element);
                            Check(item.Conversion?.MethodSymbol, element);
                            if (!item.Nested.IsDefaultOrEmpty)
                                pending.Push((item, element));
                        }
                    }
                }

                void CheckTupleConversion(ITypeSymbol? source, ITypeSymbol? target, SyntaxNode site, bool explicitConversion)
                {
                    if (source is not INamedTypeSymbol { IsTupleType: true } from || target is not INamedTypeSymbol { IsTupleType: true } to || from.TupleElements.Length != to.TupleElements.Length)
                        return;

                    var pending = new Stack<(INamedTypeSymbol Source, INamedTypeSymbol Target)>();
                    pending.Push((from, to));
                    while (pending.Count > 0)
                    {
                        var (left, right) = pending.Pop();
                        for (var i = 0; i < left.TupleElements.Length; i = i.WrappingAdd(1))
                        {
                            var input = left.TupleElements[i].Type;
                            var output = right.TupleElements[i].Type;
                            if (SymbolEqualityComparer.Default.Equals(input, output))
                                continue;

                            if (input is INamedTypeSymbol { IsTupleType: true } first && output is INamedTypeSymbol { IsTupleType: true } second && first.TupleElements.Length == second.TupleElements.Length)
                            {
                                pending.Push((first, second));
                            }
                            else
                            {
                                var value = SyntaxFactory.DefaultExpression(SyntaxFactory.ParseTypeName(input.ToMinimalDisplayString(model, site.SpanStart)));
                                Check(model.ClassifyConversion(site.SpanStart, value, output, explicitConversion).MethodSymbol, site);
                            }
                        }
                    }
                }

                void CheckIncrement(INamedTypeSymbol operand, SyntaxNode site)
                {
                    ITypeSymbol? numeric = null;
                    for (var type = operand; type != null; type = type.BaseType)
                    {
                        foreach (var candidate in type.GetMembers("op_Implicit").OfType<IMethodSymbol>())
                        {
                            var result = candidate.ReturnType;
                            if (!NumericFacts.IsIntegral(result) && result.SpecialType is not (SpecialType.System_Single or SpecialType.System_Double or SpecialType.System_Decimal))
                                continue;

                            if (model.Compilation.ClassifyConversion(operand, result).IsImplicit && (numeric == null || model.Compilation.ClassifyConversion(result, numeric).IsImplicit))
                                numeric = result;
                        }
                    }

                    if (numeric != null)
                    {
                        Check(model.Compilation.ClassifyConversion(operand, numeric).MethodSymbol, site);
                        Check(model.Compilation.ClassifyConversion(numeric, operand).MethodSymbol, site);
                    }
                }

                void CheckTuple(BinaryExpressionSyntax comparison, ITupleBinaryOperation tuple)
                {
                    var pending = new Stack<(ExpressionSyntax Left, ExpressionSyntax Right, ITypeSymbol? Type)>();
                    pending.Push((comparison.Left, comparison.Right, tuple.LeftOperand.Type));
                    while (pending.Count > 0)
                    {
                        var (left, right, type) = pending.Pop();
                        if (type is INamedTypeSymbol { IsTupleType: true } pair)
                        {
                            for (var i = 0; i < pair.TupleElements.Length; i = i.WrappingAdd(1))
                            {
                                var component = pair.TupleElements[i];
                                pending.Push((Element(left, i), Element(right, i), component.Type));
                            }
                        }
                        else
                        {
                            var binary = SyntaxFactory.BinaryExpression(comparison.Kind(), left, right);
                            Check(model.GetSpeculativeSymbolInfo(comparison.SpanStart, binary, SpeculativeBindingOption.BindAsExpression).Symbol as IMethodSymbol, comparison);
                        }
                    }

                    static ExpressionSyntax Element(ExpressionSyntax operand, int index) => SyntaxHelpers.UnwrapParentheses(operand) is TupleExpressionSyntax expression && index < expression.Arguments.Count ? expression.Arguments[index].Expression : SyntaxFactory.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, SyntaxFactory.ParenthesizedExpression(operand), SyntaxFactory.IdentifierName("Item" + index.WrappingAdd(1)));
                }
            }
        }

        /// <summary>
        ///     Resolves pattern disposal or the concrete implementation of the disposal interface.
        /// </summary>
        /// <param name="model">The semantic model of the resource.</param>
        /// <param name="resource">The resource expression.</param>
        /// <param name="type">The resource type.</param>
        /// <param name="asynchronous">Whether the declaration uses asynchronous disposal.</param>
        /// <returns>The disposal method when the call target can be determined.</returns>
        private static IMethodSymbol? GetDispose(SemanticModel model, ExpressionSyntax resource, ITypeSymbol type, bool asynchronous)
        {
            if (model.GetConstantValue(resource) is { HasValue: true, Value: null })
                return null;

            var name = asynchronous ? "DisposeAsync" : "Dispose";
            if ((asynchronous && type.TypeKind != TypeKind.Interface) || type.IsRefLikeType)
            {
                var position = resource.SpanStart;
                var receiver = SyntaxFactory.DefaultExpression(SyntaxFactory.ParseTypeName(type.ToMinimalDisplayString(model, position)));
                var invocation = SyntaxFactory.InvocationExpression(SyntaxFactory.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, receiver, SyntaxFactory.IdentifierName(name)));
                if (model.GetSpeculativeSymbolInfo(position, invocation, SpeculativeBindingOption.BindAsExpression).Symbol is IMethodSymbol { IsStatic: false, ReducedFrom: null } method)
                    return method;
            }

            if (!type.IsValueType && !type.IsSealed)
            {
                if (model.GetOperation(resource) is not IObjectCreationOperation { Type: { } created } || model.GetConversion(resource).IsUserDefined)
                    return null;

                type = created;
            }

            var contract = asynchronous ? "System.IAsyncDisposable" : "System.IDisposable";
            foreach (var item in type.AllInterfaces)
            {
                if (HelperFacts.IsFrameworkType(item, contract) && item.GetMembers(name).FirstOrDefault() is IMethodSymbol dispose)
                    return type.FindImplementationForInterfaceMember(dispose) as IMethodSymbol;
            }

            return null;
        }

        /// <summary>
        ///     Checks whether a range or index needs the receiver length.
        /// </summary>
        /// <param name="argument">The argument of the implicit indexer.</param>
        /// <returns>Whether the lowering uses the length property.</returns>
        private static bool UsesLength(IOperation argument)
        {
            if (argument is not IRangeOperation range)
                return true;

            return range.RightOperand == null || !FromStart(range.RightOperand) || (range.LeftOperand != null && !FromStart(range.LeftOperand));

            static bool FromStart(IOperation bound) => bound is IConversionOperation { IsImplicit: true, Operand.Type.SpecialType: SpecialType.System_Int32 };
        }

        /// <summary>
        ///     Selects the property accessor actually invoked by a read or write.
        /// </summary>
        /// <param name="reference">The property or indexer reference.</param>
        /// <param name="property">The selected property.</param>
        /// <param name="member">The accessor being analyzed.</param>
        /// <returns>The selected getter or setter, or <see langword="null" /> if that accessor is not available.</returns>
        private static IMethodSymbol? GetAccessor(IOperation reference, IPropertySymbol property, IMethodSymbol member)
        {
            var target = reference;
            while (target.Parent is ITupleOperation)
                target = target.Parent;

            if (property.RefKind == RefKind.None && ((target.Parent is IAssignmentOperation assignment && assignment.Target == target) || target.Parent is IIncrementOrDecrementOperation))
            {
                if (target.Parent is ISimpleAssignmentOperation or IDeconstructionAssignmentOperation || member.MethodKind == MethodKind.PropertySet)
                    return property.SetMethod;
            }

            return property.GetMethod;
        }
    }
}