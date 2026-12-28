using System.Numerics;

namespace Consolette;

/// <summary>Finds the question that fits the type of a property. All types stand here by name, so it works in trimmed and in AOT programs.</summary>
internal static class PropertyQuestion
{
    /// <summary>The question, or null for a type that nobody can type.</summary>
    public static IFormInput? For(PropertyFacts facts)
    {
        Type type = facts.Type;
        bool canBeNull = facts.MayBeEmpty && type.IsValueType;
        if (type == typeof(string)) return facts.IsSecret ? Password(facts) : facts.IsLong ? Long(facts) : Text(facts);
        if (EnumChoices.IsFlags(type) && UI.Values.Find(type) is not { HasChoices: true }) return Flags(facts);
        if (ChoicesOf(type) is { Count: > 0 } choices) return List(facts, canBeNull ? [null, .. choices] : choices);
        if (type == typeof(bool)) return canBeNull ? List(facts, [null, true, false]) : YesNo(facts);
        if (Number(facts) is { } number) return number;
        if (!canBeNull)
        {
            if (type == typeof(DateOnly)) return Day(facts);
            if (type == typeof(TimeOnly)) return Time(facts);
            if (type == typeof(DateTime)) return Started<DateTimePicker, DateTime>(facts, new DateTimePicker(facts.Label));
            if (type == typeof(UiColor)) return Started<ColorPicker, UiColor>(facts, new ColorPicker(facts.Label));
        }

        return ValueText.Knows(type) ? facts.On(new PropertyBox(facts)) : ValuesBox.For(facts);
    }

    public static TextBox Text(PropertyFacts facts)
    {
        TextBox box = facts.On(new TextBox(facts.Label)).Placeholder(facts.Example).StartWith(facts.Start as string ?? string.Empty);
        return facts.Missing is { } message ? box.Required(message) : box;
    }

    /// <summary>The old password is never shown, but Enter keeps it.</summary>
    public static PasswordBox Password(PropertyFacts facts)
    {
        PasswordBox box = facts.On(new PasswordBox(facts.Label));
        if (facts.Start is string { Length: > 0 } old) box.Default(old);
        return facts.Missing is { } message ? box.Required(message) : box;
    }

    public static NumberBox<TValue> Number<TValue>(PropertyFacts facts) where TValue : struct, INumber<TValue>
    {
        NumberBox<TValue> box = facts.On(new NumberBox<TValue>(facts.Label)).Placeholder(facts.Example);
        box.MayBeEmpty = facts.MayBeEmpty;
        if (facts.Range is var (smallest, largest)) box.Range(Of(smallest), Of(largest));
        if (facts.Start is TValue start)
        {
            box.StartWith(NumberText.WriteForField(start));
            if (!facts.MayBeEmpty) box.Default(start);
        }

        return box;

        static TValue Of(object limit) => limit is int whole ? TValue.CreateSaturating(whole) : TValue.CreateSaturating((double)limit);
    }

    public static Confirm YesNo(PropertyFacts facts) => Started<Confirm, bool>(facts, new Confirm(facts.Label));

    public static DatePicker Day(PropertyFacts facts) => Started<DatePicker, DateOnly>(facts, new DatePicker(facts.Label));

    public static TimePicker Time(PropertyFacts facts) => Started<TimePicker, TimeOnly>(facts, new TimePicker(facts.Label));

    /// <summary>A question that shows the value of the property at the start.</summary>
    public static TPrompt Started<TPrompt, TValue>(PropertyFacts facts, Prompt<TPrompt, TValue> question) where TPrompt : Prompt<TPrompt, TValue>
    {
        if (facts.Start is TValue start) question.Default(start);
        return facts.On(question);
    }

    private static TextArea Long(PropertyFacts facts)
    {
        TextArea area = facts.On(new TextArea(facts.Label)).StartWith(facts.Start as string ?? string.Empty);
        return facts.Missing is { } message ? area.Required(message) : area;
    }

    private static Select<object?> List(PropertyFacts facts, IReadOnlyList<object?> choices)
    {
        // A value that is not in the list is one more item, so Enter keeps it.
        if (facts.Start is Enum value && !choices.Contains(value)) choices = [value, .. choices];
        Select<object?> list = facts.On(new Select<object?>(facts.Label)).Items(choices, one => one is null ? Said("(none)") : Answers.Text(one));
        return facts.Start is { } start ? list.Default(start) : list;
    }

    /// <summary>An enum with <c>[Flags]</c>: some of them together are the value.</summary>
    private static MultiSelect<object?> Flags(PropertyFacts facts)
    {
        object? start = facts.Start;
        bool mayBeNull = facts.MayBeEmpty && start is null;
        facts.Become = chosen => chosen is IReadOnlyList<object?> { Count: var count } flags ? count == 0 && mayBeNull ? null : EnumChoices.Together(facts.Type, flags) : chosen;
        MultiSelect<object?> list = facts.On(new MultiSelect<object?>(facts.Label)).Items(EnumChoices.Flags(facts.Type, start), Answers.Text);
        return start is null ? list : list.Preselect(flag => EnumChoices.IsIn(flag!, start));
    }

    private static List<object?>? ChoicesOf(Type type)
    {
        if (UI.Values.Find(type) is { HasChoices: true } own) return [.. own.Choices()];
        return type.IsEnum ? [.. EnumChoices.Named(type)] : null;
    }

    private static IFormInput? Number(PropertyFacts facts)
    {
        Type type = facts.Type;
        return type == typeof(int) ? Number<int>(facts)
            : type == typeof(long) ? Number<long>(facts)
            : type == typeof(decimal) ? Number<decimal>(facts)
            : type == typeof(double) ? Number<double>(facts)
            : type == typeof(float) ? Number<float>(facts)
            : type == typeof(short) ? Number<short>(facts)
            : type == typeof(byte) ? Number<byte>(facts)
            : type == typeof(uint) ? Number<uint>(facts)
            : type == typeof(ulong) ? Number<ulong>(facts)
            : type == typeof(ushort) ? Number<ushort>(facts)
            : type == typeof(sbyte) ? Number<sbyte>(facts)
            : null;
    }
}
