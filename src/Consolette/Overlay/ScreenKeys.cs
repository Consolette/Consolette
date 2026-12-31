namespace Consolette;

/// <summary>
/// The keys of a window, each one said once: it works, it stands in the last line, ? shows all of them, and Ctrl+P finds them by name.
/// <code>
/// UI.FullScreen(() => Page(), keys => keys
///     .On("r", "reload", Reload)
///     .On("Ctrl+S", "save", Save, when: () => changed));
/// </code>
/// q and Esc close the window, as long as you do not use them for something else.
/// </summary>
public sealed class ScreenKeys
{
    private const string Moving = "⠋⠙⠹⠸⠼⠴⠦⠧⠇⠏";

    private sealed class Command(string[] names, string text, Func<Task> run, Func<bool>? when)
    {
        public string[] Names => names;

        public string Text => text;

        /// <summary>The work that is not finished yet.</summary>
        public Task? Work { get; private set; }

        public bool IsOn => when?.Invoke() != false;

        public bool Has(ConsoleKeyInfo key) => Array.Exists(names, name => KeyText.Matches(name, key));

        /// <summary>Starts the work. Once more only when it is finished.</summary>
        public void Run()
        {
            Settle();
            PromptLoop.OneStepBack(() => Work ??= run());
        }

        /// <summary>Forgets finished work. An error in it comes out here.</summary>
        public void Settle()
        {
            if (Work is not { IsCompleted: true } done) return;
            Work = null;
            Finish(done);
        }

        /// <summary>Waits for work that still goes on.</summary>
        public void Finish()
        {
            if (Work is { } open) Finish(open);
        }

        private static void Finish(Task work) => PromptLoop.OneStepBack(() => work.GetAwaiter().GetResult());
    }

    private readonly List<Command> _commands = [];
    private readonly List<(Command Work, (int Column, int Row)? Place, Action? Changed)> _clicked = []; // what clicks on components and menus have started

    internal ScreenKeys()
    {
    }

    /// <summary>The look of the last line.</summary>
    internal KeyHelpStyle Look { get; private set; } = KeyHelpStyles.Plain;

    internal bool IsShown { get; private set; } = true;

    internal bool IsClosed { get; private set; }

    /// <summary>True while work of a key goes on.</summary>
    internal bool IsBusy => _clicked.Count > 0 || _commands.Exists(command => command.Work is not null);

    internal bool Any => _commands.Count > 0;

    /// <summary>True when a letter or a digit is a key of the program, so it does not begin to filter a list.</summary>
    internal bool HasLetters => _commands.Exists(command => Array.Exists(command.Names, name => name.Length == 1 && char.IsLetterOrDigit(name[0])));

    // ------------------------------------------------------------------ what the program says

    /// <summary>
    /// Gives a key a name and something to do: <c>keys.On("r", "reload", Reload)</c>. Keys are written like "r", "?", "Ctrl+S", "Alt+Enter", "F5" or
    /// "Del", several with a blank between them: "F5 r". With <paramref name="when"/> the key works and is shown only while that is true. A letter goes
    /// into the text while the user writes one. The action can ask: the question lies on the picture, and Esc goes back to the window.
    /// </summary>
    public ScreenKeys On(string keys, StyledLine text, Action action, Func<bool>? when = null)
    {
        ArgumentNullException.ThrowIfNull(action);
        return Add(keys, text, () =>
        {
            action();
            return Task.CompletedTask;
        }, when);
    }

    /// <summary>
    /// The same for work that waits: <c>keys.On("r", "reload", async () => items = await Load())</c>. The window goes on, the last line shows that something
    /// runs, and a new picture is drawn at the end.
    /// </summary>
    public ScreenKeys On(string keys, StyledLine text, Func<Task> action, Func<bool>? when = null) =>
        Add(keys, text, action ?? throw new ArgumentNullException(nameof(action)), when);

    private ScreenKeys Add(string keys, StyledLine text, Func<Task> run, Func<bool>? when)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keys);
        ArgumentException.ThrowIfNullOrWhiteSpace(text?.PlainText, nameof(text));
        string[] names = keys.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach (string name in names) KeyText.Checked(name, nameof(keys));

        _commands.Add(new Command(names, text.PlainText, run, when));
        return this;
    }

    /// <summary>Applies a look from <see cref="KeyHelpStyles"/> to the last line.</summary>
    public ScreenKeys Style(KeyHelpStyle style)
    {
        Look = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>Shows or hides the line with the keys. They work in both cases.</summary>
    public ScreenKeys ShowKeys(bool show = true)
    {
        IsShown = show;
        return this;
    }

    /// <summary>
    /// Lists, tabs, tables, fields, names of keys and everything with <see cref="UiComponent.OnClick(Action)"/> take clicks:
    /// <c>UI.FullScreen(() => page, keys => keys.Mouse())</c>. More in <see cref="UiScreen.Mouse"/>.
    /// </summary>
    public ScreenKeys Mouse(bool on = true)
    {
        WantsMouse = on;
        return this;
    }

    /// <summary>What the program has said about the mouse since the last picture.</summary>
    internal bool? WantsMouse { get; set; }

    /// <summary>Closes the window, for a key of your own: <c>keys.On("x", "leave", keys.Close)</c>.</summary>
    public void Close() => IsClosed = true;

    // ------------------------------------------------------------------ for the window

    /// <summary>Runs the command of this key. False when there is none.</summary>
    internal bool Run(ConsoleKeyInfo key)
    {
        if (_commands.Find(command => command.IsOn && command.Has(key)) is not { } found) return false;
        found.Run();
        return true;
    }

    /// <summary>
    /// Starts the work of a component that was clicked. In the same <paramref name="place"/> once more only when it is finished. What somebody has chosen in a
    /// menu has no place and always begins. <paramref name="changed"/> comes as soon as the work waits, and once more at its end.
    /// </summary>
    internal void Start(Func<Task> work, (int Column, int Row)? place = null, Action? changed = null)
    {
        if (place is not null && _clicked.Exists(one => one.Place == place)) return;
        var command = new Command([], string.Empty, work, null);
        command.Run();
        changed?.Invoke();
        if (command.Work is { } begun) _clicked.Add((command, place, begun.IsCompleted ? null : changed));
    }

    /// <summary>True when the program uses a key with this name, so it has no other meaning.</summary>
    internal bool Uses(string name) => _commands.Exists(command => Array.IndexOf(command.Names, name) >= 0);

    internal void Settle()
    {
        foreach (Command command in _commands) command.Settle();
        for (int i = _clicked.Count - 1; i >= 0; i--)
        {
            (Command work, _, Action? changed) = _clicked[i];
            if (work.Work is { IsCompleted: false }) continue;
            _clicked.RemoveAt(i);
            work.Settle();
            changed?.Invoke();
        }
    }

    /// <summary>Waits for work that still goes on when the window closes, so that nothing is half done and no error is lost.</summary>
    internal void Finish()
    {
        foreach (Command command in _commands) command.Finish();
        foreach ((Command work, _, _) in _clicked) work.Finish();
    }

    /// <summary>The names for the last line. A moving sign stands before what runs.</summary>
    internal IEnumerable<(string Key, string Text)> Names()
    {
        foreach (Command command in _commands)
        {
            if (!command.IsOn) continue;
            string text = command.Work is null ? command.Text : $"{Moving[(int)(Environment.TickCount64 / 80 % Moving.Length)]} {command.Text}";
            yield return (string.Join(' ', command.Names), text);
        }
    }

    /// <summary>The commands as a list to search.</summary>
    internal Palette AsPalette()
    {
        var palette = new Palette();
        foreach (Command command in _commands)
        {
            if (command.IsOn) palette.Add(char.ToUpperInvariant(command.Text[0]) + command.Text[1..], string.Join(' ', command.Names), command.Run);
        }

        return palette;
    }
}
