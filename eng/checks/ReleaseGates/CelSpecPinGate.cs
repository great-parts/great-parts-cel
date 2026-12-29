using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Great.Parts.Cel.Eng.Findings;

namespace Great.Parts.Cel.Eng.Checks;

/// <summary>
/// <c>ENG905</c>: each of the two pinned commits of the cel-spec suite includes every commit of the main branch of its repository that
/// is older than 6 weeks on the day of the release: the test data of cel-conformance (the branch <c>main</c>) and the protos and the
/// language definition of cel-spec (the branch <c>master</c>). The history of a branch is a bare clone without file contents in a
/// temporary directory; the gate fails when <c>git rev-list &lt;pinned&gt;..&lt;branch&gt; --before=&lt;date minus 42 days, 00:00 UTC&gt;</c>
/// is not empty. A pinned commit that is not in the history of its branch fails it too.
/// </summary>
internal static class CelSpecPinGate
{
    private const string DataPinPath = "tests/cel-spec/COMMIT";
    private const string LanguagePinPath = "tests/cel-spec/LANGUAGE_COMMIT";
    private const int Weeks = 6;

    /// <summary>Checks the two pins: the findings of the test data come first.</summary>
    /// <param name="root">The full path of the repository root.</param>
    /// <param name="date">The date of the release.</param>
    /// <param name="celConformance">The address or the path of the repository of cel-conformance.</param>
    /// <param name="celSpec">The address or the path of the repository of cel-spec.</param>
    internal static IEnumerable<Finding> Check(string root, DateOnly date, string celConformance, string celSpec)
    {
        Pin data = new("cel-conformance", "main", DataPinPath, celConformance);
        Pin language = new("cel-spec", "master", LanguagePinPath, celSpec);

        // Both files are read before any clone, so a missing or malformed one is reported without the network.
        string dataCommit = ReadPin(root, data);
        string languageCommit = ReadPin(root, language);
        return [.. CheckPin(data, dataCommit, date), .. CheckPin(language, languageCommit, date)];
    }

    private static List<Finding> CheckPin(Pin pin, string pinned, DateOnly date)
    {
        using ScratchDirectory scratch = new("gpc-cel-spec-");
        GitResult clone = Git.Run(scratch.Path, "clone", "--bare", "--quiet", "--filter=blob:none", "--single-branch", "--branch", pin.Branch, "--", pin.Repository, scratch.Path);
        if (!clone.Succeeded)
        {
            throw new CheckInputException($"the repository of {pin.Name} {pin.Repository} cannot be cloned: {FirstLine(clone.Error)}");
        }

        string shortPin = pinned[..8];
        GitResult ancestor = Git.Run(scratch.Path, "merge-base", "--is-ancestor", pinned, pin.Branch);
        if (ancestor.ExitCode != 0)
        {
            return [PinFinding(pin, $"pinned {pin.Name} commit {shortPin} is not in the history of {pin.Branch}")];
        }

        string before = date.AddDays(-Weeks * 7).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " 00:00:00 +0000";
        GitResult missing = Git.Run(scratch.Path, "log", "--max-count=1", "--format=%H %ct", "--before=" + before, pinned + ".." + pin.Branch);
        if (!missing.Succeeded)
        {
            throw new CheckInputException($"the history of {pin.Name} cannot be read: {FirstLine(missing.Error)}");
        }

        string[] newest = missing.Output.Trim().Split(' ');
        if (newest.Length != 2)
        {
            return [];
        }

        string day = DateTimeOffset.FromUnixTimeSeconds(long.Parse(newest[1], CultureInfo.InvariantCulture)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return [PinFinding(pin, $"pinned {pin.Name} commit {shortPin} does not include {pin.Branch} commit {newest[0][..8]} of {day}, older than {Weeks.ToString(CultureInfo.InvariantCulture)} weeks")];
    }

    private static Finding PinFinding(Pin pin, string message) => new(pin.Path, 1, 1, FindingSeverity.Error, EngCodes.Eng905, message);

    private static string ReadPin(string root, Pin pin)
    {
        string path = Path.Combine(root, pin.Path);
        if (!File.Exists(path))
        {
            throw new CheckInputException($"{pin.Path} does not exist");
        }

        string pinned = File.ReadAllText(path, Encoding.UTF8).Trim();
        return pinned.Length == 40 && IsHex(pinned)
            ? pinned
            : throw new CheckInputException($"{pin.Path} does not hold a full commit hash of 40 hexadecimal digits");
    }

    private static bool IsHex(string text)
    {
        foreach (char c in text)
        {
            if (!char.IsAsciiHexDigit(c))
            {
                return false;
            }
        }

        return true;
    }

    private static string FirstLine(string text)
    {
        string trimmed = text.Trim();
        int end = trimmed.IndexOf('\n', StringComparison.Ordinal);
        return end < 0 ? trimmed : trimmed[..end].TrimEnd();
    }

    // One pinned commit: the name of the repository, its main branch, the file of the pin and the address of the repository.
    private sealed record Pin(string Name, string Branch, string Path, string Repository);
}
