using System;
using System.Collections.Generic;
using System.Linq;
using Great.Parts.Cel.Eng.Difftest.Profile;
using Great.Parts.Cel.Eng.Difftest.Sides;

namespace Great.Parts.Cel.Eng.Difftest.Compare;

/// <summary>
/// The divergence of the free type parameter of cel-go (docs/design/eng-difftest.md, "The free type parameter of cel-go"). Where a
/// <c>dyn</c> argument stands against a parameterized type, the library makes the type parameter <c>dyn</c>; cel-go leaves it free
/// and binds it by the context, so that it refuses the expression or keeps only the overloads of one type. The twin of a case puts
/// in <c>dyn()</c> the nodes that hold such a parameter, which leaves no side a type to bind.
/// </summary>
internal static class DynTwin
{
    /// <summary>The node of the signature of such a divergence: it names the cause, not the root of the case.</summary>
    internal const string Node = "dyn_type_parameter(dyn)";

    // The message of cel-go and of the library for a call that no overload takes by its static types.
    private const string NoOverloadByType = "found no matching overload";

    // The calls whose result type holds a type parameter of their first argument.
    private static readonly string[] ByFirstArgument =
    [
        ProfileTables.Index, ProfileTables.OptionalIndex, "value", "first", "last", "optional.unwrap", "unwrapOpt", "distinct", "flatten",
        "slice", "reverse", "sort",
    ];

    // The messages of cel-go when the static type that it gave a free parameter is refused.
    private static readonly string[] RefusalsOfCelGo =
    [
        NoOverloadByType, "does not support field selection", "cannot be range of a comprehension", "expected type '",
    ];

    private static readonly HashSet<string> DynVariables = new(
        ProfileTables.Variables.Where(variable => variable.Type == ProfileType.DynType).SelectMany(variable => variable.Spellings),
        StringComparer.Ordinal);

    /// <summary>
    /// Whether the free type parameter is the whole cause of a divergence. One side refuses the case by types: cel-go at check or
    /// with <c>no such overload</c> at evaluation, or the library at check for a type that holds <c>dyn</c>. The sides agree on the
    /// twin, and the side that did not refuse gives for the twin what it gives for the case, so the <c>dyn()</c> calls changed only
    /// the side that refused.
    /// </summary>
    /// <param name="divergent">The minimized case.</param>
    /// <param name="library">The outcome of the case on the library.</param>
    /// <param name="oracle">The outcome of the case on cel-go.</param>
    /// <param name="evaluate">Evaluates a case on both sides.</param>
    internal static bool Explains(
        GeneratedCase divergent,
        SideOutcome library,
        SideOutcome oracle,
        Func<GeneratedCase, (SideOutcome Library, SideOutcome Oracle)> evaluate)
    {
        bool byOracle = library.Class != OutcomeClass.CompileError && RefusedByCelGo(oracle);
        bool byLibrary = oracle.Class != OutcomeClass.CompileError && RefusedByLibrary(library);
        if (!byOracle && !byLibrary)
        {
            return false;
        }

        GeneratedCase twin = divergent with { Expression = Of(divergent.Expression) };
        if (string.Equals(twin.Text, divergent.Text, StringComparison.Ordinal))
        {
            return false;
        }

        (SideOutcome twinLibrary, SideOutcome twinOracle) = evaluate(twin);
        DivergenceKind? changed = byOracle ? DivergenceKinds.Compare(library, twinLibrary) : DivergenceKinds.Compare(oracle, twinOracle);
        return changed is null && DivergenceKinds.Compare(twinLibrary, twinOracle) is null;
    }

    /// <summary>
    /// The twin of an expression: every node below the root that may hold a free type parameter is in <c>dyn()</c>, and so is
    /// every read of a variable of a macro whose range holds a <c>dyn</c> value. The root stays as it is, since the form of the
    /// case depends on it.
    /// </summary>
    /// <param name="root">The expression.</param>
    internal static Expr Of(Expr root) => Rewrite(root, [], isRoot: true);

    private static bool RefusedByCelGo(SideOutcome outcome) => outcome.Class switch
    {
        OutcomeClass.CompileError => outcome.Stage == CompileStage.Check
            && RefusalsOfCelGo.Any(refusal => outcome.Message.Contains(refusal, StringComparison.Ordinal)),
        OutcomeClass.EvaluationError => outcome.Message.StartsWith("no such overload", StringComparison.Ordinal),
        _ => false,
    };

    private static bool RefusedByLibrary(SideOutcome outcome) =>
        outcome.Class == OutcomeClass.CompileError
        && outcome.Stage == CompileStage.Check
        && outcome.Message.Contains(NoOverloadByType, StringComparison.Ordinal)
        && outcome.Message.Contains("(dyn)", StringComparison.Ordinal);

    // The variables are those of the macros around the node whose ranges hold a dyn value.
    private static Expr Rewrite(Expr node, HashSet<string> variables, bool isRoot)
    {
        Expr Visit(Expr child) => Rewrite(child, variables, isRoot: false);
        if (node is Ident ident)
        {
            return !isRoot && variables.Contains(ident.Name) ? InDyn(node) : node;
        }

        Expr rewritten = node switch
        {
            Call call => call with { Args = [.. call.Args.Select(Visit)] },
            ListLiteral list => list with { Elements = [.. list.Elements.Select(Visit)] },
            MapLiteral map => map with { Entries = [.. map.Entries.Select(entry => entry with { Key = Visit(entry.Key), Value = Visit(entry.Value) })] },
            Select select => select with { Operand = Visit(select.Operand) },
            PresenceTest test => test with { Operand = Visit(test.Operand) },
            Comprehension macro => RewriteMacro(macro, variables),
            _ => node,
        };
        return !isRoot && HoldsFreeParameter(node, variables) ? InDyn(rewritten) : rewritten;
    }

    private static Comprehension RewriteMacro(Comprehension macro, HashSet<string> variables)
    {
        bool dynRange = HoldsDyn(macro.Range, variables);
        HashSet<string> inner = [.. variables];
        foreach (string name in new[] { macro.Variable, macro.SecondVariable }.OfType<string>())
        {
            _ = dynRange ? inner.Add(name) : inner.Remove(name);
        }

        return macro with
        {
            Range = Rewrite(macro.Range, variables, isRoot: false),
            Arguments = [.. macro.Arguments.Select(argument => Rewrite(argument, inner, isRoot: false))],
        };
    }

    // Whether the static type of the node may hold a type parameter that a dyn value stands against.
    private static bool HoldsFreeParameter(Expr node, HashSet<string> variables) => node switch
    {
        Call { Function: "or" or "orValue" } call => call.Args.Any(argument => HoldsDyn(argument, variables)),

        // The sum of two lists has the type of their elements; the sum of two scalars has no parameter.
        Call { Function: ProfileTables.Add } call => call.Args.Any(argument => IsList(argument, variables))
            && call.Args.Any(argument => HoldsDyn(argument, variables)),
        Call call => call.Args.Count > 0 && ByFirstArgument.Contains(call.Function) && HoldsDyn(call.Args[0], variables),
        Comprehension { Macro: ProfileTables.SortByMacro } macro => HoldsDyn(macro.Range, variables),
        _ => false,
    };

    private static bool IsList(Expr node, HashSet<string> variables) => node switch
    {
        ListLiteral or Comprehension => true,
        Ident ident => ProfileTables.Variables.Any(variable => variable.Type == ProfileType.ListType && variable.Spellings.Contains(ident.Name)),
        Call call => HoldsFreeParameter(call, variables),
        _ => false,
    };

    // Whether the node reads a value of the type dyn: a dyn variable, a variable of a macro over such a value, or dyn().
    private static bool HoldsDyn(Expr node, HashSet<string> variables) => node switch
    {
        Ident ident => variables.Contains(ident.Name) || DynVariables.Contains(ident.Name),
        Call { Function: ProfileTables.Dyn } => true,
        Comprehension macro => HoldsDyn(macro.Range, variables) || macro.Arguments.Any(argument => HoldsDyn(argument, variables)),
        _ => Minimizer.Children(node).Any(child => HoldsDyn(child, variables)),
    };

    private static Call InDyn(Expr node) => new(ProfileTables.Dyn, [node]);
}
