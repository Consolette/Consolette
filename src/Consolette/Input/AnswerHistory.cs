namespace Consolette;

/// <summary>The older answers of a question, in a list of the program or in a file, and the one that the user looks at now.</summary>
internal sealed class AnswerHistory
{
    private readonly IList<string>? _list;
    private readonly HistoryFile? _file;
    private string _draft = string.Empty;
    private int _past = -1;

    public AnswerHistory(IList<string> answers) => _list = answers ?? throw new ArgumentNullException(nameof(answers));

    public AnswerHistory(string name) => _file = new HistoryFile(name);

    /// <summary>The answers, the newest last.</summary>
    public IList<string> Answers => _list ?? _file!.Answers;

    /// <summary>True while the field shows an older answer that nobody has changed.</summary>
    public bool IsOpen => _past >= 0;

    /// <summary>The user types something of his own again.</summary>
    public void Leave() => _past = -1;

    /// <summary>
    /// Goes to an older (-1) or a newer (1) answer and gives back the text for the field. Behind the newest one is what was typed before.
    /// Null: there is nothing in this direction.
    /// </summary>
    public string? Turn(int by, string typed)
    {
        IList<string> answers = Answers;
        if (answers.Count == 0 || (!IsOpen && by > 0)) return null;
        if (!IsOpen) (_draft, _past) = (typed, answers.Count);
        int next = Math.Max(0, _past + by);
        _past = next >= answers.Count ? -1 : next;
        return IsOpen ? answers[_past] : _draft;
    }

    /// <summary>Every answer once, the newest first, for a search.</summary>
    public List<Suggestion> Newest() => [.. Answers.Reverse().Where(text => text.Length > 0).Distinct().Select(text => new Suggestion(text))];

    public void Add(string answer)
    {
        if (answer.Length == 0) return;
        if (_file is not null) _file.Add(answer);
        else if (_list!.LastOrDefault() != answer) _list!.Add(answer);
    }
}
