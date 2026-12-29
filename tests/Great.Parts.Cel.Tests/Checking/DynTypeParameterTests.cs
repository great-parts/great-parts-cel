using System.Threading;
using Great.Parts.Cel.Tests.Evaluation;
using Great.Parts.Cel.Types;
using Great.Parts.Cel.Values;
using Xunit;

namespace Great.Parts.Cel.Tests.Checking;

// The type parameters of an overload when a value of dyn or Any stands where a parameterized type is expected: they are dyn
// and are not inferred from the other arguments, and a join that is already dyn does not bind a bound type parameter again
// (docs/design/types.md, "Assignability"; docs/design/checking.md, "Overload candidates"). The variable msg.single_any is of
// the type Any, which a type source has to describe.
[Trait("Requirement", "+R-10")]
[Trait("Requirement", "F-1")]
public sealed class DynTypeParameterTests
{
    private readonly CelEnvironment environment = new CelEnvironmentBuilder(CelStandardLibrary.V1)
        .AddExtension(CelExtensions.Optional(2))
        .AddTypes(new ObjectSamples.SampleProvider("known", [MessageSamples.KnownAny()], []))
        .AddVariable("msg.single_any", CelType.Any)
        .Build()
        .GetEnvironmentOrThrow();

    [Theory]
    [InlineData("dyn(optional.of('foo')).orValue(1)", "dyn")]
    [InlineData("dyn(optional.of(optional.of([2]))).orValue([1])[0]", "dyn")]
    [InlineData("dyn(optional.of(['a'])).orValue({0: 1})[0]", "dyn")]
    [InlineData("dyn(optional.of([2])).orValue(optional.of([1]))[0]", "dyn")]
    [InlineData("dyn(optional.of(optional.of(['a']))).orValue([1])[?0]", "optional_type(dyn)")]
    [InlineData("['a'] + dyn([1])", "list(dyn)")]
    [InlineData("dyn([1]) + ['a']", "list(dyn)")]
    [InlineData("[1] + dyn([1])", "list(dyn)")]
    [InlineData("dyn([1]) + [1]", "list(dyn)")]
    [InlineData("dyn(optional.of('foo')).orValue(1).size()", "int")]
    [InlineData("dyn(optional.none()).optMap(v, v).orValue('1')", "dyn")]
    [InlineData("dyn(optional.of(1)).optMap(v, v).orValue('1')", "dyn")]
    [InlineData("dyn(optional.of(1)).optFlatMap(v, optional.of(v)).orValue('1')", "dyn")]
    [InlineData("dyn(optional.of(optional.of(1))).optFlatMap(v, v).orValue('1')", "dyn")]
    [InlineData("dyn(optional.of('foo')).or(optional.of(1))", "optional_type(dyn)")]
    [InlineData("optional.of(1).or(dyn(optional.of('foo')))", "optional_type(dyn)")]
    [InlineData("[].map(x, (x == 1 && [dyn(1), x].size() > 0) ? x : x)", "list(int)")]
    [InlineData("msg.single_any.orValue(1)", "dyn")]
    public void DynArgument_DoesNotInferTheTypeParametersFromTheOtherArguments(string expression, string type)
    {
        CelProgram<CelValue> program = environment.Compile<CelValue>(expression).GetProgramOrThrow();

        Assert.Equal(type, program.ResultType.ToString());
    }

    // The expressions whose value the old inference refused or typed wrongly evaluate by the values they meet.
    [Theory]
    [InlineData("['a'] + dyn([1]) == ['a', 1]")]
    [InlineData("dyn([1]) + ['a'] == [1, 'a']")]
    [InlineData("[1] + dyn([1]) == [1, 1]")]
    [InlineData("dyn([1]) + [1] == [1, 1]")]
    [InlineData("dyn(optional.of(optional.of([2]))).orValue([1])[0] == optional.of(2)")]
    [InlineData("dyn(optional.of(['a'])).orValue({0: 1})[0] == 'a'")]
    [InlineData("dyn(optional.of([2])).orValue(optional.of([1]))[0] == 2")]
    [InlineData("dyn(optional.of(optional.of(['a']))).orValue([1])[?0] == optional.of('a')")]
    [InlineData("dyn(optional.of('foo')).orValue(1).size() == 3")]
    public void DynArgument_IsEvaluatedByItsValue(string expression)
    {
        CelProgram<bool> program = environment.Compile<bool>(expression).GetProgramOrThrow();

        Assert.True(program.Evaluate(new CelBindings(), cancellationToken: CancellationToken.None).GetValueOrThrow());
    }
}
