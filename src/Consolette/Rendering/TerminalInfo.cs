using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// What the library has found out about the terminal: <c>if (UI.Terminal.CanNotify) …</c>. It is a component too, so
/// <c>UI.Terminal.Print()</c> shows everything, for example for a question about a problem.
/// </summary>
public sealed class TerminalInfo : UiBlock<TerminalInfo>
{
    // Most programs want to know only the size. An answer of the terminal takes time, and one that does not know a question can even show it as text. So it is
    // asked at the first look at something that only it knows, and a native program that never looks does not carry the code for it.
    private bool _asks;
    private Func<PictureMode>? _pictures;
    private Func<bool>? _tabState;

    /// <summary>The name of the terminal program, as far as it says it.</summary>
    public string Name { get; init; } = "Unknown";

    /// <summary>The columns and rows of the window.</summary>
    public (int Width, int Height) Size { get; init; } = (80, 24);

    /// <summary>False for a pipe and for a file.</summary>
    public bool IsInteractive { get; init; } = true;

    /// <summary>The colors that it shows.</summary>
    public ColorMode Colors { get; init; }

    /// <summary>Whether the background is light. Null: nobody knows, and the library takes it as dark.</summary>
    public bool? IsLight { get => _asks && AutoTheme.TryFind(out _) ? AutoTheme.IsLight : field; init; }

    /// <summary>The background, when the terminal has said it.</summary>
    public UiColor Background { get => _asks && AutoTheme.TryFind(out _) ? AutoTheme.Background : field; init; }

    /// <summary>How pictures are drawn: with <see cref="PictureMode.Blocks"/>, or with real pixels.</summary>
    public PictureMode Pictures { get => _pictures?.Invoke() ?? field; init; } = PictureMode.Blocks;

    /// <summary>A text can open an address on a click.</summary>
    public bool HasLinks { get; init; }

    /// <summary>It takes a text for the clipboard, see <see cref="UI.Copy"/>. The user can switch that off.</summary>
    public bool CanCopy { get; init; }

    /// <summary>It shows messages on the desktop, see <see cref="UI.Notify"/>.</summary>
    public bool CanNotify { get; init; }

    /// <summary>It shows a progress in its tab or in the taskbar.</summary>
    public bool HasTabProgress { get; init; }

    /// <summary>It shows in its tab whether the program works, waits for an answer or is done, see <see cref="UI.TabProgress"/>.</summary>
    public bool HasTabState { get => _tabState?.Invoke() ?? field; init; }

    /// <summary>Pictures move here. On a build server, in a pipe and in plain mode they do not.</summary>
    public bool CanMove { get; init; }

    /// <summary>The build server that runs the program, or null.</summary>
    public string? BuildServer { get; init; }

    /// <summary>The AI agent that has started the program, as it calls itself, or null. In a terminal it gets words and no drawings, see <see cref="UI.Plain"/>.</summary>
    public string? Agent { get; init; }

    /// <summary>It can say that Shift was held with Enter.</summary>
    internal bool TellsShiftEnter { get; init; }

    /// <summary>It is the page of <c>UI.Serve</c>. That is a window of ours, so nobody has chosen its colors, and it understands a few codes of our own.</summary>
    internal bool IsPage { get; init; }

    /// <summary>The terminal of this program.</summary>
    internal static TerminalInfo Here()
    {
        UiOutput output = UI.Output;
        RemoteTerminal? remote = RemoteTerminal.Now;
        bool terminal = output.IsInteractive;
        return new TerminalInfo
        {
            _asks = remote is null, // another connection has said everything at its beginning
            _pictures = remote is null ? () => PictureSheet.ModeIn(output) : null,
            _tabState = remote is null ? () => WantsState(output) : null,
            IsLight = remote?.Info?.IsLight,
            Background = remote?.Info?.Background ?? UiColor.None,
            Name = remote is null ? TerminalDetection.NameOfTerminal() : remote.Info?.Name ?? "Unknown",
            Size = (output.Width, output.Size.Height),
            IsInteractive = terminal,
            Colors = output.Colors,
            HasLinks = terminal && TerminalDetection.HasLinks(),
            CanCopy = terminal && TerminalDetection.CanCopy(),
            CanNotify = terminal && TerminalDetection.Messages() != MessageCode.None,
            HasTabProgress = terminal && (remote is null ? TerminalDetection.HasTabProgress() : remote.Info?.HasTabProgress == true),
            CanMove = terminal && (remote is null ? TerminalDetection.CanMove : !UI.Plain),
            BuildServer = remote is null ? TerminalDetection.BuildServer()?.Name : null,
            Agent = remote is null ? TerminalDetection.Agent() : null,
            TellsShiftEnter = terminal && TerminalDetection.TellsShiftEnter(),
        };
    }

    private static bool WantsState(UiOutput output)
    {
        TerminalQuestion.AskState();
        return output.IsInteractive && (TerminalQuestion.WantsState ?? TerminalDetection.WantsState());
    }

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        UiStyle text = theme.TextStyle, muted = theme.MutedStyle;
        Row Yes(bool yes, string hint = "") => RowKit.Of(yes ? "yes" : "no", yes ? theme.SuccessStyle : muted).Put(yes && hint.Length > 0 ? "  " + hint : "", muted);

        var lines = new List<(string Name, Row Value)> { ("Terminal", RowKit.Of(IsInteractive ? Name : "none, a pipe or a file", text)) };
        if (BuildServer is { } server) lines.Add(("Build server", RowKit.Of(server, theme.InfoStyle)));
        if (Agent is { } agent) lines.Add(("Agent", RowKit.Of(agent, theme.InfoStyle)));
        lines.Add(("Window", RowKit.Of($"{Size.Width} × {Size.Height}", text)));
        lines.Add(("Colors", Colors switch
        {
            ColorMode.TrueColor => RowKit.Paint("16 million", theme.Gradient),
            ColorMode.Ansi256 => RowKit.Of("256", text),
            ColorMode.Ansi16 => RowKit.Of("16", text),
            _ => RowKit.Of("none", muted),
        }));
        if (IsInteractive)
        {
            Row background = RowKit.Of(IsLight switch { true => "light", false => "dark", _ => "not known" }, IsLight is null ? muted : text);
            if (Background is { Kind: ColorKind.Rgb } color) background.Put($"  #{color.R:x2}{color.G:x2}{color.B:x2}", muted);
            lines.Add(("Background", background));
            lines.Add(("Pictures", Pictures == PictureMode.Blocks ? RowKit.Of("blocks", muted) : RowKit.Of("real pixels", theme.SuccessStyle).Put($"  {Pictures.ToString().ToLowerInvariant()}", muted)));
            lines.Add(("Movement", Yes(CanMove)));
            lines.Add(("Links", Yes(HasLinks)));
            lines.Add(("Clipboard", Yes(CanCopy, "if the user allows it")));
            lines.Add(("Messages", Yes(CanNotify)));
            lines.Add(("Tab progress", Yes(HasTabProgress)));
            lines.Add(("Tab state", Yes(HasTabState)));
        }

        int names = lines.Max(line => line.Name.Length);
        bool beside = width >= names + 14;
        var rows = new List<Row>();
        foreach ((string name, Row value) in lines)
        {
            if (!beside) rows.AddRange(TextLayout.Wrap(RowKit.Of(name, theme.AccentStyle), width));
            int indent = beside ? names + 3 : width > 12 ? 2 : 0;
            List<Row> values = TextLayout.Wrap(value, Math.Max(1, width - indent));
            for (int i = 0; i < values.Count; i++) rows.Add((beside && i == 0 ? RowKit.Of(name, theme.AccentStyle) : []).Pad(indent).Put(values[i]));
        }

        return rows;
    }
}
