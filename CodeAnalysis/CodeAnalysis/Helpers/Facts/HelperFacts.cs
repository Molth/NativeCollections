using System;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

// ReSharper disable ALL

namespace Roslyn
{
    /// <summary>
    ///     Provides the predicates that recognize the arithmetic helper members of the analyzed library.
    /// </summary>
    /// <remarks>
    ///     The helpers are the only members that are allowed to contain <see langword="unchecked" />, so every
    ///     analyzer and code fix has to agree on which members count as helpers. Recognition is done on the resolved
    ///     symbol rather than on syntax, so a member with a similar name in another assembly is still analyzed.
    /// </remarks>
    internal static class HelperFacts
    {
        /// <summary>
        ///     Checks the resolved type against the framework or the standalone Unsafe reference.
        /// </summary>
        /// <param name="type">The declaring type of the operation.</param>
        /// <param name="name">The expected fully qualified type display name.</param>
        /// <returns>
        ///     <see langword="true" /> when the symbol denotes the requested framework type; otherwise,
        ///     <see langword="false" />.
        /// </returns>
        public static bool IsFrameworkType(INamedTypeSymbol type, string name) => type.ContainingType == null && type.ContainingAssembly.Identity is { IsStrongName: true, Name: "System.Runtime" or "System.Runtime.InteropServices" or "System.Runtime.CompilerServices.Unsafe" or "netstandard" or "mscorlib" or "System.Private.CoreLib" } && type.ToDisplayString() == name;

        /// <summary>
        ///     Gets the argument supplied to a parameter of a resolved fixed-arity call.
        /// </summary>
        /// <param name="invocation">The invocation to inspect.</param>
        /// <param name="method">The method selected by overload resolution.</param>
        /// <param name="ordinal">The zero-based parameter ordinal.</param>
        /// <returns>The argument, or <see langword="null" /> when the parameter was omitted.</returns>
        public static ArgumentSyntax? GetArgument(InvocationExpressionSyntax invocation, IMethodSymbol method, int ordinal)
        {
            var arguments = invocation.ArgumentList.Arguments;
            if (ordinal >= method.Parameters.Length)
                return null;

            if (ordinal < arguments.Count && arguments[ordinal].NameColon == null)
                return arguments[ordinal];

            foreach (var argument in arguments)
            {
                if (argument.NameColon?.Name.Identifier.ValueText == method.Parameters[ordinal].Name)
                    return argument;
            }

            return null;
        }

        /// <summary>
        ///     Compares references, including the receivers of instance members and the indices of element accesses.
        /// </summary>
        /// <param name="left">The first operation.</param>
        /// <param name="right">The second operation.</param>
        /// <param name="allowProperty">Whether identical property references count as the same assignment target.</param>
        /// <returns>
        ///     <see langword="true" /> when the operations match the supported semantic reference structure; otherwise,
        ///     <see langword="false" />.
        /// </returns>
        public static bool SameReference(IOperation? left, IOperation? right, bool allowProperty)
        {
            if (left == null || right == null)
                return false;

            using (var other = right.DescendantsAndSelf().GetEnumerator())
            {
                foreach (var item in left.DescendantsAndSelf())
                {
                    if (!other.MoveNext() || !SymbolEqualityComparer.Default.Equals(item.Type, other.Current.Type) || item.ChildOperations.Count != other.Current.ChildOperations.Count)
                        return false;

                    var same = item switch
                    {
                        IInstanceReferenceOperation instance => other.Current is IInstanceReferenceOperation receiver && instance.ReferenceKind == receiver.ReferenceKind,
                        ILocalReferenceOperation local => other.Current is ILocalReferenceOperation variable && SymbolEqualityComparer.Default.Equals(local.Local, variable.Local),
                        IParameterReferenceOperation parameter => other.Current is IParameterReferenceOperation value && SymbolEqualityComparer.Default.Equals(parameter.Parameter, value.Parameter),
                        IFieldReferenceOperation field => other.Current is IFieldReferenceOperation member && SymbolEqualityComparer.Default.Equals(field.Field, member.Field),
                        IPropertyReferenceOperation property when allowProperty && item == left => other.Current is IPropertyReferenceOperation target && SymbolEqualityComparer.Default.Equals(property.Property, target.Property),
                        IArgumentOperation argument => other.Current is IArgumentOperation actual && SymbolEqualityComparer.Default.Equals(argument.Parameter, actual.Parameter),
                        IArrayElementReferenceOperation => other.Current is IArrayElementReferenceOperation,
                        IBinaryOperation { OperatorMethod: null } binary => other.Current is IBinaryOperation { OperatorMethod: null } sum && binary.OperatorKind == sum.OperatorKind && binary.IsChecked == sum.IsChecked,
                        IConversionOperation { OperatorMethod: null } conversion => other.Current is IConversionOperation { OperatorMethod: null } cast && conversion.IsChecked == cast.IsChecked,
                        ILiteralOperation literal => other.Current is ILiteralOperation number && Equals(literal.ConstantValue.Value, number.ConstantValue.Value),
                        _ => false
                    };
                    if (!same)
                        return false;
                }

                return !other.MoveNext();
            }
        }

        /// <summary>
        ///     Selects the sole declaration of a symbol or the first non-generated declaration when there are
        ///     several.
        /// </summary>
        /// <param name="symbol">The symbol to locate.</param>
        /// <param name="compilation">The compilation supplying generated-code options.</param>
        /// <param name="cancellationToken">The token that cancels analysis.</param>
        /// <returns>The declaration to analyze, or <see langword="null" /> if none is available.</returns>
        public static SyntaxReference? FirstDeclaration(ISymbol symbol, Compilation compilation, CancellationToken cancellationToken)
        {
            var declarations = symbol.DeclaringSyntaxReferences;
            if (declarations.Length == 1)
                return declarations[0];

            return declarations.FirstOrDefault(reference => !IsGenerated(reference.SyntaxTree, compilation, cancellationToken));
        }

        /// <summary>
        ///     Checks generated-code configuration and the conventional generated file names and headers.
        /// </summary>
        /// <param name="tree">The syntax tree to classify.</param>
        /// <param name="compilation">The compilation supplying generated-code options.</param>
        /// <param name="cancellationToken">The token that cancels analysis.</param>
        /// <returns>
        ///     <see langword="true" /> when the tree contains generated code; otherwise,
        ///     <see langword="false" />.
        /// </returns>
        public static bool IsGenerated(SyntaxTree tree, Compilation compilation, CancellationToken cancellationToken)
        {
            var kind = compilation.Options.SyntaxTreeOptionsProvider?.IsGenerated(tree, cancellationToken);
            if (kind is GeneratedKind.MarkedGenerated or GeneratedKind.NotGenerated)
                return kind == GeneratedKind.MarkedGenerated;

            var name = tree.FilePath;
            var start = Math.Max(name.LastIndexOf('/'), name.LastIndexOf('\\')).WrappingAdd(1);
            if (name.IndexOf("TemporaryGeneratedFile_", start, StringComparison.OrdinalIgnoreCase) == start)
                return true;

            return name.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".g.i.cs", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".designer.cs", StringComparison.OrdinalIgnoreCase) || tree.GetRoot(cancellationToken).GetLeadingTrivia().Any(static trivia => (trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia)) && (trivia.ToString().Contains("<auto-generated") || trivia.ToString().Contains("<autogenerated")));
        }

        /// <summary>
        ///     Identifies a numeric wrapper conversion by its source, result and canonical method name.
        /// </summary>
        /// <param name="method">The resolved method.</param>
        /// <returns>
        ///     <see langword="true" /> when the call converts a single value to the wrapper's numeric type;
        ///     otherwise, <see langword="false" />.
        /// </returns>
        public static bool IsNumericConversion(IMethodSymbol method)
        {
            if (method is not { Arity: 0, RefKind: RefKind.None, Parameters.Length: 1 } || method.Parameters[0].RefKind != RefKind.None || !IsWrappingHelper(method) || NumericFacts.GetHelperTypeName(method.ReturnType) != method.ContainingType.Name || NumericFacts.GetHelperTypeName(method.Parameters[0].Type) is not { } source)
                return false;

            return method.Name == "From" + source || method.Name == "From" + source + "Unchecked";
        }

        /// <summary>
        ///     Determines whether the method belongs to the group of the arithmetic
        ///     helpers and conversions of <c>NativeCollections</c> or <c>Roslyn</c> that may contain
        ///     <see langword="checked" /> or <see langword="unchecked" /> arithmetic themselves.
        /// </summary>
        /// <param name="method">The method to classify.</param>
        /// <returns><see langword="true" /> when the method is a helper; otherwise, <see langword="false" />.</returns>
        /// <remarks>
        ///     A wrapping helper is a <c>Wrapping*</c> method of an <c>*Extensions</c> type, an
        ///     unchecked conversion helper is a <c>From*Unchecked</c> method of a numeric wrapper type,
        ///     and a wrapper conversion is any <c>From*</c> method of a numeric wrapper type — the
        ///     checked conversions are included, because they state the throwing behavior explicitly
        ///     and therefore never need a wrapping helper. The signature is deliberately not inspected
        ///     any further, because the helper matrix of the library is partial and differs per type.
        /// </remarks>
        public static bool IsWrappingHelper(IMethodSymbol? method)
        {
            if (method is not { IsStatic: true } || method.ContainingType is not { ContainingType: null, Arity: 0 } containingType)
                return false;

            var containingNamespace = containingType.ContainingNamespace.ToDisplayString();
            if (containingNamespace != SR.NATIVE_COLLECTIONS_NAMESPACE && containingNamespace != SR.CODE_ANALYSIS_NAMESPACE)
                return false;

            var isWrappingHelper = method.Name.StartsWith("Wrapping", StringComparison.Ordinal) && containingType.Name.EndsWith("Extensions", StringComparison.Ordinal);
            var isWrapperConversion = method.Name.StartsWith("From", StringComparison.Ordinal) && NumericFacts.IsWrapperTypeName(containingType.Name);
            return isWrappingHelper || isWrapperConversion;
        }
    }
}