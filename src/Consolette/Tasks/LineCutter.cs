using System.Text;
using System.Text.Unicode;
using Consolette.Rendering;

namespace Consolette;

/// <summary>Makes lines of the bytes that a program writes, however they were cut on the way. "\n", "\r" and both together end one.</summary>
/// <param name="encoding">How the letters are written. Null when nobody says it, as on Windows.</param>
/// <param name="line">Gets every line without its end.</param>
internal sealed class LineCutter(Encoding? encoding, Action<string> line)
{
    private readonly StringBuilder _line = new();
    private Decoder? _decoder;
    private char[] _letters = [];
    private bool _returned; // the last one was "\r", so a "\n" belongs to it
    private bool _hasSaid;

    /// <summary>Hands on every line that has an end now.</summary>
    public void Add(ReadOnlySpan<byte> bytes) => Add(bytes, isEnd: false);

    /// <summary>Hands on the rest. The last line of a program has often no end.</summary>
    public void End()
    {
        Add([], isEnd: true);
        if (_line.Length > 0) Say();
    }

    private void Add(ReadOnlySpan<byte> bytes, bool isEnd)
    {
        _decoder ??= Begin(bytes).GetDecoder();
        int most = _decoder.GetCharCount(bytes, isEnd);
        if (_letters.Length < most) _letters = new char[most];
        ReadOnlySpan<char> text = _letters.AsSpan(0, _decoder.GetChars(bytes, _letters, isEnd));
        while (!text.IsEmpty)
        {
            bool belongs = _returned && text[0] == '\n';
            _returned = false;
            if (belongs)
            {
                text = text[1..];
                continue;
            }

            int end = text.IndexOfAny('\r', '\n');
            _line.Append(end < 0 ? text : text[..end]);
            if (end < 0) return;
            _returned = text[end] == '\r';
            text = text[(end + 1)..];
            Say();
        }
    }

    /// <summary>What the first bytes say about the letters. When nobody says it every byte is one sign at first, see <see cref="Letters"/>.</summary>
    private Encoding Begin(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith(Encoding.Unicode.Preamble)) encoding = Encoding.Unicode;
        else if (bytes.StartsWith(Encoding.BigEndianUnicode.Preamble)) encoding = Encoding.BigEndianUnicode;
        return encoding ?? Encoding.Latin1;
    }

    private void Say()
    {
        string text = _line.ToString();
        _line.Clear();
        if (encoding is null) text = Letters(text);
        if (!_hasSaid) text = text.TrimStart('\uFEFF'); // it says which letters come, and is none itself
        _hasSaid = true;
        line(text);
    }

    /// <summary>
    /// The line of a program on Windows. Many programs write UTF-8 there, others the character set of an old console, and one that starts others mixes
    /// both. Nobody says which it is, but a line that is no UTF-8 is not wrong by chance.
    /// </summary>
    private static string Letters(string line)
    {
        if (Ascii.IsValid(line)) return line;
        byte[] bytes = Encoding.Latin1.GetBytes(line);
        return Utf8.IsValid(bytes) ? Encoding.UTF8.GetString(bytes) : WindowsTerminal.OldLetters(bytes);
    }
}
