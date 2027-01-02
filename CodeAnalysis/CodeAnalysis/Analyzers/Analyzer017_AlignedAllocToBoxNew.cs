using System;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Requires the manual "allocate one element, copy the value into
    ///     it, store the pointer" sequence to be replaced by <c>Box.New</c>.
    /// </summary>
    /// <remarks>
    ///     The manual sequence repeats the allocation and the copy at every collection, and it
    ///     is easy to allocate a pointer without ever copying the value into it. <c>Box.New</c>
    ///     performs both steps in one place and keeps the ownership of the boxed value visible.
    /// </remarks>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    internal sealed class Analyzer017_AlignedAllocToBoxNew : DiagnosticAnalyzer
    {
        /// <summary>
        ///     The id of the rule reported by this analyzer.
        /// </summary>
        public const string DIAGNOSTIC_ID = SR.DIAGNOSTIC_ID_DESIGN + "017";

        /// <summary>
        ///     The title of the rule.
        /// </summary>
        private static readonly LocalizableString Title = "Use Box.New instead of manual alloc and copy";

        /// <summary>
        ///     The message of the rule.
        /// </summary>
        private static readonly LocalizableString MessageFormat = "Replace AlignedAlloc + Unsafe.AsRef assignment with Box.New";

        /// <summary>
        ///     Flags the four-statement manual boxing sequence.
        /// </summary>
        private static readonly DiagnosticDescriptor Rule = new(DIAGNOSTIC_ID, Title, MessageFormat, SR.CATEGORY_SAFETY, DiagnosticSeverity.Error, true);

        /// <summary>
        ///     Gets the rule reported by this analyzer.
        /// </summary>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        /// <summary>
        ///     Registers the block callback.
        /// </summary>
        /// <param name="context">The analysis context of the compilation.</param>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSyntaxNodeAction(AnalyzeBlock, SyntaxKind.Block);
        }

        /// <summary>
        ///     Reports a block that allocates a single element, copies a value into
        ///     it with <see cref="Unsafe.AsRef{T}(void*)" /> and then stores the resulting
        ///     pointer.
        /// </summary>
        /// <param name="context">The syntax context of the block.</param>
        /// <remarks>
        ///     The sequence is matched statement by statement: a value declaration, a handle declaration initialised
        ///     by <c>NativeMemoryAllocator.AlignedAlloc&lt;T&gt;</c>, an
        ///     <c>
        ///         Unsafe.AsRef&lt;T&gt;(handle) =
        ///         value
        ///     </c>
        ///     assignment and a field or property assignment of the handle. The handle must not be
        ///     referenced anywhere else in the block, because otherwise the rewrite would drop its remaining uses.
        /// </remarks>
        private static void AnalyzeBlock(SyntaxNodeAnalysisContext context)
        {
            var block = (BlockSyntax)context.Node;
            var statements = block.Statements;
            if (statements.Count < 4)
                return;

            var semanticModel = context.SemanticModel;
            for (var index = 0; index <= statements.Count.WrappingSub(4); index = index.WrappingAdd(1))
            {
                if (!TryGetLocalDeclaration(statements[index], out _, out _) || !TryGetLocalDeclaration(statements[index.WrappingAdd(1)], out _, out var handleInitializer))
                    continue;

                if (statements[index.WrappingAdd(2)] is not ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax asRefAssignment } || statements[index.WrappingAdd(3)] is not ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax handleAssignment })
                    continue;

                if (!asRefAssignment.IsKind(SyntaxKind.SimpleAssignmentExpression) || !handleAssignment.IsKind(SyntaxKind.SimpleAssignmentExpression))
                    continue;

                if (GetDeclaredLocalSymbol(statements[index], semanticModel) is not ILocalSymbol { Type: { IsUnmanagedType: true, IsValueType: true } valueType, IsConst: false, RefKind: RefKind.None } valueSymbol || statements[index] is LocalDeclarationStatementSyntax { UsingKeyword.RawKind: not 0 })
                    continue;

                if (!IsSingleElementAllocation(handleInitializer, valueType, semanticModel))
                    continue;

                var handleSymbol = GetDeclaredLocalSymbol(statements[index.WrappingAdd(1)], semanticModel);
                if (handleSymbol == null || !IsUnsafeAsRefAssignment(asRefAssignment, valueType, handleSymbol, valueSymbol, semanticModel))
                    continue;

                if (!IsSameSymbol(handleAssignment.Right, handleSymbol, semanticModel) || handleAssignment.Left.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>().Any(identifier => IsSameSymbol(identifier, handleSymbol, semanticModel)))
                    continue;

                var fieldSymbol = semanticModel.GetSymbolInfo(handleAssignment.Left).Symbol;
                var fieldType = fieldSymbol switch
                {
                    IFieldSymbol field => field.Type,
                    IPropertySymbol property => property.Type,
                    _ => null
                };

                if (fieldType == null || !SymbolEqualityComparer.Default.Equals(fieldType, semanticModel.GetTypeInfo(handleInitializer).Type))
                    continue;

                if (HasOtherReferences(block, handleSymbol, statements[index.WrappingAdd(1)], statements[index.WrappingAdd(2)], statements[index.WrappingAdd(3)], semanticModel))
                    continue;

                context.ReportDiagnostic(Diagnostic.Create(Rule, Location.Create(context.Node.SyntaxTree, TextSpan.FromBounds(statements[index].SpanStart, statements[index.WrappingAdd(3)].Span.End))));
                index = index.WrappingAdd(3);
            }
        }

        /// <summary>
        ///     Reads a single-variable local declaration statement.
        /// </summary>
        /// <param name="statement">The statement to inspect.</param>
        /// <param name="name">
        ///     The declared variable name, or <see cref="string.Empty" /> when the statement does not match.
        /// </param>
        /// <param name="initializer">
        ///     The initializer expression, or <see langword="null" /> when the statement does not match.
        /// </param>
        /// <returns>
        ///     <see langword="true" /> when the statement is a single-variable local
        ///     declaration with an initializer; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     Multi-variable declarations are skipped, because the statement index would then cover
        ///     more than one value and the four-statement window would no longer describe the sequence.
        /// </remarks>
        private static bool TryGetLocalDeclaration(StatementSyntax statement, out string name, out ExpressionSyntax initializer)
        {
            name = string.Empty;
            initializer = null!;
            if (statement is not LocalDeclarationStatementSyntax { Declaration.Variables.Count: 1 } declaration)
                return false;

            var variable = declaration.Declaration.Variables[0];
            if (variable.Initializer == null)
                return false;

            name = variable.Identifier.ValueText;
            initializer = variable.Initializer.Value;
            return true;
        }

        /// <summary>
        ///     Determines whether the initializer is
        ///     <c>NativeMemoryAllocator.AlignedAlloc&lt;T&gt;</c> for one element of the given type.
        /// </summary>
        /// <param name="initializer">The initializer of the handle declaration.</param>
        /// <param name="valueType">The type of the value that is copied into the allocation.</param>
        /// <param name="semanticModel">The semantic model used to resolve the allocation and the type argument.</param>
        /// <returns>
        ///     <see langword="true" /> when the initializer allocates exactly one element
        ///     of <paramref name="valueType" />; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     The element count must be the constant <c>1</c>, either written directly or wrapped in
        ///     the corresponding <c>From*Unchecked</c> conversion helper that <c>Box.New</c> itself uses.
        /// </remarks>
        private static bool IsSingleElementAllocation(ExpressionSyntax initializer, ITypeSymbol valueType, SemanticModel semanticModel)
        {
            if (SyntaxHelpers.UnwrapContext(initializer) is not InvocationExpressionSyntax { ArgumentList.Arguments.Count: 1 } allocation || semanticModel.GetSymbolInfo(allocation).Symbol is not IMethodSymbol { Name: "AlignedAlloc", IsGenericMethod: true, TypeArguments.Length: 1 } allocator)
                return false;

            if (allocator.ContainingType.ToDisplayString() != SR.NATIVE_COLLECTIONS_NAMESPACE + ".NativeMemoryAllocator" || !SymbolEqualityComparer.Default.Equals(allocator.TypeArguments[0], valueType))
                return false;

            var count = allocation.ArgumentList.Arguments[0].Expression;
            return !semanticModel.GetConversion(count).IsUserDefined && IsConstantOne(count, semanticModel);
        }

        /// <summary>
        ///     Determines whether the expression denotes the numeric value <c>1</c>.
        /// </summary>
        /// <param name="expression">The expression to inspect.</param>
        /// <param name="semanticModel">The semantic model used to evaluate constants.</param>
        /// <returns>
        ///     <see langword="true" /> when the expression denotes <c>1</c>; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     A conversion helper such as <c>Usize.FromI32Unchecked(1)</c> is not a constant expression,
        ///     so recognized helpers and built-in integral casts are unwrapped before the constant is evaluated.
        /// </remarks>
        private static bool IsConstantOne(ExpressionSyntax expression, SemanticModel semanticModel)
        {
            while (true)
            {
                expression = SyntaxHelpers.UnwrapContext(expression);
                var constant = semanticModel.GetConstantValue(expression);
                if (constant.HasValue)
                {
                    return constant.Value switch
                    {
                        int value => value == 1,
                        uint value => value == 1U,
                        long value => value == 1L,
                        ulong value => value == 1UL,
                        short value => I32.FromI16Unchecked(value) == 1,
                        ushort value => I32.FromU16Unchecked(value) == 1,
                        byte value => I32.FromU8Unchecked(value) == 1,
                        sbyte value => I32.FromI8Unchecked(value) == 1,
                        char value => I32.FromCharUnchecked(value) == 1,
                        _ => false
                    };
                }

                switch (expression)
                {
                    case InvocationExpressionSyntax { ArgumentList.Arguments.Count: 1 } invocation when IsUncheckedConversionHelper(invocation, semanticModel):
                        expression = invocation.ArgumentList.Arguments[0].Expression;
                        continue;

                    case CastExpressionSyntax cast when semanticModel.GetOperation(cast) is IConversionOperation { OperatorMethod: null, Operand.Type: { } source, Type: { } target } && NumericFacts.IsIntegral(source) && NumericFacts.IsIntegral(target):
                        expression = cast.Expression;
                        continue;

                    default:
                        return false;
                }
            }
        }

        /// <summary>
        ///     Determines whether an invocation is one of the library's unchecked numeric conversion helpers.
        /// </summary>
        /// <param name="invocation">The invocation to inspect.</param>
        /// <param name="semanticModel">The semantic model used to resolve the invocation.</param>
        /// <returns>
        ///     <see langword="true" /> when the invocation is a recognized conversion helper; otherwise,
        ///     <see langword="false" />.
        /// </returns>
        private static bool IsUncheckedConversionHelper(InvocationExpressionSyntax invocation, SemanticModel semanticModel) => semanticModel.GetSymbolInfo(invocation).Symbol is IMethodSymbol method && method.Name.StartsWith("From", StringComparison.Ordinal) && method.Name.EndsWith("Unchecked", StringComparison.Ordinal) && HelperFacts.IsNumericConversion(method);

        /// <summary>
        ///     Determines whether the assignment is <c>Unsafe.AsRef&lt;T&gt;(handle) = value</c>.
        /// </summary>
        /// <param name="assignment">The assignment to inspect.</param>
        /// <param name="valueType">
        ///     The type that <see cref="Unsafe.AsRef{T}(void*)" /> must
        ///     request.
        /// </param>
        /// <param name="handleSymbol">The symbol of the pointer variable that receives the allocation.</param>
        /// <param name="valueSymbol">The symbol of the value variable that is copied into the allocation.</param>
        /// <param name="semanticModel">
        ///     The semantic model used to resolve the invoked method and variable references.
        /// </param>
        /// <returns>
        ///     <see langword="true" /> when the assignment copies the value represented by
        ///     <paramref name="valueSymbol" />
        ///     into the allocation; otherwise, <see langword="false" />.
        /// </returns>
        private static bool IsUnsafeAsRefAssignment(AssignmentExpressionSyntax assignment, ITypeSymbol valueType, ISymbol handleSymbol, ISymbol valueSymbol, SemanticModel semanticModel)
        {
            if (SyntaxHelpers.UnwrapParentheses(assignment.Left) is not InvocationExpressionSyntax { ArgumentList.Arguments.Count: 1 } invocation || semanticModel.GetSymbolInfo(invocation).Symbol is not IMethodSymbol { Name: "AsRef", IsGenericMethod: true, TypeArguments.Length: 1 } asRefMethod)
                return false;

            if (!HelperFacts.IsFrameworkType(asRefMethod.ContainingType, SR.UNSAFE_TYPE_NAME) || !SymbolEqualityComparer.Default.Equals(asRefMethod.TypeArguments[0], valueType))
                return false;

            return IsSameSymbol(invocation.ArgumentList.Arguments[0].Expression, handleSymbol, semanticModel) && IsSameSymbol(assignment.Right, valueSymbol, semanticModel);
        }

        /// <summary>
        ///     Determines whether an expression resolves to the expected symbol.
        /// </summary>
        /// <param name="expression">The expression to inspect.</param>
        /// <param name="expectedSymbol">The symbol the expression must resolve to.</param>
        /// <param name="semanticModel">The semantic model used to resolve the expression.</param>
        /// <returns>
        ///     <see langword="true" /> when the expression resolves to the expected symbol; otherwise,
        ///     <see langword="false" />.
        /// </returns>
        private static bool IsSameSymbol(ExpressionSyntax expression, ISymbol expectedSymbol, SemanticModel semanticModel) => SymbolEqualityComparer.Default.Equals(semanticModel.GetSymbolInfo(SyntaxHelpers.UnwrapParentheses(expression)).Symbol, expectedSymbol);

        /// <summary>
        ///     Gets the symbol declared by a single-variable local declaration.
        /// </summary>
        /// <param name="statement">The local declaration to inspect.</param>
        /// <param name="semanticModel">The semantic model used to resolve the declared symbol.</param>
        /// <returns>The declared local symbol, or <see langword="null" /> when the statement is not a matching declaration.</returns>
        private static ISymbol? GetDeclaredLocalSymbol(StatementSyntax statement, SemanticModel semanticModel)
        {
            if (statement is not LocalDeclarationStatementSyntax { Declaration.Variables.Count: 1 } declaration)
                return null;

            return semanticModel.GetDeclaredSymbol(declaration.Declaration.Variables[0]);
        }

        /// <summary>
        ///     Determines whether the handle variable is referenced by statements other than the matched sequence.
        /// </summary>
        /// <param name="block">The block that contains the sequence.</param>
        /// <param name="handleSymbol">The symbol of the handle variable.</param>
        /// <param name="declaration">The statement that declares the handle.</param>
        /// <param name="asRefUse">The statement that copies the value into the allocation.</param>
        /// <param name="assignmentUse">The statement that stores the handle.</param>
        /// <param name="semanticModel">The semantic model used to resolve variable references.</param>
        /// <returns>
        ///     <see langword="true" /> when the handle is referenced elsewhere; otherwise, <see langword="false" />.
        /// </returns>
        /// <remarks>
        ///     Any additional reference means the pointer outlives the matched statements,
        ///     so replacing them with <c>Box.New</c> would break the remaining code.
        /// </remarks>
        private static bool HasOtherReferences(BlockSyntax block, ISymbol handleSymbol, StatementSyntax declaration, StatementSyntax asRefUse, StatementSyntax assignmentUse, SemanticModel semanticModel)
        {
            foreach (var identifier in block.DescendantNodes().OfType<IdentifierNameSyntax>())
            {
                if (!SymbolEqualityComparer.Default.Equals(semanticModel.GetSymbolInfo(identifier).Symbol, handleSymbol))
                    continue;

                var parentStatement = identifier.Ancestors().OfType<StatementSyntax>().FirstOrDefault();
                if (parentStatement == declaration || parentStatement == asRefUse || parentStatement == assignmentUse)
                    continue;

                return true;
            }

            return false;
        }
    }
}