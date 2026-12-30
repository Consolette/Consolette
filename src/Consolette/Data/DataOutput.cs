using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The output of a command with <c>--json</c>. Every table, list and tree goes to the result as one JSON document. Everything else is for people and
/// goes to the messages, so another program can read the result as it is.
/// </summary>
internal sealed class DataOutput(UiOutput result, UiOutput messages) : UiOutput
{
    /// <summary>Gives a command and those below it the option <c>--json</c>. The runner knows nothing of it, so a program without it carries nothing of it.</summary>
    public static void Offer(CommandDefinition command)
    {
        var wants = new Parameter<bool>(ParameterKind.Flag, "json", string.Empty) { HasFallback = true, Says = () => Said("Write the data as JSON") };
        command.Add(wants);
        command.Around = async (line, errors, work) =>
        {
            string? word = line.Given.TryGetValue(wants, out List<string?>? words) ? words[^1] : wants.Environment is { } name ? Environment.GetEnvironmentVariable(name) : null;
            if (string.IsNullOrEmpty(word) || wants.Read([word]) is not true) return await work().ConfigureAwait(false);
            int code = 0;
            await UI.WithData(errors, async () => code = await work().ConfigureAwait(false)).ConfigureAwait(false);
            return code;
        };
    }

    public UiOutput Result => result;

    internal override UiOutput ForPeople => result.IsInteractive ? result : messages;

    // ------------------------------------------------------------------ data

    internal override bool TakesData(UiComponent component) => In(component).Count > 0;

    /// <summary>All data in a component. A part of other data is not looked at.</summary>
    public static List<UiComponent> In(UiComponent component)
    {
        var all = new List<UiComponent>();
        Look(component);
        return all;

        void Look(UiComponent one)
        {
            if (one.HasData) all.Add(one);
            else foreach (UiComponent part in one.Nested) Look(part);
        }
    }

    internal override int Print(UiComponent component, bool wide = false)
    {
        if (component.HasData) return Write(component);
        if (!TakesData(component)) return messages.Print(component, wide);
        int rows = 0;
        foreach (UiComponent part in component.Nested)
        {
            if (part.AsText is not { IsEmpty: true }) rows += Print(part, wide);
        }

        return rows;
    }

    private int Write(UiComponent component)
    {
        var data = new DataWriter();
        component.WriteData(data);
        string json = data.ToString();
        if (result.IsInteractive && JsonView.From(json) is { HasData: true } view) return result.Print(view); // a person looks at it
        result.WriteText((result.HasSigns ? json : DataWriter.InAscii(json)) + Environment.NewLine);
        return json.AsSpan().Count('\n') + 1;
    }

    // ------------------------------------------------------------------ messages

    public override bool IsInteractive => false;

    public override ColorMode Colors => messages.Colors;

    public override (int Width, int Height) Size => messages.Size;

    public override TimeProvider Clock => messages.Clock;

    internal override string? Copied { get => messages.Copied; set => messages.Copied = value; }

    internal override bool CanCopy => messages.CanCopy;

    internal override void WriteText(string text) => messages.WriteText(text);

    internal override void WriteBytes(ReadOnlySpan<byte> bytes) => messages.WriteBytes(bytes);

    internal override void WriteFrame(ScreenBuffer frame, string before = "", byte[]? after = null) => messages.WriteFrame(frame, before, after);
}
