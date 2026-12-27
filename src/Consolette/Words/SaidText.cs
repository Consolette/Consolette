using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace Consolette;

/// <summary>
/// Collects <c>$"Please type {least} or more"</c>. In English this is a normal text. With another language the parts become
/// the key "Please type {0} or more", and the values go into its translation.
/// </summary>
[InterpolatedStringHandler]
internal ref struct SaidText
{
    private readonly Phrases? _words;
    private readonly StringBuilder? _key;
    private readonly SaidValue[] _values = [];
    private DefaultInterpolatedStringHandler _text;
    private int _count;

    public SaidText(int literalLength, int formattedCount)
    {
        _words = Phrases.Now;
        if (_words is null)
        {
            _text = new DefaultInterpolatedStringHandler(literalLength, formattedCount, UI.Culture);
            return;
        }

        _key = new StringBuilder(literalLength + formattedCount * 3);
        _values = new SaidValue[formattedCount];
    }

    public void AppendLiteral(string text)
    {
        if (_key is null) _text.AppendLiteral(text);
        else _key.Append(text);
    }

    public void AppendFormatted(string? text)
    {
        if (_key is null) _text.AppendFormatted(text);
        else Keep(new SaidValue(text ?? string.Empty, null));
    }

    /// <summary>A method of its own, so that English calls exactly what the compiler calls for a normal text.</summary>
    public void AppendFormatted<T>(T value)
    {
        if (_key is null) _text.AppendFormatted(value);
        else Keep(value, null);
    }

    public void AppendFormatted<T>(T value, string? format)
    {
        if (_key is null) _text.AppendFormatted(value, format);
        else Keep(value, format);
    }

    private void Keep<T>(T value, string? format) =>
        Keep(new SaidValue(value is IFormattable number ? number.ToString(format, UI.Culture) : value?.ToString() ?? string.Empty, value switch { int whole => whole, long whole => whole, _ => null }));

    private void Keep(SaidValue value)
    {
        _key!.Append('{').Append(CultureInfo.InvariantCulture, $"{_count}").Append('}');
        _values[_count++] = value;
    }

    public string ToText()
    {
        if (_key is null) return _text.ToStringAndClear();
        string key = _key.ToString();
        return _words!.Fill(_words.Find(key) ?? key, _values);
    }
}

/// <summary>A value in a text, and its number when it counts something.</summary>
internal readonly record struct SaidValue(string Text, long? Number)
{
    /// <summary>The number behind a text such as "1,204", which is already written.</summary>
    public long Amount => Number ?? Digits(Text);

    private static long Digits(string text)
    {
        long number = 0;
        foreach (char c in text)
        {
            if (char.IsAsciiDigit(c)) number = Math.Min(number, long.MaxValue / 100) * 10 + (c - '0');
        }

        return number;
    }
}
