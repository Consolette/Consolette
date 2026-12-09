using Consolette.Rendering;

namespace Consolette;

// The questions: UI.Ask, UI.Select, UI.Confirm.
public static partial class UI
{
    /// <summary>
    /// Asks for a text and returns it (empty when the user only pressed Enter). Throws
    /// <see cref="InvalidOperationException"/> when nobody can answer because the input is a pipe.
    /// </summary>
    public static string Ask(string prompt, string? placeholder = null,
        int? maxLength = null, Func<string, (bool IsValid, string Error)>? validator = null) =>
        Question(prompt, placeholder, maxLength, validator).Ask();

    /// <summary>Asks for a text without blocking the thread.</summary>
    public static Task<string> AskAsync(string prompt, string? placeholder = null,
        int? maxLength = null, Func<string, (bool IsValid, string Error)>? validator = null,
        CancellationToken cancellationToken = default)
    {
        TextBox box = Question(prompt, placeholder, maxLength, validator);
        return Task.Run(() => box.Ask(cancellationToken), cancellationToken);
    }

    private static TextBox Question(string prompt, string? placeholder, int? maxLength, Func<string, (bool IsValid, string Error)>? validator)
    {
        TextBox box = new TextBox(CreateInteractiveReader())
            .WithPlaceholder(placeholder ?? string.Empty)
            .WithMaxLength(maxLength ?? int.MaxValue)
            .WithLabel(prompt).WithLabelStyle(Theme.TextStyle);
        return validator is null ? box : box.WithValidator(validator);
    }

    /// <summary>Lets the user choose one item with the arrow keys. Esc returns null.</summary>
    public static T? Select<T>(string prompt, IEnumerable<T> items, Func<T, string>? labelSelector = null,
        CancellationToken cancellationToken = default)
        where T : class
    {
        IInputReader reader = CreateInteractiveReader();
        var select = new Select<T>(reader)
            .WithLabel(prompt)
            .AddItems(items);
        if (labelSelector is not null) select.WithItemSelector(labelSelector);
        return RunSelect(reader, select, cancellationToken);
    }

    /// <summary>Lets the user choose one item without blocking the thread.</summary>
    public static Task<T?> SelectAsync<T>(string prompt, IEnumerable<T> items, Func<T, string>? labelSelector = null,
        CancellationToken cancellationToken = default)
        where T : class
        => Task.Run(() => Select(prompt, items, labelSelector, cancellationToken), cancellationToken);

    private static T? RunSelect<T>(IInputReader reader, Select<T> select, CancellationToken cancellationToken)
        where T : class
    {
        var region = new PromptRegion();
        select.Focus();
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            int width = PromptRegion.WindowWidth();
            var buffer = ScreenBuffer.Create(width, select.Rows(width));
            select.Render(buffer, 0, 0, width);
            region.Print(buffer);

            if (!region.WaitForKey(reader, cancellationToken)) continue; // window resized
            if (!reader.TryReadKey(out ConsoleKeyInfo key, cancellationToken))
            {
                throw new OperationCanceledException(cancellationToken);
            }

            if (key.Key == ConsoleKey.Enter)
            {
                break;
            }

            if (key.Key == ConsoleKey.Escape || (key.Key == ConsoleKey.C && key.Modifiers.HasFlag(ConsoleModifiers.Control)))
            {
                select.Blur();
                return null;
            }

            select.HandleKey(key);
        }

        select.Blur();
        int finalWidth = PromptRegion.WindowWidth();
        var final = ScreenBuffer.Create(finalWidth, select.Rows(finalWidth));
        select.Render(final, 0, 0, finalWidth);
        region.Print(final);
        Output.WriteLine();
        return select.SelectedItem;
    }

    /// <summary>Asks a yes/no question. Enter takes the default.</summary>
    public static bool Confirm(string prompt, bool defaultToYes = false)
    {
        IInputReader reader = CreateInteractiveReader();
        var confirm = new Confirm(reader).WithPrompt(prompt).WithDefaultToYes(defaultToYes);
        var region = new PromptRegion();
        while (true)
        {
            (_, int height) = confirm.Measure(PromptRegion.WindowWidth());
            var frame = ScreenBuffer.Create(PromptRegion.WindowWidth(), Math.Max(1, height));
            confirm.RenderComponent(frame, 0, 0, frame.Width, frame.Height);
            region.Print(frame);
            if (!region.WaitForKey(reader, CancellationToken.None)) continue;
            if (!reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None)) throw new OperationCanceledException();
            confirm.HandleKey(key);
            if (confirm.Result is { } answer)
            {
                Output.WriteLine();
                return answer;
            }
        }
    }

    /// <summary>Asks a yes/no question without blocking the thread.</summary>
    public static Task<bool> ConfirmAsync(string prompt, bool defaultToYes = false,
        CancellationToken cancellationToken = default) =>
        Task.Run(() => Confirm(prompt, defaultToYes), cancellationToken);

    internal static IInputReader CreateInteractiveReader()
    {
        if (Keys.Value is { } keys) return keys; // UI.Test
        if (!TerminalDetection.IsInputInteractive())
        {
            throw new InvalidOperationException(
                "Cannot read a prompt: standard input is redirected. " +
                "Run the application in an interactive terminal.");
        }

        return new ConsoleInputReader();
    }
}
