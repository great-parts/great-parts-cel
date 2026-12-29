using System;
using Great.Parts.Cel.Eng.Difftest.Compare;
using Great.Parts.Cel.Eng.Difftest.Corpus;
using Great.Parts.Cel.Eng.Difftest.Profile;
using Great.Parts.Cel.Eng.Difftest.Sides;
using Xunit;

namespace Great.Parts.Cel.Eng.Tests.Difftest;

// The free type parameter of cel-go (docs/design/eng-difftest.md, "The free type parameter of cel-go"): the twin of a case with
// dyn() around the nodes that hold the parameter, the signature of a divergence that the twin explains, and the divergences
// that it must not take.
public sealed class DynTwinTests
{
    private static readonly Expr X1 = new Ident("x1");

    private static readonly Expr One = new IntLiteral(1, IntegerForm.DecimalDigits);

    [Theory]
    [InlineData("value")]
    [InlineData("binding")]
    [InlineData("list sum")]
    [InlineData("or")]
    public static void Twin_OfAnExpressionWithAFreeParameter_PutsItInDyn(string shape)
    {
        Expr value = Value(X1);
        Expr sum = new Call(ProfileTables.Add, [new ListLiteral([One], TrailingComma: false), X1]);
        Expr either = new Call("or", [Value(One), X1]) { Receiver = true };
        (Expr Root, Expr Twin) expected = shape switch
        {
            "value" => (Int(value), Int(InDyn(value))),
            "binding" => (
                Bind(value, new Call(ProfileTables.Add, [new Ident("bn1"), One])),
                Bind(InDyn(value), new Call(ProfileTables.Add, [InDyn(new Ident("bn1")), One]))),
            "list sum" => (
                Int(SignatureTests.Index(sum, 0)),
                Int(InDyn(SignatureTests.Index(InDyn(sum), 0)))),
            _ => (Int(either), Int(InDyn(either))),
        };

        Assert.Equal(ExprPrinter.Print(expected.Twin), ExprPrinter.Print(DynTwin.Of(expected.Root)));
    }

    [Theory]
    [InlineData("root")]
    [InlineData("no dyn value")]
    [InlineData("sum of scalars")]
    [InlineData("dyn index")]
    [InlineData("variable of a macro over ints")]
    public static void Twin_OfAnExpressionWithoutAFreeParameter_IsTheExpression(string shape)
    {
        Expr root = shape switch
        {
            "root" => Value(X1),
            "no dyn value" => Int(Value(One)),
            "sum of scalars" => Int(new Call(ProfileTables.Add, [X1, One])),
            "dyn index" => Int(new Call(ProfileTables.Index, [new ListLiteral([One], TrailingComma: false), X1])),
            _ => new Comprehension(ProfileTables.MapMacro, new ListLiteral([One], TrailingComma: false), "v", [Value(new Ident("v"))]),
        };

        Assert.Equal(ExprPrinter.Print(root), ExprPrinter.Print(DynTwin.Of(root)));
    }

    [Theory]
    [InlineData("cel-go fails at evaluation", "we-value")]
    [InlineData("cel-go refuses at check", "stage-mismatch")]
    [InlineData("the library refuses at check", "we-error")]
    [InlineData("the library refuses, cel-go fails", "stage-mismatch")]
    public static void Divergence_ThatTheTwinExplains_HasTheSignatureOfTheFreeParameter(string shape, string kind)
    {
        SideOutcome one = SideOutcome.Of(SignatureTests.Int(1));
        SideOutcome failure = SideOutcome.EvaluationError("no such overload: int(string)");
        SideOutcome refusedByCelGo = SideOutcome.CompileError(CompileStage.Check, "found no matching overload for '_+_' applied to '(bool, duration)'");
        SideOutcome refusedByLibrary = SideOutcome.CompileError(CompileStage.Check, "found no matching overload for 'int' applied to '(optional_type(dyn))'");
        (SideOutcome library, SideOutcome oracle, SideOutcome twin) = shape switch
        {
            "cel-go fails at evaluation" => (one, failure, one),
            "cel-go refuses at check" => (failure, refusedByCelGo, failure),
            "the library refuses at check" => (refusedByLibrary, one, one),
            _ => (refusedByLibrary, failure, failure),
        };

        Divergence? divergence = Check(Int(Value(X1)), library, oracle, twin, twin);

        Assert.NotNull(divergence);
        Assert.Equal(DynTwin.Node + " " + kind, divergence.Signature);
    }

    [Theory]
    [InlineData("the twin still diverges")]
    [InlineData("the twin changes the side that did not refuse")]
    [InlineData("cel-go refuses for another reason at check")]
    [InlineData("cel-go fails for another reason at evaluation")]
    [InlineData("the library refuses a type without dyn")]
    public static void Divergence_ThatTheTwinDoesNotExplain_KeepsTheSignatureOfItsNode(string shape)
    {
        SideOutcome one = SideOutcome.Of(SignatureTests.Int(1));
        SideOutcome two = SideOutcome.Of(SignatureTests.Int(2));
        SideOutcome failure = SideOutcome.EvaluationError("no such overload");
        (SideOutcome library, SideOutcome oracle, SideOutcome twinLibrary, SideOutcome twinOracle) = shape switch
        {
            "the twin still diverges" => (one, failure, one, failure),
            "the twin changes the side that did not refuse" => (one, failure, two, two),
            "cel-go refuses for another reason at check" => (one, SideOutcome.CompileError(CompileStage.Check, "invalid argument"), one, one),
            "cel-go fails for another reason at evaluation" => (one, SideOutcome.EvaluationError("integer overflow"), one, one),
            _ => (SideOutcome.CompileError(CompileStage.Check, "found no matching overload for 'int' applied to '(optional_type(int))'"), one, one, one),
        };

        Divergence? divergence = Check(Int(Value(X1)), library, oracle, twinLibrary, twinOracle);

        Assert.NotNull(divergence);
        Assert.DoesNotContain(DynTwin.Node, divergence.Signature, StringComparison.Ordinal);
    }

    [Fact]
    public static void Divergence_WithoutADynValue_KeepsTheSignatureOfItsNode()
    {
        Expr root = Int(Value(One));
        (SignatureTests.FakeSide library, SignatureTests.FakeSide oracle) = SignatureTests.Sides(
            (root, SideOutcome.Of(SignatureTests.Int(1)), SideOutcome.EvaluationError("no such overload")));

        Divergence? divergence = Search(library, oracle).Check(SignatureTests.RunSeed, SignatureTests.CaseNumber, SignatureTests.Case(root));

        Assert.NotNull(divergence);
        Assert.DoesNotContain(DynTwin.Node, divergence.Signature, StringComparison.Ordinal);
    }

    // The search on a case that has a twin; the sides agree on every expression but the two.
    private static Divergence? Check(Expr root, SideOutcome library, SideOutcome oracle, SideOutcome twinLibrary, SideOutcome twinOracle)
    {
        (SignatureTests.FakeSide librarySide, SignatureTests.FakeSide oracleSide) = SignatureTests.Sides(
            (root, library, oracle),
            (DynTwin.Of(root), twinLibrary, twinOracle));
        return Search(librarySide, oracleSide).Check(SignatureTests.RunSeed, SignatureTests.CaseNumber, SignatureTests.Case(root));
    }

    private static DivergenceSearch Search(ICaseSide library, ICaseSide oracle) =>
        new(library, oracle, new SignatureTests.FakeRecorder(), KnownSignatures.Of());

    private static Call Value(Expr operand) => new("value", [operand]) { Receiver = true };

    private static Call Int(Expr operand) => new(ProfileTables.IntConversion, [operand]);

    private static Call InDyn(Expr operand) => new(ProfileTables.Dyn, [operand]);

    private static Comprehension Bind(Expr value, Expr body) => new(ProfileTables.BindMacro, value, "bn1", [body]);
}
