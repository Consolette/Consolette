using Consolette.Rendering;

namespace Consolette;

// "Type prod to say yes": one key is not enough.
public sealed partial class Confirm
{
    private string? _word;
    private LineEditor? _typed;

    /// <summary>
    /// The user has to type this text to say yes, for something that cannot be undone: <c>new Confirm("Delete the database?").MustType("prod")</c>.
    /// Enter alone says no. The question looks like <see cref="ConfirmStyles.Danger"/> when it has no look of its own. A pipe has to give the
    /// same text, so <c>yes | tool</c> deletes nothing.
    /// </summary>
    public Confirm MustType(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        (_word, _typed) = (text.Trim(), new LineEditor());
        return this;
    }

    private static readonly ConfirmStyle SimpleDanger = ConfirmStyles.Ascii with { YesTone = Tone.Error, Careful = true };

    private static ConfirmStyle WordLook => UI.Prompts.Style.Ascii || UI.Prompts.ConfirmStyle.Ascii ? SimpleDanger : ConfirmStyles.Danger;

    private bool IsTyped => string.Equals(_typed!.Text.Trim(), _word, StringComparison.Ordinal);

    private protected override string Aside => _word is null ? string.Empty : Said($"type {_word} to say yes");

    private bool TryReadWord(out bool answer, out string problem)
    {
        answer = IsTyped;
        problem = answer || string.IsNullOrWhiteSpace(_typed!.Text) ? string.Empty : Said($"Type {_word} to say yes, or nothing to say no.");
        return problem.Length == 0;
    }

    private string? ReadWord(string line)
    {
        _typed!.Set(Answers.YesOrNo(line) == false && line != _word ? string.Empty : line);
        return null;
    }

    private PromptParts WordParts(UiTheme theme, bool active)
    {
        UiStyle letters = IsTyped ? Color(true, theme).Bold() : theme.TextStyle;
        string example = InForm && _typed!.Text.Length == 0 ? Aside : string.Empty; // the form shows the label itself, so the text to type stands in the field
        return With(theme, typed: true, field: room => _typed!.Show(room, active, letters, theme.MutedStyle, theme.TextStyle.Reverse(true), example),
            keys: room => PromptLook.Keys(room, string.Empty, theme, ("Enter", IsTyped ? "yes" : "no"), ("Esc", "cancel")));
    }
}
