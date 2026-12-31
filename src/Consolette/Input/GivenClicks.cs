namespace Consolette;

/// <summary>
/// The clicks that a window has given to a program with a loop of its own. The program looks at characters: for "q", or it puts everything into a text that
/// is no sign of control. So it gets a key with such a sign, one that nobody can type. It uses the key before it asks for the next one, so the window has to
/// know only the last ones.
/// </summary>
internal sealed class GivenClicks
{
    private const ConsoleKey Sign = (ConsoleKey)255; // no keyboard has it, and it is none of MouseReport
    private const char First = '\u0080';
    private const int Places = 32; // so many signs of control stand there

    private readonly MouseReport?[] _last = new MouseReport?[Places];
    private int _next;

    /// <summary>The key for the program.</summary>
    public ConsoleKeyInfo KeyOf(MouseReport report)
    {
        int place = _next;
        _next = (place + 1) % Places;
        _last[place] = report;
        return new ConsoleKeyInfo((char)(First + place), Sign, false, false, false);
    }

    /// <summary>What this key says, or null when it is none of these.</summary>
    public MouseReport? Of(ConsoleKeyInfo key) => key is { Key: Sign, KeyChar: >= First and < (char)(First + Places) } ? _last[key.KeyChar - First] : null;
}
