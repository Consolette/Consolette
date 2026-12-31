namespace Consolette;

// Keys while the work runs.
public sealed partial class Progress
{
    private readonly record struct KeyAction(string Key, string Text, Action Act);

    private volatile KeyAction[] _actions = [];
    private KeyWatch? _watch;

    internal bool TakesKeys => _actions.Length > 0 && !_ended;

    /// <summary>
    /// Does something when the user presses a key: <c>p.On("p", "pause", () => task.Pause()).On("Esc", "stop", stop.Cancel)</c>. A quiet
    /// line below the bars shows the keys. In a pipe there are none.
    /// </summary>
    public Progress On(string key, StyledLine text, Action action)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        ArgumentNullException.ThrowIfNull(action);
        lock (_lock)
        {
            _actions = [.. _actions.Where(known => known.Key != key), new KeyAction(key, text.Plain(), action)];
            if (_part is not null && !_ended && _stage!.HasKeys) _watch ??= new KeyWatch(() => _stage.WantsKeys, _stage.Look, _stage.Press, _stage.Keys);
        }

        return this;
    }

    /// <summary>Does something that takes time when the user presses a key. The next key waits for its end.</summary>
    public Progress On(string key, StyledLine text, Func<Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return On(key, text, () => action().GetAwaiter().GetResult());
    }

    private void StopKeys()
    {
        KeyWatch? watch;
        lock (_lock) watch = _watch;
        watch?.Dispose();
    }

    private void Press(ConsoleKeyInfo key)
    {
        if (!TakesKeys) return;
        foreach (KeyAction action in _actions)
        {
            if (!KeyText.Matches(action.Key, key)) continue;
            try
            {
                PromptLoop.OneStepBack(action.Act);
            }
            catch (Exception error)
            {
                // Nobody waits for this work, so its error is said and the other work goes on.
                Say(UI.Line().Error($"{action.Text}: {error.Message}"));
            }

            return;
        }
    }

    private Row KeysRow(int width)
    {
        if (IsStill || _actions.Length == 0) return [];
        return KeyHelp.From(_actions, action => action.Key, action => action.Text).RowsFor(width) is [var row, ..] ? row : [];
    }
}
