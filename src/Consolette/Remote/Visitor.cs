using System.Globalization;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// Somebody at the other end of a connection. Everything that the program sets there, such as <c>UI.Theme</c>, is for this person alone, and
/// what it does not set is as in the whole program. Without such a person every setting costs one look at a field.
/// </summary>
internal sealed class Visitor(RemoteTerminal terminal)
{
    /// <summary>The words have to be made again.</summary>
    public const int Changed = -1;

    private readonly Lock _gate = new();
    private Dictionary<string, List<string>>? _histories;
    private PromptSettings? _prompts;
    private UiLog? _log;

    /// <summary>The person for whom this code runs, also in the tasks and threads that it starts. Null: the one at the console.</summary>
    public static Visitor? Now => Visit.Now?.Person;

    public RemoteTerminal Terminal => terminal;

    /// <summary>The languages of the person, the best one first, for <c>UI.Language = "auto"</c>. Null: nobody has said it.</summary>
    public string? Speaks { get; init; }

    /// <summary>Gets an error of a thread that the program of this person has started and that nobody catches. Null: it ends everything, as in every program.</summary>
    public Action<Exception>? Fails { get; set; }

    // What the program has set for this person. Null: nothing.

    public ThemeManager.State? Theme { get; set; }

    public CultureInfo? Culture { get; set; }

    public string? Language { get; set; }

    /// <summary>The words of <c>UI.Words["move"] = "go"</c>.</summary>
    public Dictionary<string, string>? Words { get; set; }

    /// <summary>All texts of the library for this person, as they were at <see cref="Change"/>. Null: English as it stands in the source.</summary>
    public Phrases? Phrases { get; set; }

    /// <summary>The number of the last change of the words that <see cref="Phrases"/> knows, or <see cref="Changed"/>.</summary>
    public int Change { get; set; } = Changed;

    /// <summary>True when this person does not have the same texts as the whole program.</summary>
    public bool HasWords => Language is not null || Words is not null;

    public bool? Plain { get; set; }

    public bool? Emoji { get; set; }

    public bool? TabProgress { get; set; }

    /// <summary>For <c>UI.NotifyAfter</c>. An infinite time is never.</summary>
    public TimeSpan? NotifyAfter { get; set; }

    public PictureMode? Pictures { get; set; }

    /// <summary>The settings of the questions. What is not set here is as in <paramref name="all"/>.</summary>
    public PromptSettings PromptsOf(PromptSettings all)
    {
        lock (_gate) return _prompts ??= new PromptSettings(all);
    }

    /// <summary>The log. It begins like the one of the whole program, but the lines go to this person, and nobody else gets them into a view.</summary>
    public UiLog LogOf(UiLog all)
    {
        lock (_gate) return _log ??= all.Copy();
    }

    /// <summary>The program of this person is over.</summary>
    public void End()
    {
        lock (_gate) _log?.CloseFiles();
    }

    /// <summary>The older answers under this name. A file would show them to everybody, so they are kept only until the program ends.</summary>
    public List<string> History(string name)
    {
        lock (_gate)
        {
            _histories ??= [];
            return _histories.TryGetValue(name, out List<string>? answers) ? answers : _histories[name] = [];
        }
    }
}

/// <summary>Code that runs for a person, from its start to its end. There can be several at the same time, for example a program and a message to all.</summary>
internal sealed class Visit(Visitor person)
{
    /// <summary>It is made for the first person, so that a program without one has nothing of it.</summary>
    private static class Flow
    {
        public static readonly AsyncLocal<Visit?> Here = new();
    }

    public static Visit? Now
    {
        get => RemoteTerminal.IsUsed ? Flow.Here.Value : null;
        set { if (RemoteTerminal.IsUsed && Flow.Here.Value != value) Flow.Here.Value = value; }
    }

    public Visitor Person => person;

    /// <summary>What this code writes to: the terminal of the person, until it sets something else.</summary>
    public UiOutput Output { get; set; } = person.Terminal;
}
