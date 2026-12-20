using System.Globalization;

namespace Consolette;

/// <summary>
/// Asks for a file: <c>string picture = new FilePicker("Which picture?").StartIn("~/Pictures").Only("*.png", "*.jpg").Ask()</c>. Enter opens a
/// folder or takes a file, the arrow to the left goes up, and typing filters. A path can be typed too: "../", "~/" or "/etc/".
/// The answer is the whole path. The short way is <c>UI.PickFile()</c>.
/// </summary>
public sealed class FilePicker : FilePrompt<FilePicker, string>
{
    /// <summary>Creates the question.</summary>
    public FilePicker(StyledLine? label = null, IInputReader? reader = null) : base(label, reader, new FileBrowser())
    {
    }

    /// <summary>Creates a picker that reads from <paramref name="reader"/>.</summary>
    public FilePicker(IInputReader reader) : this(null, reader)
    {
    }

    /// <summary>Lets the user choose several files, also from different folders. What was set before stays: the start, the kinds of files, the checks.</summary>
    public MultiFilePicker Many()
    {
        var many = new MultiFilePicker(Browser);
        many.TakeOver(this);
        return many;
    }

    private protected override void DefaultChanged(string value) => Browser.StartAt = value ?? string.Empty;

    private protected override bool TryRead(out string answer, out string problem) => Browser.TryOne(out answer, out problem);

    private protected override Row Describe(string answer, UiTheme theme) => PathInColor(answer, theme);

    private protected override string? ReadLine(string line) => line.Trim().Length == 0 && HasDefault ? Browser.GiveDefault(DefaultValue) : Browser.Give(line);
}

/// <summary>
/// Asks for some files: <c>new MultiFilePicker("Attach what?").Ask()</c>. Space chooses a file, also in more than one folder. When
/// nothing is chosen, Enter takes the file under the cursor. The files of <c>Default</c> are chosen at the beginning, and
/// <c>Default([])</c> means that Enter alone gives no files. The short way is <c>UI.PickFiles()</c>.
/// </summary>
public sealed class MultiFilePicker : FilePrompt<MultiFilePicker, IReadOnlyList<string>>
{
    /// <summary>Creates the question.</summary>
    public MultiFilePicker(StyledLine? label = null, IInputReader? reader = null) : base(label, reader, new FileBrowser { Many = true })
    {
    }

    /// <summary>Creates a picker that reads from <paramref name="reader"/>.</summary>
    public MultiFilePicker(IInputReader reader) : this(null, reader)
    {
    }

    internal MultiFilePicker(FileBrowser browser) : base(null, null, browser) => browser.Many = true;

    internal void TakeOver(FilePicker one) => Continue(one, path => [path], paths => paths);

    private protected override void DefaultChanged(IReadOnlyList<string> value) => Browser.StartWith = value ?? [];

    private protected override bool TryRead(out IReadOnlyList<string> answer, out string problem) => Browser.TryMany(out answer, out problem);

    private protected override Row Describe(IReadOnlyList<string> answer, UiTheme theme)
    {
        if (answer.Count == 0) return RowKit.Of("(nothing)", theme.MutedStyle);
        if (answer.Count == 1) return PathInColor(answer[0], theme);
        int shown = answer.Count > 5 ? 3 : answer.Count;
        Row row = RowKit.Of(RowKit.Clean(string.Join(", ", answer.Take(shown).Select(Browser.NameOf))), theme.AccentStyle.WithBold(false));
        return shown == answer.Count ? row : row.Put(string.Create(CultureInfo.InvariantCulture, $" and {answer.Count - shown} more"), theme.MutedStyle);
    }

    /// <summary>In a pipe the paths stand in one line with commas between them.</summary>
    private protected override string? ReadLine(string line)
    {
        if (line.Trim().Length == 0 && HasDefault) return DefaultValue.Select(Browser.GiveDefault).FirstOrDefault(problem => problem is not null);
        if (!line.Contains(',') || Browser.Exists(line)) return Browser.Give(line);
        return line.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(Browser.Give).FirstOrDefault(problem => problem is not null);
    }
}
