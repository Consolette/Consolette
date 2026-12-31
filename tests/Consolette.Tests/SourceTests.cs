using System.Text.RegularExpressions;
using Xunit;

namespace Consolette.Tests;

/// <summary>What everybody who opens the code can rely on.</summary>
public sealed partial class SourceTests
{
    /// <summary>A file that is longer does more than one job. Files that a script writes do not count.</summary>
    private const int MostLines = 850;

    private static IEnumerable<(string Name, string Text)> Files(string kind = "*.cs")
    {
        string folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "Consolette.slnx"))) folder = Path.GetDirectoryName(folder)!;
        string output = Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar, made = Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar;
        return Directory.EnumerateFiles(Path.Combine(folder, "src"), kind, SearchOption.AllDirectories)
            .Where(file => !file.Contains(output, StringComparison.Ordinal) && !file.Contains(made, StringComparison.Ordinal))
            .Select(file => (Path.GetFileName(file), File.ReadAllText(file)))
            .Where(file => !file.Item2.StartsWith("// Written by tools/", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("*.cs"), InlineData("*.html"), InlineData("*.js")]
    public void No_file_is_too_long(string kind) =>
        Assert.DoesNotContain(Files(kind).Select(file => (file.Name, Lines: file.Text.Count(c => c == '\n'))), file => file.Lines > MostLines);

    [Fact]
    public void The_looks_of_a_component_stand_in_a_file_of_their_own() =>
        Assert.Empty(Files().Where(file => Looks().IsMatch(file.Text) && !StyleFile().IsMatch(file.Name)).Select(file => file.Name));

    [GeneratedRegex(@"^public static (partial )?class \w+Styles\b", RegexOptions.Multiline)]
    private static partial Regex Looks();

    [GeneratedRegex(@"Styles?\.cs$")]
    private static partial Regex StyleFile();
}
