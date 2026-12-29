using System;
using System.Linq;
using Cel.Expr;
using Great.Parts.Cel.Eng.Difftest.Compare;
using Great.Parts.Cel.Eng.Difftest.Corpus;
using Great.Parts.Cel.Eng.Difftest.Profile;
using Great.Parts.Cel.Eng.Difftest.Sides;
using Xunit;

namespace Great.Parts.Cel.Eng.Tests.Difftest;

// The instance of the step of the fold of map, transformList, transformMapEntry and sortBy (docs/design/eng-difftest.md,
// "Minimization"): the sum of two lists in which cel-go and the library part, of the node that made the accumulator unknown — an
// instance of the transform (of the key for sortBy) or of the predicate — and of the next instance of the transform that is an
// error. The element of an instance is named by its first letter: u unknown, e error, v value, o another kind.
public sealed class FoldStepTests
{
    private const string TransformList = "transformList";
    private const string TransformMapEntry = "transformMapEntry";

    // ---- The instance ----

    [Theory]
    [InlineData("v1 u1 v2 e1 u2 e2", "[(u1)] + [(e1)]")]
    [InlineData("u1 u2 e1", "[(u1)] + [(e1)]")]
    [InlineData("u1 e1 e2", "[(u1)] + [(e1)]")]
    [InlineData("e1 u1", null)]
    [InlineData("e1 u1 e2", null)]
    [InlineData("u1 v1", null)]
    [InlineData("v1 e1", null)]
    [InlineData("u1 o1 e1", null)]
    [InlineData("u1 e1 o1", null)]
    [InlineData("u1", null)]
    public static void FoldStep_OfAListLiteral_IsTheFirstUnknownAndTheNextError_AndNoneWhenAnInstanceRulesItOut(string elements, string? expected)
    {
        ArgumentNullException.ThrowIfNull(elements);
        Expr macro = new Comprehension(ProfileTables.MapMacro, Literal(elements), "v", [new Ident("v")]);

        Assert.Equal(expected, Step(macro, _ => null, KindByName));
    }

    [Fact]
    public static void FoldStep_OfARangeInDyn_PutsTheElementsInDyn()
    {
        Expr range = new Call(ProfileTables.Dyn, [Literal("u1 e1")]);
        Expr macro = new Comprehension(ProfileTables.MapMacro, range, "v", [new Ident("v")]);

        Assert.Equal("[dyn(u1)] + [dyn(e1)]", Step(macro, _ => null, KindByName));
    }

    [Fact]
    public static void FoldStep_OfLiteralsOfTwoTypes_TriesTheElementsInDynWhenThoseInParenthesesDoNotCompile()
    {
        Expr range = new ListLiteral([new IntLiteral(1, IntegerForm.DecimalDigits), SignatureTests.Quoted("a")], TrailingComma: false);
        Expr macro = new Comprehension(ProfileTables.MapMacro, range, "v", [new Ident("v")]);

        // The elements in parentheses are no step: a side does not compile them, as the static types of the literals have no join.
        Assert.Equal(
            "[dyn(1)] + [dyn('a')]",
            Step(
                macro,
                _ => null,
                node => ExprPrinter.Print(node) switch
                {
                    "dyn(1)" => StepKind.Unknown,
                    "dyn('a')" => StepKind.Error,
                    _ => StepKind.Other,
                }));
    }

    [Fact]
    public static void FoldStep_OfLiteralsOfOneType_HasNoElementInDyn()
    {
        Expr range = new ListLiteral([new IntLiteral(1, IntegerForm.DecimalDigits), new IntLiteral(2, IntegerForm.DecimalDigits)], TrailingComma: false);
        Expr macro = new Comprehension(ProfileTables.MapMacro, range, "v", [new Ident("v")]);

        Assert.Null(Step(
            macro,
            _ => null,
            node => ExprPrinter.Print(node) switch
            {
                "dyn(1)" => StepKind.Unknown,
                "dyn(2)" => StepKind.Error,
                _ => StepKind.Other,
            }));
    }

    [Fact]
    public static void FoldStep_OfTransformList_PutsTheElementInPlaceOfTheSecondVariable()
    {
        Expr macro = new Comprehension(TransformList, Literal("u1 e1"), "i", [new Ident("v")]) { SecondVariable = "v" };

        Assert.Equal("[(u1)] + [(e1)]", Step(macro, _ => null, KindByName));
    }

    [Fact]
    public static void FoldStep_OfARangeThatIsNoLiteral_IndexesItsListValue()
    {
        Expr macro = new Comprehension(ProfileTables.MapMacro, new Ident("lx"), "v", [new Ident("v")]);
        Value list = SignatureTests.ListOf(SignatureTests.Int(1), SignatureTests.Int(2), SignatureTests.Int(3));

        Assert.Equal(
            "[lx[0]] + [lx[1]]",
            Step(
                macro,
                _ => list,
                node => ExprPrinter.Print(node) switch
                {
                    "lx[0]" => StepKind.Unknown,
                    "lx[1]" => StepKind.Error,
                    _ => StepKind.Value,
                }));
    }

    [Fact]
    public static void FoldStep_OfARangeWhoseValueIsNoListOfTwoElements_IsNone()
    {
        Expr macro = new Comprehension(ProfileTables.MapMacro, new Ident("lx"), "v", [new Ident("v")]);
        Value map = SignatureTests.Map((SignatureTests.Int(1), SignatureTests.Int(2)), (SignatureTests.Int(2), SignatureTests.Int(3)));

        foreach (Value? value in new Value?[] { null, SignatureTests.Int(1), SignatureTests.ListOf(SignatureTests.Int(1)), map })
        {
            Assert.Null(Step(macro, _ => value, node => ExprPrinter.Print(node).EndsWith("[0]", StringComparison.Ordinal) ? StepKind.Unknown : StepKind.Error));
        }
    }

    // cel-go keeps no order of the entries of a map, so the order of two elements is none to rely on.
    [Fact]
    public static void FoldStep_OfAMapLiteral_IsNone()
    {
        Expr range = new MapLiteral(
            [
                new MapEntry(new IntLiteral(1, IntegerForm.DecimalDigits), new Ident("u1")),
                new MapEntry(new IntLiteral(2, IntegerForm.DecimalDigits), new Ident("e1")),
            ],
            TrailingComma: false);
        Expr macro = new Comprehension(ProfileTables.MapMacro, range, "v", [new Ident("v")]);

        Assert.Null(Step(macro, _ => null, KindByName));
    }

    // An optional element leaves no element in the list when the optional is empty, and the descent does not know which.
    [Fact]
    public static void FoldStep_OfAListLiteralWithAnOptionalElement_IsNone()
    {
        Expr range = Literal("u1 e1") with { OptionalPositions = [0] };
        Expr macro = new Comprehension(ProfileTables.MapMacro, range, "v", [new Ident("v")]);

        Assert.Null(Step(macro, _ => null, KindByName));
    }

    [Theory]
    [InlineData("filter")]
    [InlineData("all")]
    [InlineData("exists")]
    [InlineData("exists_one")]
    [InlineData("transformMap")]
    [InlineData("optMap")]
    public static void FoldStep_OfAnotherMacro_IsNone(string name)
    {
        Expr macro = new Comprehension(name, Literal("u1 e1"), "v", [new Ident("v")]);

        Assert.Null(Step(macro, _ => null, KindByName));
        Assert.Null(Step(new Ident("u1"), _ => null, KindByName));
    }

    // transformMap is no macro of the step: its fold calls @mapInsert with three arguments, for which cel-go gives the error before
    // the unknown, so the unknown and the error elements agree with the library and the instance would not diverge. The shape is
    // the same as that of transformMapEntry that has the instance, with both variables and an unknown element before an error one.
    [Fact]
    public static void FoldStep_OfTransformMap_IsNone_WhereTransformMapEntryHasTheInstance()
    {
        Expr transformMap = new Comprehension("transformMap", Literal("u1 e1"), "i", [new Ident("v")]) { SecondVariable = "v" };
        Expr transformMapEntry = new Comprehension(TransformMapEntry, Literal("u1 e1"), "i", [new Ident("v")]) { SecondVariable = "v" };

        Assert.Null(Step(transformMap, _ => null, KindByName));
        Assert.Equal("[(u1)] + [(e1)]", Step(transformMapEntry, _ => null, KindByName));
    }

    // The case 1611731 of seed 20261126: lx.transformMapEntry(i, e, {…: e ? ms.f : x2}) over a list literal; the unknown x2 for one
    // element is followed by an error for the next. The elements stand in place of the second variable, the positions in place of the first.
    [Fact]
    public static void FoldStep_OfTransformMapEntry_PutsTheElementInPlaceOfTheSecondVariable()
    {
        Expr entry = new MapLiteral([new MapEntry(new Ident("i"), new Ident("e"))], TrailingComma: false);
        Expr macro = new Comprehension(TransformMapEntry, Literal("u1 e1 e2"), "i", [entry]) { SecondVariable = "e" };

        Assert.Equal("[{(0): (u1)}] + [{(1): (e1)}]", Step(macro, _ => null, node => KindByName(((MapLiteral)node).Entries[0].Value)));
    }

    // The same over a range that is no literal, whose elements are read as range[i] by their positions.
    [Fact]
    public static void FoldStep_OfTransformMapEntryOverAListValue_IndexesTheList()
    {
        Expr entry = new MapLiteral([new MapEntry(new Ident("i"), new Ident("e"))], TrailingComma: false);
        Expr macro = new Comprehension(TransformMapEntry, new Ident("lx"), "i", [entry]) { SecondVariable = "e" };
        Value list = SignatureTests.ListOf(SignatureTests.Int(1), SignatureTests.Int(2), SignatureTests.Int(3));

        Assert.Equal(
            "[{0: lx[0]}] + [{1: lx[1]}]",
            Step(
                macro,
                _ => list,
                node => ExprPrinter.Print(node) switch
                {
                    "{0: lx[0]}" => StepKind.Unknown,
                    "{1: lx[1]}" => StepKind.Error,
                    _ => StepKind.Value,
                }));
    }

    // transformMapEntry over a map has no order that cel-go keeps, so it gives no instance, as map does.
    [Fact]
    public static void FoldStep_OfTransformMapEntryOverAMap_IsNone()
    {
        Expr range = new MapLiteral(
            [
                new MapEntry(new IntLiteral(1, IntegerForm.DecimalDigits), new Ident("u1")),
                new MapEntry(new IntLiteral(2, IntegerForm.DecimalDigits), new Ident("e1")),
            ],
            TrailingComma: false);
        Expr macro = new Comprehension(TransformMapEntry, range, "k", [new Ident("v")]) { SecondVariable = "v" };
        Value map = SignatureTests.Map((SignatureTests.Int(1), SignatureTests.Int(2)), (SignatureTests.Int(2), SignatureTests.Int(3)));
        Expr variable = new Comprehension(TransformMapEntry, new Ident("mx"), "k", [new Ident("v")]) { SecondVariable = "v" };

        Assert.Null(Step(macro, _ => null, KindByName));
        Assert.Null(Step(variable, _ => map, KindByName));
    }

    // The case 1517069 of seed 2026112602: [a == b, true].sortBy(v, x2 && (v || test.r.contains(s1))) with s1 unknown: the key of the
    // first element is unknown, that of the second an error. The keys are made by map inside sortBy, so the step is that of map.
    [Fact]
    public static void FoldStep_OfSortBy_IsTheFirstUnknownKeyAndTheNextErrorKey()
    {
        Expr macro = new Comprehension(ProfileTables.SortByMacro, Literal("u1 e1 v1"), "v", [new Call(ProfileTables.LogicalAnd, [new Ident("x2"), new Ident("v")])]);

        Assert.Equal(
            "[x2 && (u1)] + [x2 && (e1)]",
            Step(macro, _ => null, node => KindByName(((Call)node).Args[1])));
    }

    [Fact]
    public static void FoldStep_OfSortByOverAListValue_IndexesTheList()
    {
        Expr macro = new Comprehension(ProfileTables.SortByMacro, new Ident("lx"), "v", [new Call(ProfileTables.Negate, [new Ident("v")])]);
        Value list = SignatureTests.ListOf(SignatureTests.Int(1), SignatureTests.Int(2));

        Assert.Equal(
            "[-lx[0]] + [-lx[1]]",
            Step(
                macro,
                _ => list,
                node => ExprPrinter.Print(node) switch
                {
                    "-lx[0]" => StepKind.Unknown,
                    "-lx[1]" => StepKind.Error,
                    _ => StepKind.Value,
                }));
    }

    [Fact]
    public static void FoldStep_OfSortByWhoseErrorKeyComesFirst_IsNone()
    {
        Expr macro = new Comprehension(ProfileTables.SortByMacro, Literal("e1 u1"), "v", [new Ident("v")]);

        Assert.Null(Step(macro, _ => null, KindByName));
    }

    // The predicate of map and the filter of transformList and transformMapEntry select the elements and make the accumulator
    // unknown or an error, after the sum as well: then the sides have one accumulator again and the sum is dropped. The first
    // letter of an element is what the predicate gives for it: t true, f false, u unknown parts, e an error, n a value that is no
    // bool, o another kind; the second letter is the kind of its transform.
    [Theory]
    [InlineData("tu te", "[(tu)] + [(te)]")]
    [InlineData("tu fe te", "[(tu)] + [(te)]")]
    [InlineData("tu fe", null)]
    [InlineData("fu te", null)]
    [InlineData("ee tu te", null)]
    [InlineData("tu ev te", null)]
    [InlineData("uv te", "[dyn((uv) > 0)] + [dyn((te))]")]
    [InlineData("ev uv te", "[dyn((uv) > 0)] + [dyn((te))]")]
    [InlineData("tv te1 uv te2", "[dyn((uv) > 0)] + [dyn((te2))]")]
    [InlineData("tu uv te", "[dyn((uv) > 0)] + [dyn((te))]")]
    [InlineData("uv ev te", null)]
    [InlineData("uv fe tv", null)]
    [InlineData("uv te nv", null)]
    [InlineData("uv te ov", null)]
    [InlineData("uv te to", null)]
    [InlineData("tu te uv", null)]
    [InlineData("tu te ev", null)]
    [InlineData("tu te uv te2", "[dyn((uv) > 0)] + [dyn((te2))]")]
    public static void FoldStep_WithAPredicate_FollowsTheAccumulatorOfBothSides(string elements, string? expected)
    {
        ArgumentNullException.ThrowIfNull(elements);
        Expr predicate = new Call(ProfileTables.Greater, [new Ident("v"), new IntLiteral(0, IntegerForm.DecimalDigits)]);
        Expr map = new Comprehension(ProfileTables.MapMacro, Literal(elements), "v", [predicate, new Ident("v")]);
        Expr entry = new Comprehension(TransformMapEntry, Literal(elements), "i", [predicate, new Ident("v")]) { SecondVariable = "v" };

        Assert.Equal(expected, Step(map, ByPredicateLetter, ByLetters));
        Assert.Equal(expected, Step(entry, PredicateOrEntry, ByLetters));
    }

    // transformMapEntry fails on both sides on a key that an element before it put in and on a value that is no map: the
    // accumulator is an error from there and no transform makes it unknown. v gives a map whose int key is its digit, w a map
    // whose uint key is its digit, which is the same key, n a value that is no map.
    [Theory]
    [InlineData("v1 v2 u1 e1", "[(u1)] + [(e1)]")]
    [InlineData("u1 v1 v3 e1", "[(u1)] + [(e1)]")]
    [InlineData("v1 v1 u1 e1", null)]
    [InlineData("v1 w1 u1 e1", null)]
    [InlineData("n1 u1 e1", null)]
    public static void FoldStep_OfTransformMapEntry_IsNoneWhenAnEntryBeforeTheUnknownCannotBePutIn(string elements, string? expected)
    {
        ArgumentNullException.ThrowIfNull(elements);
        Expr macro = new Comprehension(TransformMapEntry, Literal(elements), "i", [new Ident("v")]) { SecondVariable = "v" };

        Assert.Equal(expected, Step(macro, EntryByName, KindByName));
    }

    // ---- The search ----

    // The case 2600357 of seed 20261124: dyn([true, bool]).map(v, (v ? x1 : …).getDayOfMonth()) with x1 unknown. The body for true is
    // unknown on both sides and the body for bool is an error on both, so each agrees; cel-go adds the unknown accumulator and the list
    // of the error, and returns the unknown, where the library returns the error. The sum has the signature _+_(unknown, error) we-known,
    // which the registry knows for every call; with it the case is the sum, without it the case stays the macro. The sum stands for
    // that one cause: a macro or a sum with a value of the library where cel-go is unknown diverges in another way, and the macro
    // stays although the signature of its sum is known.
    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    public static void Macro_WhoseFoldStepDivergesBySignature_IsMinimizedToTheStepOnlyWhenItIsKnownAndBothAreAnErrorForUnknown(
        bool registered, bool macroGivesValue, bool stepGivesValue)
    {
        Expr u1 = new Ident("u1");
        Expr e1 = new Ident("e1");
        Expr range = new ListLiteral([u1, e1], TrailingComma: false);
        Expr root = new Comprehension(ProfileTables.MapMacro, range, "v", [new Ident("v")]);
        Expr unknownList = new ListLiteral([SignatureTests.Parenthesized(u1)], TrailingComma: false);
        Expr errorList = new ListLiteral([SignatureTests.Parenthesized(e1)], TrailingComma: false);
        Expr step = new Call(ProfileTables.Add, [unknownList, errorList]);
        SideOutcome error = SideOutcome.EvaluationError("no such overload: _?_:_(type)");
        SideOutcome value = SideOutcome.Of(SignatureTests.ListOf(SignatureTests.Int(1)));
        (SignatureTests.FakeSide library, SignatureTests.FakeSide oracle) = MapOverUnknownAndError(
            root,
            macroGivesValue ? value : error,
            range,
            error,
            (unknownList, UnknownX1, UnknownX1),
            (errorList, error, error),
            (step, stepGivesValue ? value : error, UnknownX1));

        AssertStepOnlyWhenKnown(library, oracle, root, step, registered, replaces: !macroGivesValue && !stepGivesValue);
    }

    // An error before the unknown is the result of both sides, so the macro has no step, and its divergence stays its own.
    [Fact]
    public static void Macro_WhoseErrorComesBeforeTheUnknown_HasNoFoldStep_AndStaysTheMacro()
    {
        Expr u1 = new Ident("u1");
        Expr e1 = new Ident("e1");
        Expr range = new ListLiteral([e1, u1], TrailingComma: false);
        Expr root = new Comprehension(ProfileTables.MapMacro, range, "v", [new Ident("v")]);
        Expr step = new Call(
            ProfileTables.Add,
            [
                new ListLiteral([SignatureTests.Parenthesized(e1)], TrailingComma: false),
                new ListLiteral([SignatureTests.Parenthesized(u1)], TrailingComma: false),
            ]);
        SideOutcome error = SideOutcome.EvaluationError("no such overload");
        (SignatureTests.FakeSide library, SignatureTests.FakeSide oracle) = MapOverUnknownAndError(root, error, range, error, (step, error, UnknownX1));
        DivergenceSearch search = new(library, oracle, new SignatureTests.FakeRecorder(), KnownSignatures.Of("*(unknown, error) we-known"));

        Divergence? divergence = search.Check(SignatureTests.RunSeed, SignatureTests.CaseNumber, SignatureTests.Case(root));

        Assert.Equal("comprehension(list) we-known", divergence?.Signature);
        Assert.Equal(root, divergence?.Case.Expression);
        Assert.DoesNotContain(ExprPrinter.Print(step), library.Evaluated);
        Assert.Single(search.NewSignatures);
    }

    // The cases 527114 of seed 20261201 and 54612 of seed 20261228: dyn([x1, duration(…), …]).map(v, v.exists(w, b1 ? w : true)) and
    // dyn([b'…', duration(…), …]).map(v, dyn([v + x2, s1]).filter(w, v in v)). The transform holds a macro, so the sum holds it
    // twice: as many macros as the fold and a longer text. The step is taken all the same when its signature is known.
    [Theory]
    [InlineData("exists", true)]
    [InlineData("exists", false)]
    [InlineData("filter", true)]
    [InlineData("filter", false)]
    public static void Macro_WhoseTransformHoldsAMacro_IsMinimizedToTheStep_ThoughItIsNoSmaller(string inner, bool registered)
    {
        Comprehension Transform(Expr element) => inner == "exists"
            ? new Comprehension("exists", element, "w", [new Call(ProfileTables.Conditional, [new Ident("b1"), new Ident("w"), new BoolLiteral(true)])])
            : new Comprehension(
                ProfileTables.Filter,
                new Call(ProfileTables.Dyn, [new ListLiteral([new Call(ProfileTables.Add, [element, new Ident("x2")]), new Ident("s1")], TrailingComma: false)]),
                "w",
                [new Call(ProfileTables.In, [element, element])]);

        Expr first = new Ident("x1");
        Expr second = new Call("duration", [SignatureTests.Quoted("72μs")]);
        Expr range = new Call(ProfileTables.Dyn, [new ListLiteral([first, second], TrailingComma: false)]);
        Expr root = new Comprehension(ProfileTables.MapMacro, range, "v", [Transform(new Ident("v"))]);
        Expr unknownBody = Transform(new Call(ProfileTables.Dyn, [first]));
        Expr errorBody = Transform(new Call(ProfileTables.Dyn, [second]));
        Expr unknownList = new ListLiteral([unknownBody], TrailingComma: false);
        Expr errorList = new ListLiteral([errorBody], TrailingComma: false);
        Expr step = new Call(ProfileTables.Add, [unknownList, errorList]);
        SideOutcome error = SideOutcome.EvaluationError("value of type 'duration' cannot be the range of a comprehension");
        (SignatureTests.FakeSide library, SignatureTests.FakeSide oracle) = MapOverUnknownAndError(
            root,
            error,
            range,
            error,
            (unknownBody, UnknownX1, UnknownX1),
            (errorBody, error, error),
            (unknownList, UnknownX1, UnknownX1),
            (errorList, error, error),
            (step, error, UnknownX1));

        Assert.Equal(Minimizer.MacroNodes(root), Minimizer.MacroNodes(step));
        Assert.True(ExprPrinter.Print(step).Length > ExprPrinter.Print(root).Length);
        AssertStepOnlyWhenKnown(library, oracle, root, step, registered);
    }

    // The case 121175 of seed 20261227: lx.map(v, v || … || (b2 ? x1.a : …), timestamp('…')) with b2 unknown. The predicate is
    // unknown for one element, which makes the accumulator unknown, and true for the next, whose transform is an error. The sum is
    // that of the predicate and the transform, both in dyn().
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public static void Macro_WhosePredicateIsUnknownBeforeAnErrorTransform_IsMinimizedToTheStepOnlyWhenItIsKnown(bool registered)
    {
        static Call Predicate(Expr element) => new(
            ProfileTables.LogicalOr,
            [element, new Call(ProfileTables.Conditional, [new Ident("b2"), new Select(new Ident("x1"), "a"), new BoolLiteral(false)])]);

        Expr range = new Ident("lx");
        Expr transform = new Call("timestamp", [SignatureTests.Quoted("x")]);
        Expr root = new Comprehension(ProfileTables.MapMacro, range, "v", [Predicate(new Ident("v")), transform]);
        Expr unknownPredicate = Predicate(SignatureTests.Index(range, 0));
        Expr truePredicate = Predicate(SignatureTests.Index(range, 1));
        Expr unknownOperand = new Call(ProfileTables.Dyn, [unknownPredicate]);
        Expr errorOperand = new Call(ProfileTables.Dyn, [transform]);
        Expr unknownList = new ListLiteral([unknownOperand], TrailingComma: false);
        Expr errorList = new ListLiteral([errorOperand], TrailingComma: false);
        Expr step = new Call(ProfileTables.Add, [unknownList, errorList]);
        SideOutcome error = SideOutcome.EvaluationError("invalid argument to 'timestamp'");
        SideOutcome selected = SideOutcome.Of(new Value { BoolValue = true });
        (SignatureTests.FakeSide library, SignatureTests.FakeSide oracle) = MapOverUnknownAndError(
            root,
            error,
            range,
            error,
            (unknownPredicate, UnknownX1, UnknownX1),
            (truePredicate, selected, selected),
            (transform, error, error),
            (unknownOperand, UnknownX1, UnknownX1),
            (errorOperand, error, error),
            (unknownList, UnknownX1, UnknownX1),
            (errorList, error, error),
            (step, error, UnknownX1));

        AssertStepOnlyWhenKnown(library, oracle, root, step, registered);
    }

    // ---- Helpers ----

    // The outcome of the unknown x1, the same on both sides.
    private static readonly SideOutcome UnknownX1 = SideOutcome.Unknown([new UnknownAttribute("x1", [])]);

    // The search of a map with the row of the registry, when registered, and without it: the case is minimized to the step when the
    // signature of the step is known and the step may replace the macro, and stays the macro otherwise. The step is built and
    // asked for in every case.
    private static void AssertStepOnlyWhenKnown(
        SignatureTests.FakeSide library, SignatureTests.FakeSide oracle, Expr root, Expr step, bool registered, bool replaces = true)
    {
        bool minimized = registered && replaces;
        DivergenceSearch search = new(library, oracle, new SignatureTests.FakeRecorder(), registered ? KnownSignatures.Of("*(unknown, error) we-known") : KnownSignatures.Of());

        Divergence? divergence = search.Check(SignatureTests.RunSeed, SignatureTests.CaseNumber, SignatureTests.Case(root));

        Assert.Equal(minimized ? "_+_(unknown, error) we-known" : "comprehension(list) we-known", divergence?.Signature);
        Assert.Equal(minimized ? ExprPrinter.Print(step) : ExprPrinter.Print(root), divergence?.Case.Text);
        Assert.Equal(minimized ? 0 : 1, search.NewSignatures.Count);
        Assert.Equal(minimized ? 1 : 0, search.KnownSignaturesFound.Count);
        Assert.Contains(ExprPrinter.Print(step), library.Evaluated);
    }

    // The sides of a map over a list of two elements: the macro is the given outcome on the library and the unknown on cel-go,
    // the range gives two elements, the bodies of the unknown u1 and the error e1 agree, and the rest are the outcomes that a test
    // gives, those of the step and its parts.
    private static (SignatureTests.FakeSide Library, SignatureTests.FakeSide Oracle) MapOverUnknownAndError(
        Expr root,
        SideOutcome macroOnLibrary,
        Expr range,
        SideOutcome error,
        params (Expr Node, SideOutcome Library, SideOutcome Oracle)[] step)
    {
        SideOutcome elements = SideOutcome.Of(SignatureTests.ListOf(SignatureTests.Int(1), SignatureTests.Int(2)));
        return SignatureTests.Sides(
        [
            (root, macroOnLibrary, UnknownX1),
            (range, elements, elements),
            (SignatureTests.Parenthesized(new Ident("u1")), UnknownX1, UnknownX1),
            (SignatureTests.Parenthesized(new Ident("e1")), error, error),
            .. step,
        ]);
    }

    // The text of the step of a macro, null when it has none.
    private static string? Step(Expr node, Func<Expr, Value?> rangeValue, Func<Expr, StepKind> kindOf) =>
        Minimizer.FoldStep(node, rangeValue, kindOf) is { } step ? ExprPrinter.Print(step) : null;

    // A list literal of identifiers, one for each name of the text.
    private static ListLiteral Literal(string names) =>
        new([.. names.Split(' ').Select(name => (Expr)new Ident(name))], TrailingComma: false);

    // The kind of an instance by the first letter of its element: u unknown, e error, v, w and n value, any other letter another
    // kind.
    private static StepKind KindByName(Expr node) => ExprPrinter.Print(node).Replace("dyn(", string.Empty, StringComparison.Ordinal).TrimStart('(')[0] switch
    {
        'u' => StepKind.Unknown,
        'e' => StepKind.Error,
        'v' or 'w' or 'n' => StepKind.Value,
        _ => StepKind.Other,
    };

    // The first letter of the element that a predicate reads, as in "(uv) > 0".
    private static char PredicateLetter(Expr node) => ExprPrinter.Print(node).TrimStart('(')[0];

    // The value that the library gives for a predicate: a bool, a value that is no bool, or none.
    private static Value? ByPredicateLetter(Expr node) => PredicateLetter(node) switch
    {
        't' => new Value { BoolValue = true },
        'f' => new Value { BoolValue = false },
        'n' => SignatureTests.Int(1),
        _ => null,
    };

    // The value that the library gives for a predicate, and for a transform of transformMapEntry a map with a key of its own.
    private static Value? PredicateOrEntry(Expr node) =>
        node is Call { Function: ProfileTables.Greater }
            ? ByPredicateLetter(node)
            : SignatureTests.Map((SignatureTests.Str(ExprPrinter.Print(node)), SignatureTests.Int(0)));

    // The value of a transform of transformMapEntry by its name, as in "(v1)": a map whose key is the digit, an int for v and a
    // uint for w, or for n a value that is no map.
    private static Value? EntryByName(Expr node)
    {
        string name = ExprPrinter.Print(node).Trim('(', ')');
        int digit = name[1] - '0';
        return name[0] switch
        {
            'v' => SignatureTests.Map((SignatureTests.Int(digit), SignatureTests.Int(0))),
            'w' => SignatureTests.Map((new Value { Uint64Value = (ulong)digit }, SignatureTests.Int(0))),
            _ => SignatureTests.Int(digit),
        };
    }

    // The kind of an instance: of a predicate, the comparison, by the first letter of its element; of a transform by the second.
    private static StepKind ByLetters(Expr node)
    {
        if (node is Call { Function: ProfileTables.Greater })
        {
            return PredicateLetter(node) switch
            {
                't' or 'f' or 'n' => StepKind.Value,
                'u' => StepKind.Unknown,
                'e' => StepKind.Error,
                _ => StepKind.Other,
            };
        }

        return ExprPrinter.Print(node).TrimStart('(')[1] switch
        {
            'u' => StepKind.Unknown,
            'e' => StepKind.Error,
            'v' => StepKind.Value,
            _ => StepKind.Other,
        };
    }
}
