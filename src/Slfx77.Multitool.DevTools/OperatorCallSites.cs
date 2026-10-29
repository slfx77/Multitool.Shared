// SPDX-License-Identifier: 0BSD

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Slfx77.Multitool.DevTools;

/// <summary>Finds only semantic operator targets within an existing authored callable's syntax boundary.</summary>
internal static class OperatorCallSites
{
    /// <summary>Visits scoped operation roots once, including implicit conversions and folded anonymous functions.</summary>
    /// <param name="owner">The existing callable or authored top-level owner.</param>
    /// <param name="scope">Its existing descendants with separate callable declarations removed.</param>
    /// <param name="model">The same captured current-source semantic model used for ordinary calls.</param>
    /// <param name="cancellationToken">Cancels root queries and operation traversal.</param>
    /// <returns>Exact operator methods or explicit unresolved runtime/public-model limitations.</returns>
    internal static IEnumerable<(SyntaxNode Site, IMethodSymbol? Symbol, string? Limitation)> Enumerate(
        SyntaxNode owner, IReadOnlyList<SyntaxNode> scope, SemanticModel model, CancellationToken cancellationToken)
    {
        var symbols = new Dictionary<(int Kind, int Start, int Length), HashSet<IMethodSymbol>>();
        var unresolved = new HashSet<(int Kind, int Start, int Length)>();
        foreach (var operation in Operations(owner, scope, model, cancellationToken))
        {
            var key = Key(operation.Syntax);
            foreach (var symbol in Methods(operation))
            {
                if (!symbols.TryGetValue(key, out var atSite))
                {
                    atSite = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
                    symbols.Add(key, atSite);
                }

                if (atSite.Add(symbol))
                {
                    yield return (operation.Syntax, symbol, null);
                }
            }

            var limitation = Limitation(operation);
            if (limitation is not null && unresolved.Add(key))
            {
                yield return (operation.Syntax, null, limitation);
            }
        }
    }

    /// <summary>Queries only uncovered authored syntax and visits each admitted operation root.</summary>
    /// <param name="owner">The exact callable or top-level owner.</param>
    /// <param name="scope">Its existing syntax boundary.</param>
    /// <param name="model">The captured semantic model.</param>
    /// <param name="cancellationToken">Cancels queries and traversal.</param>
    /// <returns>Only scoped operation nodes, including implicit conversion children.</returns>
    private static IEnumerable<IOperation> Operations(SyntaxNode owner, IReadOnlyList<SyntaxNode> scope,
        SemanticModel model, CancellationToken cancellationToken)
    {
        var allowed = scope.Select(Key).ToHashSet();
        allowed.Add(Key(owner));
        var covered = new HashSet<(int Kind, int Start, int Length)>();
        var visited = new HashSet<IOperation>(ReferenceEqualityComparer.Instance);
        foreach (var syntax in scope.Prepend(owner))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (covered.Contains(Key(syntax)))
            {
                continue;
            }

            var root = Root(syntax, model, allowed, covered, cancellationToken);
            if (root is null)
            {
                continue;
            }

            foreach (var operation in Walk(root, allowed, covered, visited, cancellationToken))
            {
                yield return operation;
            }
        }
    }

    /// <summary>Includes implicit parent operations only while they remain inside the same uncovered authored scope.</summary>
    /// <param name="syntax">One uncovered authored node.</param>
    /// <param name="model">Its captured semantic model.</param>
    /// <param name="allowed">Only this callable's kind/span identities.</param>
    /// <param name="covered">Already traversed identities.</param>
    /// <param name="cancellationToken">Cancels semantic query and ancestor climbing.</param>
    /// <returns>The admitted root, or null.</returns>
    private static IOperation? Root(SyntaxNode syntax, SemanticModel model,
        HashSet<(int Kind, int Start, int Length)> allowed, HashSet<(int Kind, int Start, int Length)> covered,
        CancellationToken cancellationToken)
    {
        var operation = model.GetOperation(syntax, cancellationToken);
        while (operation?.Parent is { } parent && allowed.Contains(Key(parent.Syntax)))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (covered.Contains(Key(parent.Syntax)))
            {
                return null;
            }

            operation = parent;
        }

        return operation;
    }

    /// <summary>Traverses only admitted operation nodes without entering separate callables or compile-time nameof work.</summary>
    /// <param name="root">One admitted semantic root.</param>
    /// <param name="allowed">The existing authored syntax boundary.</param>
    /// <param name="covered">Receives traversed syntax identities.</param>
    /// <param name="visited">Receives exact operation identities.</param>
    /// <param name="cancellationToken">Cancels traversal.</param>
    /// <returns>Operator candidates without generated-call inference.</returns>
    private static IEnumerable<IOperation> Walk(IOperation root, HashSet<(int Kind, int Start, int Length)> allowed,
        HashSet<(int Kind, int Start, int Length)> covered, HashSet<IOperation> visited,
        CancellationToken cancellationToken)
    {
        var pending = new Stack<IOperation>();
        pending.Push(root);
        while (pending.TryPop(out var current))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var key = Key(current.Syntax);
            if (!allowed.Contains(key) || !visited.Add(current))
            {
                continue;
            }

            covered.Add(key);
            if (current is INameOfOperation)
            {
                foreach (var compileTimeSyntax in current.Syntax.DescendantNodesAndSelf())
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    covered.Add(Key(compileTimeSyntax));
                }

                continue;
            }

            yield return current;
            foreach (var child in current.ChildOperations)
            {
                pending.Push(child);
            }
        }
    }

    /// <summary>Returns only methods explicitly exposed by Roslyn's five user-defined operator families.</summary>
    /// <param name="operation">One already scoped operation, including implicit conversion nodes.</param>
    /// <returns>Input conversion, operator and output conversion methods where the public model supplies them.</returns>
    private static IEnumerable<IMethodSymbol> Methods(IOperation operation)
    {
        if (operation is ICompoundAssignmentOperation compound)
        {
            if (compound.InConversion.MethodSymbol is { } input)
            {
                yield return input;
            }

            if (compound.OperatorMethod is { } binary)
            {
                yield return binary;
            }

            if (compound.OutConversion.MethodSymbol is { } output)
            {
                yield return output;
            }

            yield break;
        }

        var method = operation switch
        {
            IBinaryOperation binary => binary.OperatorMethod,
            IUnaryOperation unary => unary.OperatorMethod,
            IConversionOperation conversion => conversion.OperatorMethod,
            IIncrementOrDecrementOperation increment => increment.OperatorMethod,
            _ => null
        };
        if (method is not null)
        {
            yield return method;
        }
    }

    /// <summary>Keeps unknown operator dispatch and unavailable implicit conditional truth targets explicit.</summary>
    /// <param name="operation">The semantic operation whose declared operator methods were recorded separately.</param>
    /// <returns>A precise unresolved limitation, or null for ordinary built-ins and fully exposed operators.</returns>
    private static string? Limitation(IOperation operation)
    {
        var truth = ConditionalTruthLimitation(operation);
        if (truth is not null)
        {
            return truth;
        }

        return HasUnknownTarget(operation)
            ? "Dynamic dispatch or unresolved operator semantics; the operator target is not guessed."
            : null;
    }

    /// <summary>Records the exact implicit truth symbol absent from the public conditional binary operation model.</summary>
    /// <param name="operation">The already resolved binary operator or another operation.</param>
    /// <returns>The explicit unresolved truth limitation, without guessing a method by name.</returns>
    private static string? ConditionalTruthLimitation(IOperation operation)
    {
        if (operation is not IBinaryOperation { OperatorMethod: not null } conditional)
        {
            return null;
        }

        return conditional.OperatorKind switch
        {
            BinaryOperatorKind.ConditionalAnd =>
                "The conditional operator's implicit false target is not exposed by the public binary operation model; no target is inferred.",
            BinaryOperatorKind.ConditionalOr =>
                "The conditional operator's implicit true target is not exposed by the public binary operation model; no target is inferred.",
            _ => null
        };
    }

    /// <summary>Distinguishes unavailable dynamic/error operator targets from ordinary built-in operations.</summary>
    /// <param name="operation">One scoped semantic operation.</param>
    /// <returns>Whether its operator target remains unknown.</returns>
    private static bool HasUnknownTarget(IOperation operation)
    {
        return operation switch
        {
            IBinaryOperation binary when binary.OperatorMethod is null =>
                Unknown(binary.Type) || Unknown(binary.LeftOperand.Type) || Unknown(binary.RightOperand.Type),
            IUnaryOperation unary when unary.OperatorMethod is null => Unknown(unary.Type) ||
                                                                       Unknown(unary.Operand.Type),
            IIncrementOrDecrementOperation increment when increment.OperatorMethod is null =>
                Unknown(increment.Type) || Unknown(increment.Target.Type),
            ICompoundAssignmentOperation compound when compound.OperatorMethod is null =>
                Unknown(compound.Type) || Unknown(compound.Target.Type) || Unknown(compound.Value.Type),
            IConversionOperation conversion when conversion.OperatorMethod is null && !conversion.Conversion.IsIdentity
                =>
                Unknown(conversion.Type) || Unknown(conversion.Operand.Type),
            IInvalidOperation invalid => IsOperatorSyntax(invalid.Syntax),
            _ => false
        };
    }

    /// <summary>Limits invalid semantic sites to syntax that can invoke an overloaded operator.</summary>
    /// <param name="syntax">The actual invalid source operation, without guessing a candidate method.</param>
    /// <returns>Whether the source is an overloadable operator or user-defined conversion site.</returns>
    private static bool IsOperatorSyntax(SyntaxNode syntax)
    {
        return syntax switch
        {
            BinaryExpressionSyntax binary => binary.Kind() is not (SyntaxKind.IsExpression or SyntaxKind.AsExpression
                or SyntaxKind.CoalesceExpression),
            PrefixUnaryExpressionSyntax prefix => prefix.Kind() is SyntaxKind.UnaryPlusExpression
                or SyntaxKind.UnaryMinusExpression or SyntaxKind.LogicalNotExpression or SyntaxKind.BitwiseNotExpression
                or SyntaxKind.PreIncrementExpression or SyntaxKind.PreDecrementExpression,
            PostfixUnaryExpressionSyntax postfix => postfix.Kind() is SyntaxKind.PostIncrementExpression
                or SyntaxKind.PostDecrementExpression,
            CastExpressionSyntax => true,
            AssignmentExpressionSyntax assignment => assignment.Kind() is not (SyntaxKind.SimpleAssignmentExpression
                or SyntaxKind.CoalesceAssignmentExpression),
            _ => false
        };
    }

    /// <summary>Recognizes runtime-dependent or unresolved operand types without treating built-in arithmetic as a call.</summary>
    /// <param name="type">The actual operand or result type.</param>
    /// <returns>Whether operator binding remains unknown.</returns>
    private static bool Unknown(ITypeSymbol? type)
    {
        return type?.TypeKind is TypeKind.Dynamic or TypeKind.Error;
    }

    /// <summary>Identifies syntax within its one captured tree without depending on red-node instance caching.</summary>
    /// <param name="syntax">The operation or authored node in this callable's source tree.</param>
    /// <returns>A stable kind and exact source span for root coverage and per-site symbol deduplication.</returns>
    private static (int Kind, int Start, int Length) Key(SyntaxNode syntax)
    {
        return (syntax.RawKind, syntax.SpanStart, syntax.Span.Length);
    }
}
