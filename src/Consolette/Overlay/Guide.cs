namespace Consolette;

/// <summary>
/// A guided setup: questions, texts and work that hang on one line, from the title to the last word. The short way is
/// <code>
/// UI.Guide("Create a project", g =>
/// {
///     string name = g.Ask("Name");
///     string kind = g.Select("Kind", ["Web", "Console"]);
///     g.Status("Creating files", _ => Create(name, kind));
///     g.End("Ready");
/// });
/// </code>
/// Everything else of the library works in it too: <c>UI.Table</c>, <c>UI.Say</c> and <c>UI.Progress</c> get the line at their left side.
/// </summary>
public sealed class Guide
{
    private readonly StyledLine _title;
    private GuideStyle? _style;
    private StyledLine _cancelled = "Cancelled";
    private GuideOutput? _output;
    private bool _ended;

    /// <summary>Creates a guide with its title.</summary>
    public Guide(StyledLine title) => _title = title ?? throw new ArgumentNullException(nameof(title));

    /// <summary>Applies a preset from <see cref="GuideStyles"/>.</summary>
    public Guide Style(GuideStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>Sets the last words when the user presses Esc or Ctrl+C, for example "Nothing was changed".</summary>
    public Guide OnCancel(StyledLine text)
    {
        _cancelled = text ?? throw new ArgumentNullException(nameof(text));
        return this;
    }

    // ------------------------------------------------------------------ running

    /// <summary>Runs the guide. Returns false when the user pressed Esc or Ctrl+C.</summary>
    public bool Run(Action<Guide> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        UiOutput below = Begin();
        return Guarded(below, () =>
        {
            work(this);
            Finish();
        });
    }

    /// <summary>Runs a guide with work that waits. Await the result; it is false when the user pressed Esc or Ctrl+C.</summary>
    public Task<bool> Run(Func<Guide, Task> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        UiOutput below = Begin();
        Task running = Task.CompletedTask;
        // Work that only throws counts as a Func for the compiler, and nobody awaits it. So what happens before the first await
        // comes at once and is not kept in a task that nobody looks at.
        return Guarded(below, () => running = work(this)) ? Wait() : Task.FromResult(false);

        async Task<bool> Wait()
        {
            try
            {
                await running.ConfigureAwait(false);
                Finish();
                return true;
            }
            catch (OperationCanceledException error) when (PromptLoop.IsFromUser(error) && !IsClosed(below))
            {
                Cancel();
                return false;
            }
            catch (Exception error) when (!IsClosed(below))
            {
                Fail(error);
                throw;
            }
        }
    }

    private bool Guarded(UiOutput below, Action work)
    {
        bool good = true;
        UI.With(_output, () =>
        {
            try
            {
                work();
            }
            catch (OperationCanceledException error) when (PromptLoop.IsFromUser(error) && !IsClosed(below))
            {
                Cancel();
                good = false;
            }
            catch (Exception error) when (!IsClosed(below))
            {
                Fail(error);
                throw;
            }
        });
        return good;
    }

    private void Finish()
    {
        if (!_ended) End("Done");
    }

    private UiOutput Begin()
    {
        UiOutput below = UI.Output;
        GuideStyle look = _style ?? (UI.Prompts.Style.Ascii ? GuideStyles.Ascii : GuideStyles.Track);
        _output = new GuideOutput(below, look);
        _ended = false;
        UiTheme theme = ThemeManager.Current;
        UiStyle main = look.Tone.Style(theme).Bold();
        Row title = _title.Row(theme, main);
        if (look.Tag) title = RowKit.Of(" ", main).Put(title).Put(" ", main).OnStyle(RowKit.Filled(main.Foreground).Bold());
        _output.Write(TextLayout.Wrap(title, _output.Width), GuideRow.Title);
        if (!look.Loose) Space();
        return below;
    }

    /// <summary>A full screen that is closed takes no more text.</summary>
    private static bool IsClosed(UiOutput output) => output is UiScreen.Output { Screen.HasEnded: true };

    private void Cancel()
    {
        if (!_ended) Last(_cancelled, Tone.Warning, null);
    }

    private void Fail(Exception error)
    {
        if (!_ended) Last(new StyledLine(error.Message), Tone.Error, null);
    }

    private GuideOutput Output => _output ?? throw new InvalidOperationException("The guide does not run. Use UI.Guide(\"Title\", g => …) or new Guide(\"Title\").Run(g => …).");

    /// <summary>A piece of the line without a text.</summary>
    private void Space() => Output.Space();

    /// <summary>Everything that begins something new calls this first.</summary>
    private void Next()
    {
        if (Output.Style.Loose) Space();
    }

    // ------------------------------------------------------------------ questions

    /// <summary>Asks for a text.</summary>
    public string Ask(string question, string? defaultValue = null, string? placeholder = null, Func<string, string?>? validate = null)
    {
        Next();
        return UI.Ask(question, defaultValue, placeholder, validate);
    }

    /// <summary>Asks for a value of any type that can be read from a text: <c>int port = g.Ask("Port", 8080)</c>.</summary>
    public T Ask<T>(string question, T defaultValue, Func<T, string?>? validate = null) where T : IParsable<T>
    {
        Next();
        return UI.Ask(question, defaultValue, validate);
    }

    /// <summary>Asks a question that you built yourself: <c>g.Ask(new NumberBox("Port").Default(8080))</c>. A <see cref="Form"/> works too.</summary>
    public TResult Ask<TQuestion, TResult>(Prompt<TQuestion, TResult> question) where TQuestion : Prompt<TQuestion, TResult>
    {
        ArgumentNullException.ThrowIfNull(question);
        Next();
        return question.Ask();
    }

    /// <summary>Asks for a password. It is not shown.</summary>
    public string Password(string question = "Password", Func<string, string?>? validate = null)
    {
        Next();
        return UI.AskPassword(question, validate);
    }

    /// <summary>Asks yes or no.</summary>
    public bool Confirm(string question, bool? defaultToYes = null)
    {
        Next();
        return UI.Confirm(question, defaultToYes);
    }

    /// <summary>Asks for one item of a list.</summary>
    public T Select<T>(string question, IEnumerable<T> items, Func<T, string>? name = null)
    {
        Next();
        return UI.Select(question, items, name);
    }

    /// <summary>Asks for some items of a list.</summary>
    public IReadOnlyList<T> SelectMany<T>(string question, IEnumerable<T> items, Func<T, string>? name = null)
    {
        Next();
        return UI.SelectMany(question, items, name);
    }

    // ------------------------------------------------------------------ texts and work

    /// <summary>Writes a line with tags such as <c>&lt;b&gt;</c>.</summary>
    public Guide Say(string text) => Show(UI.Markup(text));

    /// <summary>Writes a line with tags. The values in it are never read as tags.</summary>
    public Guide Say(MarkupText text) => Show(UI.Markup(text));

    /// <summary>Shows any component: a table, a tree, a pane.</summary>
    public Guide Show(UiComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);
        Next();
        Output.Print(component);
        return this;
    }

    /// <summary>Begins a new part of the guide with a title of its own.</summary>
    public Guide Part(StyledLine title)
    {
        ArgumentNullException.ThrowIfNull(title);
        Space();
        UiTheme theme = ThemeManager.Current;
        Output.Write(TextLayout.Wrap(title.Row(theme, Output.Style.Tone.Style(theme).Bold()), Output.Width), GuideRow.Text);
        return this;
    }

    /// <summary>Says that something went well.</summary>
    public Guide Ok(StyledLine text) => Said(text, StatusLevel.Success);

    /// <summary>Says that something needs attention.</summary>
    public Guide Warn(StyledLine text) => Said(text, StatusLevel.Warning);

    /// <summary>Says that something went wrong. The guide goes on.</summary>
    public Guide Error(StyledLine text) => Said(text, StatusLevel.Error);

    private Guide Said(StyledLine text, StatusLevel level) => Show(new StatusIndicator().Style(StatusStyles.Letters).Show(text, level));

    /// <summary>Shows a spinner while the work runs, and one line at the end.</summary>
    public void Status(string text, Action<LiveStatus> work)
    {
        Next();
        UI.Status(text, work);
    }

    /// <summary>Shows a spinner while the work runs, and returns its result.</summary>
    public T Status<T>(string text, Func<LiveStatus, T> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        T result = default!;
        Status(text, status => { result = work(status); });
        return result;
    }

    /// <summary>Shows a spinner while the work runs. Await the result.</summary>
    public Task Status(string text, Func<LiveStatus, Task> work)
    {
        Next();
        return UI.Status(text, work);
    }

    /// <summary>The last words. <paramref name="more"/> stands below them, for example what to do next.</summary>
    public void End(StyledLine text, UiComponent? more = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        Last(text, Tone.Success, more);
    }

    private void Last(StyledLine text, Tone tone, UiComponent? more)
    {
        if (_ended) return;
        _ended = true;
        UiTheme theme = ThemeManager.Current;
        List<Row> rows = TextLayout.Wrap(text.Row(theme, tone.Style(theme).Bold()), Output.Width);
        if (more is not null) rows.AddRange(more.RowsFor(Output.Width));
        Space();
        Output.Write(rows, GuideRow.Last);
    }
}
