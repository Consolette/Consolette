namespace Consolette;

// Older answers: up and down bring them back, Ctrl+R looks for one of them.
public abstract partial class WordPrompt<TSelf, TResult>
{
    private AnswerHistory? _history;
    private List<Suggestion>? _old; // the older answers, while the user looks for one
    private string _before = string.Empty; // the line before the search

    /// <summary>
    /// Up and down bring back the older answers, and Ctrl+R looks for one. The new answer is added to the end of the list. With a name instead
    /// of a list they stay after the end of the program.
    /// </summary>
    public TSelf History(IList<string> answers)
    {
        _history = new AnswerHistory(answers);
        return (TSelf)this;
    }

    /// <summary>
    /// Keeps the last 500 answers under this name, also after the end of the program: <c>.History("shop")</c>. Up and down bring them back, and
    /// Ctrl+R looks for one. They are in the data folder of the user, and only the user can read them. The path of a file works too.
    /// </summary>
    public TSelf History(string name)
    {
        _history = new AnswerHistory(name);
        return (TSelf)this;
    }

    private bool IsSearching => _old is not null;

    private bool TurnHistory(int by)
    {
        if (IsSearching || _history?.Turn(by, Text) is not { } text) return false;
        _list.Close();
        text = Clean(text);
        Editor.Replace(text, text.Length, joins: true);
        return true;
    }

    /// <summary>Ctrl+R shows the older answers that fit to the typed text. Once more goes to the next one.</summary>
    private bool Search()
    {
        if (IsSearching)
        {
            if (!_list.IsEmpty) Walk(_list.Move(1, around: true));
            return true;
        }

        if (_history?.Newest() is not { Count: > 0 } old) return false;
        _history.Leave();
        (_before, _old) = (Text, old);
        FindSuggestions(all: true);
        return true;
    }

    private bool EndSearch(bool takes)
    {
        if (!IsSearching) return false;
        if (!takes) Editor.Replace(_before, _before.Length, joins: true);
        else if (!_list.IsWalking && !_list.IsEmpty) Walk(_list.Move(1));
        _old = null;
        _list.Close();
        return true;
    }

    private void ForgetHistory()
    {
        _history?.Leave();
        _old = null;
    }

    private protected override void Finished(TResult answer)
    {
        string text = TextOf(answer);
        if (Keeps(text)) _history?.Add(text);
    }

    /// <summary>False for an answer that must not be found later, for example one with a password in it.</summary>
    private protected virtual bool Keeps(string text) => true;
}
