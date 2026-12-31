using System.Globalization;

namespace Consolette;

// How values look, everywhere at once.
public static partial class UI
{
    private static CultureInfo _culture = CultureInfo.InvariantCulture;

    /// <summary>
    /// The way numbers and dates are written: <c>UI.Culture = CultureInfo.CurrentCulture</c> for 1.234,50 and 31.03.2027.
    /// Without it they look the same on every computer: 1,234.50 and 2027-03-31. JSON and code never change.
    /// </summary>
    public static CultureInfo Culture
    {
        get => Visitor.Now?.Culture ?? _culture;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (Visitor.Now is { } person) person.Culture = value;
            else _culture = value;
        }
    }

    /// <summary>
    /// Any value as text, the way it stands in a sentence or a table: <c>UI.Text(file.Length, "bytes")</c>. The format is one of
    /// .NET such as "0.00", or "bytes", "duration", "short" (12.4k), "money" and "money €". They work in
    /// <c>UI.Say($"{size:bytes}")</c> and in <c>.Format("bytes")</c> of columns and charts too.
    /// </summary>
    public static string Text(object? value, string? format = null) => RowKit.Text(value, format);

    /// <summary>Your own names for tags: <c>UI.Tags.Add("price", Tone.Success); UI.Say($"Only &lt;price&gt;{price}&lt;/&gt;")</c>.</summary>
    public static TagNames Tags { get; } = new();
}
