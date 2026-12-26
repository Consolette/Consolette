namespace Consolette;

// Things that lie on top of a picture.
public static partial class UI
{
    /// <summary>
    /// Asks with two buttons and returns true for the first one: <c>if (UI.Dialog("Delete 3 files?", "They cannot be restored.")) …</c>
    /// In a full screen it lies on the picture and gives it back. Esc is the second button. With <see cref="Tone.Error"/> it looks
    /// dangerous, and Enter presses the second button. More buttons, and forms: <see cref="Consolette.Dialog"/>.
    /// </summary>
    public static bool Dialog(StyledLine title, UiComponent? content = null, StyledLine? yes = null, StyledLine? no = null, Tone tone = Tone.Accent)
    {
        Dialog dialog = new Dialog(title).Button(yes ??= Said("Yes"), tone).Button(no ?? Said("No"));
        if (content is not null) dialog.Show(content);
        return dialog.Ask() == yes.PlainText;
    }

    /// <summary>
    /// Shows commands in a list to search and runs the one that the user chooses:
    /// <c>UI.Palette(p => p.Add("Open file", "o", Open).Add("Quit", "q", Quit))</c>. Returns false after Esc. A program with a main loop
    /// keeps one <see cref="Consolette.Palette"/> and gives it the keys.
    /// </summary>
    public static bool Palette(Action<Palette> commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
        var palette = new Palette();
        commands(palette);
        return palette.Run();
    }

    /// <summary>
    /// Runs a guided setup whose questions, texts and work hang on one line:
    /// <c>UI.Guide("Create a project", g => { var name = g.Ask("Name"); … g.End("Ready"); })</c>. Returns false when the user pressed Esc or Ctrl+C.
    /// </summary>
    public static bool Guide(StyledLine title, Action<Guide> work, GuideStyle? style = null) => Styled(title, style).Run(work);

    /// <summary>Runs a guided setup with work that waits. Await the result.</summary>
    public static Task<bool> Guide(StyledLine title, Func<Guide, Task> work, GuideStyle? style = null) => Styled(title, style).Run(work);

    private static Guide Styled(StyledLine title, GuideStyle? style) => style is null ? new Guide(title) : new Guide(title).Style(style);

    /// <summary>What all short messages have in common: <c>UI.Toasts.Style = ToastStyles.Pill</c>.</summary>
    public static ToastSettings Toasts { get; } = new();

    /// <summary>
    /// Shows a short message in a corner of the picture: <c>UI.Toast("Saved")</c>. It goes by itself after some seconds. Without a full
    /// screen and without a moving picture it is one normal line.
    /// </summary>
    public static void Toast(StyledLine message, Tone tone = Tone.Success) => Toast(new Toast(message, tone));

    /// <summary>Shows a message with your own look, place or time, or with any component in it.</summary>
    public static void Toast(Toast toast)
    {
        ArgumentNullException.ThrowIfNull(toast);
        UiOutput output = Output;
        if (UiScreen.Of(output) is { } screen) screen.Toast(toast);
        else if (output.Stage?.Show(toast) != true) output.Print(toast.AsLine());
    }
}
