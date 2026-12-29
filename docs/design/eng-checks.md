# eng/checks

`eng/checks/` is the console application of the repository's own checks. It reads files of the repository, build results, test and tool reports and the git history, and writes every finding as one line of the common form. Rules that work inside the compiler are in the architecture analyzer, see [eng-analyzers.md](eng-analyzers.md).

## Project

| Item | Value |
| :- | :- |
| Project | `eng/checks/Great.Parts.Cel.Eng.Checks.csproj`, console application, part of the solution |
| Target | `net10.0` |
| Packages | `Microsoft.CodeAnalysis.CSharp` 5.0.0: C# syntax for suppressions, duplicates and examples |
| References | `eng/findings`: the codes and the finding, see [One source of the ENG codes](#one-source-of-the-eng-codes) |
| Other libraries | only the .NET libraries: `System.Text.Json`, `System.Xml.Linq`, `System.IO.Compression`, `System.Reflection.Metadata` |
| Packed | no |

## Invocation

```text
dotnet run --project eng/checks -- <command> [<argument>] [<command> [<argument>] ...] [<option> ...]
```

A command that takes an argument is followed by it, for example `signoff <range>`. The token after such a command is its argument even when it looks like a command name; a missing argument is exit code 2. An option stands before a command or after the argument of a command, not between a command and its argument. An unknown command or option is exit code 2 too.

| Option | Meaning |
| :- | :- |
| `--root <directory>` | the repository root, instead of the search from the working directory, see [Repository helpers](#repository-helpers) |
| `--no-build` | `packages` packs the Release build that already exists instead of building it, see [eng-checks-artifacts.md](eng-checks-artifacts.md#packages); other commands ignore it |
| `--jit <report>` | `test-count`: the xUnit XML report of the JIT run; other commands ignore it |
| `--aot <report>` | `test-count`: the report of the Native AOT run of the same commit, operating system and target; other commands ignore it |
| `--where <text>` | `test-count`: the text for messages, used as it is and not parsed, for example `linux-x64, net11.0`; other commands ignore it |
| `--report <file>` | `mutation`: the JSON report of Stryker.NET; `links`: the JSON report of lychee, see [eng-docs.md](eng-docs.md#links); other commands ignore it |
| `--config <file>` | `mutation`: the Stryker.NET configuration file of the run; other commands ignore it |
| `--since <commit>` | `mutation`: the commit against which the changed files are listed; without it `main`. It enables `since` as it does in Stryker.NET, also when the configuration disables it ([eng-mutate.md](eng-mutate.md#mutation)). `eng/mutate` gives the full SHA of its own `--since`; other commands ignore it |
| `--page <file>` | `error-codes`: the page of error codes, see [eng-docs.md](eng-docs.md#error-codes); other commands ignore it |
| `--write` | `error-codes`: rewrite the table of the page from the members of `CelErrorCode` before the comparison, keeping the cells `Common cause` and `Fix` of the rows that are there; other commands ignore it |
| `--commit <sha>`, `--date <yyyy-MM-dd>`, `--cel-conformance <repository>`, `--cel-spec <repository>`, `--repository <owner/name>`, `--api <url>` | `release-gates`: the commit, the date of the release, the repositories of cel-conformance and cel-spec, the repository of the workflow runs and the address of the API of GitHub; see [eng-release.md](eng-release.md); other commands ignore them |
| `--provenance <directory>`, `--nuget <directory>`, `--same-content-as <directory>` | `release-gates`: the mode of the check of origin of the packages of a directory, and the mode that downloads the packages of the version from nuget.org into a directory (`--same-content-as` then compares them by content with the packages of the build, ignoring the signature of nuget.org); other commands ignore them |
| `--packages <directory>`, `--image <image>` | `quick-start`: the directory of the package built from the commit and the image of the clean container; see [eng-release.md](eng-release.md); other commands ignore them |

A relative path of a report, a configuration file, a page or a directory is taken from the working directory. `test-count` without any of its three options, or `mutation` without `--report` or without `--config`, or `error-codes` without `--page`, or `links` without `--report`, or `quick-start` without `--packages` or without `--image`, is exit code 2.

Commands run in the given order. Several commands in one run share their scans: `ratchet` uses the suppressions and the duplicate pairs that `suppressions` and `duplicates` found in the same run instead of scanning again. The container commands call it this way, see [eng-test.md](eng-test.md).

| Command | Reads | Codes | Runs in | Described in |
| :- | :- | :- | :- | :- |
| `suppressions` | repository files | `ENG101`, `ENG102` | `eng/test`; CI, cell JIT Linux `net11.0` | [eng-checks-source.md](eng-checks-source.md) |
| `duplicates` | C# files, `eng/ratchet.json` | `ENG601` | the same | [eng-checks-source.md](eng-checks-source.md) |
| `ratchet` | `eng/ratchet.json`, `CodeMetricsConfig.txt`, results of the two commands above | `ENG600`, `ENG602`–`ENG605` | the same | [eng-checks-source.md](eng-checks-source.md) |
| `traces` | text files of `src/`, `tests/`, `docs/`, `eng/packages/`, `README.md`, `CHANGELOG.md` | `ENG103` | the same | [eng-checks-source.md](eng-checks-source.md#traces) |
| `corpus` | the files of `tests/filtering/testdata`, the README of the filtering package, `docs/conformance.md` | `ENG307` | the same | [filtering-corpus.md](filtering-corpus.md#publication) |
| `packages` | result of `dotnet pack`, `eng/packages/*.txt` | `ENG200`–`ENG208`, `ENG211` | the same | [eng-checks-artifacts.md](eng-checks-artifacts.md) |
| `package-closure` | `artifacts/packages`, `eng/packages/*.txt`, the restore of each package in an application (needs nuget.org) | `ENG200`, `ENG209`, `ENG210`, `ENG212` | CI, cell JIT Linux `net11.0`; `release.yml`, the job `build` | [eng-checks-artifacts.md](eng-checks-artifacts.md#package-closure) |
| `signoff` | commits of a range | `ENG701` | CI: push to `main`, pull request of an outside contributor | [eng-checks-artifacts.md](eng-checks-artifacts.md) |
| `test-count` | two test reports | `ENG810`, `ENG811` | `eng/test` for Native AOT; CI, Native AOT cells | [eng-checks-artifacts.md](eng-checks-artifacts.md) |
| `mutation` | mutation report, its configuration file, changed files from git when `since` is enabled | `ENG501`–`ENG504` | `eng/mutate` | [eng-mutate.md](eng-mutate.md) |
| `examples` | `README.md`, `docs/**/*.md`, `eng/packages/<package>.AGENTS.md`, `<code>` of XML documentation | `ENG301`, `ENG302`; compiler errors | `eng/docs`; CI, one Linux cell | [eng-docs.md](eng-docs.md) |
| `links` | lychee report | `ENG401`–`ENG404`, `ENG409` | the same; external links only in CI | [eng-docs.md](eng-docs.md) |
| `error-codes` | built library and its XML documentation, error codes page | `ENG303`, `ENG306` | the same | [eng-docs.md](eng-docs.md) |
| `quick-start` | the block of steps of `README.md`, the package built from the commit, a container of the .NET SDK 10 | `ENG304`, `ENG305` | CI, the job `Quick start`; `release.yml`, the job `build` | [eng-release.md](eng-release.md) |
| `release-gates <tag>` | the tag, `CHANGELOG.md`, the lists of the two suites, `tests/cel-spec/COMMIT` and `tests/cel-spec/LANGUAGE_COMMIT`, the histories of cel-conformance and cel-spec, the API of GitHub Actions; with `--provenance` the packages and `gh`; with `--nuget` nuget.org | `ENG803`, `ENG901`–`ENG908` | `release.yml`, the jobs `gates`, `draft` and `verify` | [eng-release.md](eng-release.md) |

## Layout

| Path | Contents |
| :- | :- |
| `Program.cs` | parses the arguments, runs the commands, writes the findings, sets the exit code |
| `CheckContext.cs`, `CheckInputException.cs` | the context of a run and the exception for an input that does not exist or cannot be read |
| `Commands/` | the command interface, the registry of the commands and one class per command |
| `Repository/` | repository root, file set, C# sources, symbol sets, positions, calls of `git` |
| `Suppressions/` | the scanners of the forms of `suppressions`, the reason, the reader of `lychee.toml` |
| `Duplicates/` | tokens, the search and the joining of pairs of `duplicates` |
| `Ratchet/` | the reader of `eng/ratchet.json`, the comparison, the lines added against `main` |
| `ReleaseGates/` | one class per gate of `release-gates`, the reader of the lists, the clones of cel-conformance and cel-spec, the access to the API of GitHub and to `gh`, [eng-release.md](eng-release.md) |
| `QuickStart/` | the reader of the block of `README.md`, the session in the container, [eng-release.md](eng-release.md) |
| `Traces/` | the files that `traces` reads, its patterns and the files with Cyrillic test data |
| `Corpus/` | the count of the cases of the corpus of the filtering package and the check of its publication line |

A command added later puts the types that only it uses, the readers of its input formats included, into a directory of its own named after it.

The directories are not namespaces: every type of `eng/checks` is in the one namespace `Great.Parts.Cel.Eng.Checks`. The cycle rule `ARCH001` of the architecture analyzer applies to every C# project, `eng/checks` included ([eng-analyzers.md](eng-analyzers.md)), and namespaces per directory would make cycles: `Program` uses the registry of the commands, and the commands use `CheckContext` next to `Program`.

Every command implements one interface:

```text
internal interface ICheckCommand
{
    string Name { get; }
    string? ArgumentName => null;
    IEnumerable<Finding> Run(CheckContext context);
}
```

`ArgumentName` is the name of the one argument that follows the command, such as `<range>`, or `null` when the command takes none; the messages of a missing argument use it. `CheckContext` holds the repository root, the options of the run, the arguments of the commands by command name and the scans that several commands share; a scan is computed on first use. A command reports an input that does not exist or cannot be read — a file, a revision range — by throwing `CheckInputException`: `Program` writes its message to standard error and returns exit code 2.

## Finding and output

```text
public enum FindingSeverity { Error, Warning }

public readonly record struct Finding(
    string Path, int Line, int Column, FindingSeverity Severity, string Code, string Message)
```

`Finding.ToString()` is the only place that formats a line:

```text
<path>(<line>,<column>): <error|warning> <code>: <message>
```

- The path is relative to the repository root and uses `/`. A finding without a file of the repository names a git object instead: `commit/<sha>` or `tag/<name>`, place `(1,1)`; `Finding.ForCommit` and `Finding.ForTag` build such findings.
- Line and column start at 1; the constructor rejects smaller values. A column counts UTF-16 code units of the line.
- The message is English, one line. It names what is wrong and, where it helps, the second place or the value to change. It has no codes of requirements or decision records.
- `Finding.Pattern` is the regular expression of a line with a code of the repository, `ARCH` or `ENG`; `Finding.TryParse` parses such a line. Tests check every line of every own check against it, except the build errors of `examples`:

```text
^(?<path>[^(]+)\((?<line>\d+),(?<col>\d+)\): (error|warning) (ARCH|ENG)\d{3}: .+$
```

`examples` reports an error of the build of an example — of the compiler, an analyzer or the SDK — as a finding with the level `error` and the code of that tool, such as `CS0103` ([eng-docs.md](eng-docs.md#examples)). Its line has the form of `Finding.ToString()`, but `Finding.Pattern` does not match it: the pattern checks the codes of the repository, and the code of a tool is not one of them. The tests of `examples` compare these lines as text.

Findings go to standard output. Within a command they are sorted by path (ordinal), line and column, so two runs on the same input print the same lines. Messages of the application itself — an unknown command, a missing input file — go to standard error.

| Exit code | Meaning |
| :-: | :- |
| 0 | no finding with `error` |
| 1 | at least one finding with `error` |
| 2 | invalid invocation or an input that does not exist or cannot be read |

Warnings do not change the exit code.

## One source of the ENG codes

`EngCodes`, `Finding` and `FindingSeverity` are public types of their own library project:

| Item | Value |
| :- | :- |
| Project | `eng/findings/Great.Parts.Cel.Eng.Findings.csproj`, part of the solution |
| Target | `net10.0`; projects for `net11.0` reference it too |
| Packages | none: only the base library, no reflection |
| Settings | `IsAotCompatible=true`, so the trimming and Native AOT analyzers check it in every build; `IsPackable=false` |

`eng/checks`, the suite runner `tests/Great.Parts.Cel.Conformance` and `eng/difftest` reference this project, and every component that writes `ENG` findings does the same; a file-based app references it with `#:project`. No component formats a finding line or declares a code itself.

Why a project of its own:

- Each type exists in one assembly. `eng/tests` references `eng/checks` and `eng/difftest` and uses `EngCodes` and `Finding` through both. Source files compiled into each of them would give two types with one full name, and every use in `eng/tests` would be ambiguous.
- The runner is published under Native AOT. A reference to `eng/checks` would bring Roslyn into it; `eng/findings` brings nothing.
- These public types are not API of the packages: the API rules of the analyzer do not apply to `eng/` ([eng-analyzers.md](eng-analyzers.md)).

`EngCodes` is a `public static class` with one `public const string` field per code. The field name is the code in Pascal case, the value is the code, for example `Eng601 = "ENG601"`. The XML summary of the field states the meaning in one sentence. Fields are grouped by hundreds, in the order of numbers.

- A code is added together with the check that writes it and takes the next free number of its group. Numbers are not reused, and the meaning of a code does not change.
- No other file of the repository declares an `ENG` code. Checks pass `EngCodes` fields to `Finding`; tests refer to the same fields.

## Repository helpers

- **Root** — the nearest parent directory that contains `Great.Parts.Cel.slnx`, or the working directory given by `--root`.
- **File set** — all files under the root except `.git/`, `bin/`, `obj/`, `artifacts/`, `tests/cel-spec/` and `tests/cel-policy/` (copies of the data of the two suites). A C# file is generated by Roslyn's signs in the file itself, the marker comment or the name, see [Generated code](eng-checks-source.md#generated-code); checks of code skip it, and outside the allowed directories `suppressions` counts it as a suppression.
- **C# sources** — the C# files of the file set, generated files excluded, parsed once per symbol set of the targets, see [C# sources](eng-checks-source.md#c-sources).
- **The samples** — `samples/` is in the file set, so `suppressions` reads it, but `duplicates` does not: the tokens of its files are left out of the search, and a file of `samples/` forms no pair with itself or with any other file. The directory is a constant of the command, `DuplicatesCommand.ExcludedDirectory`, and only the directory `samples/` under the root is meant, not another one whose name starts with those letters. The reason is how the samples are used: a sample is copied whole into a project of the user, so each sample has its own introduction (the same usings, the same setup, the same print of the result), and the repeat between samples is intended; a helper that all samples share would be a file that the user has to copy too. The baseline `duplicates` of `eng/ratchet.json` therefore does not count the samples and does not grow with a new one. [eng-docs.md](eng-docs.md#samples) describes how the samples are built and run.
- **Positions** — line and column from an offset in a file read as UTF-8.
- **git** — runs the `git` program in the root and reads its output; no git library is used.

## Code registry test

`eng/tests/CodeRegistryTests.cs` checks that every code of the repository has a test on a violating example.

- `ENG` codes — the constant fields of `EngCodes`. The test also checks that every value is `ENG` and three digits, equals its field name in upper case and occurs once.
- `ARCH` codes — the `Rule ID` column of `eng/analyzers/AnalyzerReleases.Shipped.md` and `AnalyzerReleases.Unshipped.md`.
- A code has a test when a file named `*Tests.cs` under `eng/tests/` or `tests/` contains it as a token of code: the identifier of the `EngCodes` field or a string literal equal to the code. The files are read as C# sources, so a code in a comment does not count and a code under `#if` does. The registry test file itself is not searched.
- On failure the test `EveryCodeHasViolationTest` names every code without a test, for example `ENG604 has no test`.

The test reads only the repository: the codes in `EngCodes` and in the release files are the complete list.
