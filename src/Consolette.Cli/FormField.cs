using System.Globalization;

namespace Consolette.Cli;

/// <summary>
/// One field of a form, written as one word: <c>name</c>, <c>port:number=8080</c>, <c>env=dev,staging</c> or <c>docker=on</c>.
/// Without a kind several values are a list, and on or off is a switch.
/// </summary>
internal sealed record FormField(string Name, string Kind, string Value)
{
    public static string[] Kinds { get; } = ["text", "password", "number", "toggle", "list", "many", "date", "time", "color", "slide", "rate", "long"];

    public static FormField Read(string word)
    {
        int end = word.IndexOf('=');
        string head = end < 0 ? word : word[..end], value = end < 0 ? "" : word[(end + 1)..];
        int mark = head.IndexOf(':');
        string name = mark < 0 ? head : head[..mark], kind = mark < 0 ? KindOf(value) : head[(mark + 1)..];
        if (name.Trim().Length == 0) throw new UiAppException($"\"{word}\" needs a name: name, or port:number=8080.", 2);
        if (!Kinds.Contains(kind)) throw UiAppException.Unknown("kind of field", kind, Kinds);
        if (kind is "list" or "many" && value.Length == 0) throw new UiAppException($"\"{word}\" needs the items: {name}:{kind}=a,b,c", 2);
        return new FormField(name, kind, value);
    }

    private static string KindOf(string value) => value.AsSpan().ContainsAny(',', '\n') ? "list" : ValueCommands.IsOn(value) is null || value is "1" or "0" ? "text" : "toggle";

    /// <summary>"first_name" is shown as "First name".</summary>
    private string Label => char.ToUpperInvariant(Name[0]) + Name[1..].Replace('_', ' ');

    /// <summary>Puts the question into the form.</summary>
    public void AddTo(Form form, string? label, bool required, Func<string, string?>? check)
    {
        if (check is not null && Kind is not ("text" or "password" or "long")) throw new UiAppException($"--match is for a text, and \"{Name}\" is a {Kind}.", 2);
        StyledLine text = label ?? Label;
        switch (Kind)
        {
            case "password":
                form.Password(Name, text, box =>
                {
                    Set(required, () => box.Required());
                    Set(check is not null, () => box.Validate(check!));
                });
                break;
            case "number": form.Question(Name, Value.Length > 0 ? new NumberBox<decimal>(text).Default(Number(Value)) : new NumberBox<decimal>(text)); break;
            case "toggle": form.Toggle(Name, text, Value.Length > 0 && (ValueCommands.IsOn(Value) ?? throw Wrong("on or off"))); break;
            case "list": form.Select(Name, text, Items); break;
            case "many": form.SelectMany(Name, text, Items, more: list => Set(required, () => list.Min(1))); break;
            case "date": form.Date(Name, text, box => Set(Value.Length > 0, () => box.Default(Read(Days.Read, "2026-12-24, today or +7")))); break;
            case "time": form.Time(Name, text, box => Set(Value.Length > 0, () => box.Default(Read(value => TimeOnly.Parse(value, CultureInfo.InvariantCulture), "08:30")))); break;
            case "color": form.Color(Name, text, box => Set(Value.Length > 0, () => box.Default(Read(UiColor.Parse, "teal or #ff8800")))); break;
            case "slide": form.Slider(Name, text, more: box => Set(Value.Length > 0, () => Range(box))); break;
            case "rate": form.Rating(Name, text, box => Set(Value.Length > 0, () => box.Default((int)Number(Value)))); break;
            case "long":
                TextArea area = new TextArea(text).StartWith(Value);
                Set(required, () => area.Required());
                Set(check is not null, () => area.Validate(check!));
                form.Question(Name, area);
                break;
            default:
                form.Text(Name, text, box =>
                {
                    Set(required, () => box.Required());
                    Set(Value.Length > 0, () => box.Default(Value));
                    Set(check is not null, () => box.Validate(check!));
                });
                break;
        }

        static void Set(bool given, Action set)
        {
            if (given) set();
        }
    }

    // The output of a command has one item in each line, words have a comma between them.
    private string[] Items => Value.Split(Value.Contains('\n') ? '\n' : ',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    // "40" is the value at the beginning, "0..10" the two ends, and "0..10,5" both.
    private void Range(Slider slider)
    {
        string[] parts = Value.Split(',');
        string[] ends = parts[0].Split("..");
        if (ends.Length == 2) slider.Range((int)Number(ends[0]), (int)Number(ends[1]));
        if (ends.Length != 2 || parts.Length > 1) slider.Default((int)Number(parts[^1]));
    }

    private decimal Number(string text) => decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal number) ? number : throw Wrong("a number");

    private T Read<T>(Func<string, T> read, string wanted)
    {
        try
        {
            return read(Value);
        }
        catch (Exception e) when (e is FormatException or ArgumentException)
        {
            throw Wrong(wanted);
        }
    }

    private UiAppException Wrong(string wanted) => new($"{Name}:{Kind} needs {wanted}, not \"{Value}\".", 2);
}
