using System;
using System.Linq;
using System.Text;
using System.Threading;
using Great.Parts.Cel.Diagnostics;
using Xunit;
using static Great.Parts.Cel.Policy.Tests.PolicyEnvironments;
using static Great.Parts.Cel.Policy.Tests.YamlTestHelpers;

namespace Great.Parts.Cel.Policy.Tests;

// Empty and space-only lines in the block scalars of a policy, which need no indentation in YAML, and the other places where a
// block of YAML goes on: its line breaks and a key that stands deeper than the block. The text of an expression is the lines of
// the document, as NewString of cel-go reads them after v0.33.5 (policy/parser.go, commit beb0b54). The two documents are
// those of the conformance data of cel-policy at commit c909680 (multiline_blank_lines and compile_errors/multiline_blank_lines),
// without their license headers. Lines with spaces only are written with escapes, so that no editor removes the spaces.
[Trait("Requirement", "F-30")]
public sealed class BlockScalarBlankLineTests
{
    private const string Enforced =
        "# Under-indented whitespace-only lines inside block scalars below are intentional.\n" +
        "name: multiline_blank_lines\n" +
        "rule:\n" +
        "  variables:\n" +
        "    - name: \"sum\"\n" +
        "      expression: |\n" +
        "        10\n" +
        "\n" +
        "  \n" +
        "        + 20\n" +
        "  match:\n" +
        "    - condition: |\n" +
        "\n" +
        "        a\n" +
        "\n" +
        "        && b\n" +
        "      output: |\n" +
        "        'p'\n" +
        "\n" +
        "        + ':' + string(variables.sum)\n" +
        "\n" +
        "\n" +
        "    - condition: >\n" +
        "        a\n" +
        "\n" +
        "  \n" +
        "        || c\n" +
        "      rule:\n" +
        "        match:\n" +
        "          - condition: |\n" +
        "              c\n" +
        "\n" +
        "    \n" +
        "              && !a\n" +
        "            output: >\n" +
        "              'p'\n" +
        "\n" +
        "              + '-s'\n" +
        "\n" +
        "\n" +
        "          - output: \"'fallback_nested'\"\n" +
        "    - output: \"'default'\"\n";

    private const string UndeclaredAfterBlankLines =
        "# Under-indented whitespace-only line inside the block scalar below is intentional.\n" +
        "name: \"errors_multiline_blank_lines\"\n" +
        "rule:\n" +
        "  match:\n" +
        "    - condition: |\n" +
        "        true\n" +
        "\n" +
        "  \n" +
        "        && variables.nonexistent\n" +
        "      output: \"'allow'\"\n" +
        "    - output: \"'deny'\"\n";

    private static readonly CelEnvironment Booleans = new CelEnvironmentBuilder(CelStandardLibrary.V1)
        .AddVariable<bool>("a")
        .AddVariable<bool>("b")
        .AddVariable<bool>("c")
        .AddExtension(CelExtensions.Optional(2))
        .AddExtension(CelExtensions.Bindings(1))
        .Build()
        .GetEnvironmentOrThrow();

    [Theory]
    [InlineData(true, true, false, "p:30")]
    [InlineData(true, false, false, "fallback_nested")]
    [InlineData(false, false, true, "p-s")]
    [InlineData(true, false, true, "fallback_nested")]
    public static void PolicyWithBlankLinesInItsBlocks_EvaluatesAsTheConformanceDataSays(bool a, bool b, bool c, string expected)
    {
        CelPolicyCompileResult<string> result = Compile<string>(Enforced, Booleans);

        var bindings = new CelBindings { ["a"] = a, ["b"] = b, ["c"] = c };
        Assert.Equal(expected, result.GetProgramOrThrow().Evaluate(bindings, cancellationToken: CancellationToken.None).GetValueOrThrow());
    }

    [Fact]
    public void UndeclaredNameAfterBlankLines_IsAnErrorAtItsLine()
    {
        CelPolicyCompileResult<string> result = Compile<string>(UndeclaredAfterBlankLines);

        CelError error = Assert.Single(result.Errors);
        Assert.Equal(CelErrorCode.UndeclaredReference, error.Code);
        Assert.StartsWith("undeclared reference to 'variables", error.Message, StringComparison.Ordinal);
        Assert.Equal((9, 12), Where(error));
    }

    // The block of the condition of the first match starts on the line 5.
    [Theory]
    [InlineData("        x > 1\n\n        && undeclared\n", 7, 12)]
    [InlineData("        x > 1\n   \n        && undeclared\n", 7, 12)]
    [InlineData("\n        undeclared\n", 6, 9)]
    [InlineData("\n  \n        x > 1\n  \n\n        && undeclared\n", 10, 12)]
    public static void ErrorAfterBlankLines_IsAtItsPlaceInTheDocument(string block, int line, int column)
    {
        string document = "name: blank_lines\nrule:\n  match:\n    - condition: |\n" + block
            + "      output: \"'allow'\"\n    - output: \"'deny'\"\n";

        foreach (string text in new[] { document, document.Replace("\n", "\r\n", StringComparison.Ordinal) })
        {
            CelError error = Assert.Single(Compile<string>(text).Errors);
            Assert.Equal(CelErrorCode.UndeclaredReference, error.Code);
            Assert.Equal((line, column), Where(error));
        }
    }

    // The block is the output of the only match; its text starts on the line 4, the line after the key.
    [Theory]
    [InlineData("|\n        a\n\n        b", "        a\n\n        b")]
    [InlineData("|\n        a\n\n  \n        b\n      condition: \"true\"", "        a\n\n  \n        b")]
    [InlineData("|\n\n  \n        a\n      condition: \"true\"", "\n  \n        a")]
    [InlineData("|\n        a\n\n  \n          \n      condition: \"true\"", "        a")]
    [InlineData("|\n        a\n\n\n", "        a")]
    [InlineData("|\n\n  \n      condition: \"true\"", "")]
    [InlineData("|\n\n  ", "")]
    [InlineData("|-\n        a\n\n        b\n\n", "        a\n\n        b")]
    [InlineData("|+\n        a\n\n        b\n\n", "        a\n\n        b")]
    [InlineData(">\n        a\n\n        b\n", "        a\n\n        b")]
    [InlineData(">-\n        a\n  \n          b\n      condition: \"true\"", "        a\n  \n          b")]
    [InlineData("|\r\n        a\r\n\r\n  \r\n        b\r\n\r\n", "        a\r\n\r\n  \r\n        b\r")]
    [InlineData("|\n        a\n        \t\n      condition: \"true\"", "        a\n        \t")]
    public static void BlockScalarWithBlankLines_IsTheLinesUpToTheLastLineThatIsNotBlank(string block, string expected)
    {
        CelPolicy policy = CelPolicy.Parse("rule:\n  match:\n    - output: " + block, Source).GetPolicyOrThrow();

        PolicyString output = policy.Document.Rule!.Matches[0].Output!;
        Assert.Equal(expected, output.Text);
        CelSourceSegment segment = Assert.Single(output.Segments);
        Assert.Equal((0, 4, 1), (segment.ExpressionOffset, segment.DocumentLocation.Line, segment.DocumentLocation.Column));
    }

    // A tab in the place of the indentation is not a blank line: YAML rejects it.
    [Fact]
    public void LineWithATabInTheIndentationOfABlock_IsAnErrorOfYaml()
    {
        CelPolicyParseResult result = CelPolicy.Parse("rule:\n  match:\n    - output: |\n        a\n  \t\n        b\n", Source);

        CelError error = Assert.Single(result.Errors);
        Assert.Equal(CelErrorCode.InvalidYaml, error.Code);
        Assert.Contains("found a tab character where an indentation space is expected", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void BlockScalarInANestedRuleWithBlankLines_IsTheWholeBlock()
    {
        const string Text =
            "rule:\n  match:\n    - condition: c\n      rule:\n        match:\n          - output: |\n              a\n\n   \n"
            + "              b\n\n          - output: \"2\"\n";

        CelPolicy policy = CelPolicy.Parse(Text, Source).GetPolicyOrThrow();

        PolicyRule nested = policy.Document.Rule!.Matches[0].Rule!;
        Assert.Equal(["              a\n\n   \n              b", "2"], nested.Matches.Select(m => m.Output!.Text).ToArray());
    }

    // A line break of YAML before the indentation of a line is an empty line of the block: the block goes on. In the text a
    // carriage return without a line feed and the next line character are a line feed, as in the YAML value.
    // The characters are given as numbers: the generator of xunit for Native AOT writes a char of a line break as it is.
    [Theory]
    [InlineData(0x0D, 0x0A)]
    [InlineData(0x85, 0x0A)]
    [InlineData(0x2028, 0x2028)]
    [InlineData(0x2029, 0x2029)]
    public static void LineBreakBeforeTheIndentationOfALine_DoesNotEndTheBlock(int lineBreak, int written)
    {
        foreach (string indentation in new[] { string.Empty, "  " })
        {
            string document = "rule:\n  match:\n    - output: |\n        a\n" + indentation + (char)lineBreak
                + "        b\n      condition: \"true\"";

            Assert.Equal("        a\n" + indentation + (char)written + "        b", OutputText(document));
        }
    }

    [Theory]
    [InlineData(0x0D)]
    [InlineData(0x85)]
    [InlineData(0x2028)]
    [InlineData(0x2029)]
    public static void IndicatorLineEndedByAnyLineBreak_KeepsTheFirstLineOfTheBlock(int lineBreak)
    {
        string document = "rule:\n  match:\n    - output: |" + (char)lineBreak + "        a\n        b\n      condition: \"true\"";

        Assert.Equal("        a\n        b", OutputText(document));
    }

    [Theory]
    [InlineData(0x0D)]
    [InlineData(0x85)]
    [InlineData(0x2028)]
    [InlineData(0x2029)]
    public static void LineAfterTheBlock_IsNotAPartOfTheText_AfterAnyLineBreak(int lineBreak)
    {
        string document = "rule:\n  match:\n    - output: |\n        a" + (char)lineBreak + "      condition: \"true\"";

        Assert.Equal("        a", OutputText(document));
    }

    // A comment of an expression ends at a line feed only; without it the comment would take the next line with it.
    [Theory]
    [InlineData(true, true, "p")]
    [InlineData(true, false, "q")]
    public static void DocumentWithCarriageReturnLineBreaks_ReadsTheWholeBlock(bool a, bool b, string expected)
    {
        string document = "rule:\n  match:\n    - condition: |\n        a // first\n        && b\n      output: \"'p'\"\n"
            + "    - output: \"'q'\"\n";

        CelPolicyCompileResult<string> result = Compile<string>(document.Replace('\n', '\r'), Booleans);

        var bindings = new CelBindings { ["a"] = a, ["b"] = b, ["c"] = false };
        Assert.Equal(expected, result.GetProgramOrThrow().Evaluate(bindings, cancellationToken: CancellationToken.None).GetValueOrThrow());
    }

    // The key of an alias can stand deeper than the lines of the block that it names.
    [Fact]
    public void AliasOnAKeyDeeperThanTheBlock_IsTheWholeBlock()
    {
        const string Text = "description: &x |\n true\n && false\nrule:\n  match:\n    - condition: *x\n      output: \"1\"\n";

        CelPolicy policy = CelPolicy.Parse(Text, Source).GetPolicyOrThrow();

        Assert.Equal(" true\n && false", policy.Document.Rule!.Matches[0].Condition!.Text);
    }

    // An explicit key "? key" stands deeper than its mapping, and the block needs only to be deeper than the mapping.
    [Fact]
    public void BlockOfAnExplicitKeyIndentedLessThanTheKey_IsTheWholeBlock()
    {
        Assert.Equal("       'a'", OutputText("rule:\n  match:\n    - ? output\n      : |\n       'a'\n"));
    }

    // The blank lines after a block are read again at every use of its alias, although they are not a part of the text.
    [Fact]
    public void AliasOnABlockScalarFollowedByBlankLines_IsStoppedByTheBudgetForText()
    {
        // The line of the block is indented deeper than the key that uses the alias, so the blank lines are reached there too.
        var text = new StringBuilder("description: &x |\n        a\n");
        text.Append('\n', 100_000).Append("rule:\n  match:\n");
        for (int i = 0; i < 20_000; i++)
        {
            text.Append("    - output: \"1\"\n      explanation: *x\n");
        }

        CelPolicyParseResult result = CelPolicy.Parse(text.ToString(), Source);

        CelError error = Assert.Single(result.Errors);
        Assert.Equal(CelErrorCode.InvalidPolicy, error.Code);
        Assert.Equal("the strings of the policy are longer than four times the document", error.Message);
    }

    private static string OutputText(string document) =>
        CelPolicy.Parse(document, Source).GetPolicyOrThrow().Document.Rule!.Matches[0].Output!.Text;
}
