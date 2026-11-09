using System.Runtime.CompilerServices;
using System.Text;
using Consolette.Input;
using Consolette.Progress;
using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette;

/// <summary>
/// The simple API: one-liners for the most common tasks. Everything here is a
/// thin wrapper over the full control types; when you need more control, use
/// those directly. The facade handles the boring parts (terminal detection,
/// plain-text fallback when output is redirected, throwing when prompts are
/// impossible because input is redirected).
/// </summary>
public static class UI
{
    // ------------------------------------------------------------------ output

    /// <summary>Writes a line of plain (unstyled) text.</summary>
    public static void Write(string text) => WriteAnsi(text, null);

    /// <summary>Writes a line with the given style.</summary>
    public static void Write(string text, UiStyle style) => WriteAnsi(text, style);

    /// <summary>Writes a success message: green check mark + text.</summary>
    public static void Ok(string message)
    {
        UiTheme t = ThemeManager.Current;
        WriteAnsi($"{t.Glyphs.CheckBoxChecked} {message}", t.SuccessStyle);
    }

    /// <summary>Writes an error message: red X + text.</summary>
    public static void Error(string message)
    {
        UiTheme t = ThemeManager.Current;
        WriteAnsi($"✗ {message}", t.ErrorStyle);
    }

    /// <summary>Writes a warning message: yellow ! + text.</summary>
    public static void Warn(string message)
    {
        UiTheme t = ThemeManager.Current;
        WriteAnsi($"! {message}", t.WarningStyle);
    }

    /// <summary>Writes a heading: bold accent text.</summary>
    public static void Heading(string text) => WriteAnsi(text, ThemeManager.Current.HeadingStyle);

    /// <summary>Writes a dimmed, secondary line.</summary>
    public static void Muted(string text) => WriteAnsi(text, ThemeManager.Current.MutedStyle);

    private static void WriteAnsi(string text, UiStyle? style)
    {
        if (!TerminalDetection.IsOutputInteractive())
        {
            Console.Out.WriteLine(text);
            return;
        }

        ColorMode mode = TerminalDetection.DetectColorMode(true);
        using var output = new StreamTerminalOutput(Console.OpenStandardOutput());
        if (style is { } s && !s.IsEmpty)
        {
            StyleSequence seq = StyleSequence.For(s, mode);
            output.Write(seq.Utf8);
        }

        output.Write(Encoding.UTF8.GetBytes(text));
        if (style is { } s2 && !s2.IsEmpty)
        {
            output.Write(StyleSequence.Reset.Utf8);
        }

        output.Write("\n"u8);
        output.Flush();
    }

    // ------------------------------------------------------------------ table

    /// <summary>
    /// Renders a table and prints it. Returns the number of rows used.
    /// With redirected output this prints plain text; in a terminal it prints
    /// styled text with the library's default visual language.
    /// </summary>
    public static int Table(string[] headers, IEnumerable<string[]> rows)
    {
        ArgumentNullException.ThrowIfNull(headers);
        ArgumentNullException.ThrowIfNull(rows);

        var table = new Table(headers);
        foreach (string[] row in rows)
        {
            table.AddRow(row);
        }

        return RenderTable(table);
    }

    /// <summary>Renders an already-built table and prints it. Returns the number of rows used.</summary>
    public static int Table(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        return RenderTable(table);
    }

    private static int RenderTable(Table table)
    {
        (int width, int height) = TerminalDetection.GetSize();
        var buffer = ScreenBuffer.Create(Math.Max(width, 40), Math.Max(height, 10));
        int used = table.Render(buffer);

        if (used == 0)
        {
            return 0;
        }

        ColorMode mode = TerminalDetection.DetectColorMode(TerminalDetection.IsOutputInteractive());
        if (mode == ColorMode.None)
        {
            PrintPlainRows(buffer, used);
        }
        else
        {
            PrintAnsiRows(buffer, used, mode);
        }

        return used;
    }

    private static void PrintPlainRows(ScreenBuffer buffer, int rows)
    {
        for (int row = 0; row < rows; row++)
        {
            var sb = new StringBuilder();
            for (int col = 0; col < buffer.Width; col++)
            {
                Rune r = buffer.ReadCell(col, row).Rune;
                sb.Append(r == default ? ' ' : r);
            }

            Console.Out.WriteLine(sb.ToString().TrimEnd());
        }
    }

    private static void PrintAnsiRows(ScreenBuffer buffer, int rows, ColorMode mode)
    {
        using var output = new StreamTerminalOutput(Console.OpenStandardOutput());
        var diff = new FrameDiff();
        var empty = ScreenBuffer.Create(buffer.Width, rows);

        // Build a buffer that contains exactly the table rows, starting at row 0.
        var tableOnly = ScreenBuffer.Create(buffer.Width, rows);
        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < buffer.Width; col++)
            {
                Cell cell = buffer.ReadCell(col, row);
                tableOnly.WriteCell(col, row, cell.Rune, cell.Style, cell.IsContinuation);
            }
        }

        diff.Compute(empty, tableOnly, mode);
        output.Write(diff.Bytes);
        output.Flush();
    }

    // ------------------------------------------------------------------ prompts

    /// <summary>
    /// Asks the user a question and reads one line of text. Returns the entered
    /// text (empty string when the user just pressed Enter). Throws
    /// <see cref="InvalidOperationException"/> when input is redirected.
    /// </summary>
    public static string Ask(string prompt, string? placeholder = null,
        int? maxLength = null, Func<string, (bool IsValid, string Error)>? validator = null)
    {
        IInputReader reader = CreateInteractiveReader();
        var box = new TextBox(reader)
            .WithPlaceholder(placeholder ?? string.Empty)
            .WithMaxLength(maxLength ?? int.MaxValue);
        if (validator is not null)
        {
            box.WithValidator(validator);
        }

        return RunPrompt(reader, prompt, box);
    }

    /// <summary>Async version of <see cref="Ask"/>.</summary>
    public static Task<string> AskAsync(string prompt, string? placeholder = null,
        int? maxLength = null, Func<string, (bool IsValid, string Error)>? validator = null,
        CancellationToken cancellationToken = default)
    {
        IInputReader reader = CreateInteractiveReader();
        var box = new TextBox(reader)
            .WithPlaceholder(placeholder ?? string.Empty)
            .WithMaxLength(maxLength ?? int.MaxValue);
        if (validator is not null)
        {
            box.WithValidator(validator);
        }

        return RunPromptAsync(reader, prompt, box, cancellationToken);
    }

    /// <summary>
    /// Asks a yes/no question. Enter accepts the default. Throws
    /// <see cref="InvalidOperationException"/> when input is redirected.
    /// </summary>
    public static bool Confirm(string prompt, bool defaultToYes = false)
    {
        IInputReader reader = CreateInteractiveReader();
        var confirm = new Confirm(reader)
            .WithPrompt(prompt)
            .WithDefaultToYes(defaultToYes);

        while (confirm.Result is null)
        {
            RenderPromptLine(prompt, confirm);
            if (!reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
            {
                throw new OperationCanceledException();
            }

            confirm.HandleKey(key);
        }

        Console.Out.WriteLine();
        return confirm.Result.Value;
    }

    /// <summary>Async version of <see cref="Confirm"/>.</summary>
    public static Task<bool> ConfirmAsync(string prompt, bool defaultToYes = false,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() => Confirm(prompt, defaultToYes), cancellationToken);
    }

    private static IInputReader CreateInteractiveReader()
    {
        if (!TerminalDetection.IsInputInteractive())
        {
            throw new InvalidOperationException(
                "Cannot read a prompt: standard input is redirected. " +
                "Run the application in an interactive terminal.");
        }

        return new ConsoleInputReader();
    }

    private static string RunPrompt(IInputReader reader, string prompt, TextBox box)
    {
        box.Focus();
        while (true)
        {
            RenderPromptLine(prompt, box);
            if (!reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
            {
                throw new OperationCanceledException();
            }

            if (key.Key == ConsoleKey.Enter)
            {
                break;
            }

            box.HandleKey(key);
        }

        Console.Out.WriteLine();
        return box.Text;
    }

    private static async Task<string> RunPromptAsync(IInputReader reader, string prompt, TextBox box,
        CancellationToken cancellationToken)
    {
        box.Focus();
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RenderPromptLine(prompt, box);
            if (!reader.TryReadKey(out ConsoleKeyInfo key, cancellationToken))
            {
                throw new OperationCanceledException(cancellationToken);
            }

            if (key.Key == ConsoleKey.Enter)
            {
                break;
            }

            box.HandleKey(key);
        }

        Console.Out.WriteLine();
        return box.Text;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RenderPromptLine(string prompt, TextBox box)
    {
        (int width, _) = TerminalDetection.GetSize();
        var buffer = ScreenBuffer.Create(Math.Max(width, 40), 4);
        box.Render(buffer, 0, 0, buffer.Width);
        PrintBuffer(buffer);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RenderPromptLine(string prompt, Confirm confirm)
    {
        (int width, _) = TerminalDetection.GetSize();
        var buffer = ScreenBuffer.Create(Math.Max(width, 40), 4);
        confirm.Render(buffer, 0, 0, buffer.Width);
        PrintBuffer(buffer);
    }

    private static void PrintBuffer(ScreenBuffer buffer)
    {
        ColorMode mode = TerminalDetection.DetectColorMode(TerminalDetection.IsOutputInteractive());
        var diff = new FrameDiff();
        var empty = ScreenBuffer.Create(buffer.Width, 1);
        var line = ScreenBuffer.Create(buffer.Width, 1);
        for (int col = 0; col < buffer.Width; col++)
        {
            Cell cell = buffer.ReadCell(col, 0);
            line.WriteCell(col, 0, cell.Rune, cell.Style, cell.IsContinuation);
        }

        diff.Compute(empty, line, mode);
        using var output = new StreamTerminalOutput(Console.OpenStandardOutput());
        output.Write(diff.Bytes);
        // Move the cursor back to column 0 so the next frame redraws in place.
        output.Write("\x1b[G"u8);
        output.Flush();
    }

    // ------------------------------------------------------------------ progress

    /// <summary>
    /// Shows a progress bar for a task with a known amount of work. Call
    /// <see cref="ProgressTask.Advance"/> as work completes. The bar disappears
    /// (a plain line replaces it) when the task completes.
    /// </summary>
    public static ProgressTask Progress(string label, int total = 100)
    {
        return new ProgressTask(label, total);
    }

    /// <summary>Runs <paramref name="work"/> with a progress bar, advancing 1% per step.</summary>
    public static void Progress(string label, int total, Action<ProgressTask> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        using ProgressTask task = Progress(label, total);
        work(task);
        task.Complete();
    }
}

/// <summary>
/// A live progress bar. Advance it as work completes; it clears itself when
/// done so the final terminal state stays clean.
/// </summary>
public sealed class ProgressTask : IDisposable
{
    private readonly ProgressBar _bar;
    private readonly int _total;
    private readonly string _label;
    private readonly bool _interactive;
    private int _lastPercent = -1;

    internal ProgressTask(string label, int total)
    {
        _label = label ?? string.Empty;
        _total = Math.Max(1, total);
        _interactive = TerminalDetection.IsOutputInteractive() && TerminalDetection.IsInputInteractive();
        _bar = new ProgressBar()
            .WithLabel(_label)
            .WithMax(_total)
            .WithShowPercentage(true);

        if (_interactive)
        {
            RenderBar(0);
        }
    }

    /// <summary>Current progress value.</summary>
    public double Progress => _bar.Progress;

    /// <summary>Advances the bar and redraws when the displayed percent changes.</summary>
    public void Advance(double amount = 1)
    {
        _bar.Advance(amount);
        int percent = (int)(_bar.Progress / _bar.Max * 100);
        if (_interactive && percent != _lastPercent)
        {
            _lastPercent = percent;
            RenderBar(percent);
        }
    }

    /// <summary>Marks the task complete: prints the final state and clears the bar lines.</summary>
    public void Complete()
    {
        if (!_interactive)
        {
            return;
        }

        using var output = new StreamTerminalOutput(Console.OpenStandardOutput());
        // Clear the two bar lines (label + bar) and move the cursor back up so
        // the final state line lands where the bar started.
        output.Write("\r\x1b[K\x1b[A\r\x1b[K\x1b[A"u8);
        output.Write(Encoding.UTF8.GetBytes($"{_label}: {_bar.Progress:0}/{_total} done" + Environment.NewLine));
        output.Flush();
    }

    private void RenderBar(int percent)
    {
        (int width, _) = TerminalDetection.GetSize();
        var buffer = ScreenBuffer.Create(Math.Max(width, 40), 2);
        _bar.Render(buffer, 0, 0, buffer.Width);
        ColorMode mode = TerminalDetection.DetectColorMode(true);
        var diff = new FrameDiff();
        var empty = ScreenBuffer.Create(buffer.Width, 2);

        // Copy the two rendered rows (label + bar) into a fresh buffer so the
        // diff starts from an empty screen and writes both lines.
        var frame = ScreenBuffer.Create(buffer.Width, 2);
        for (int row = 0; row < 2; row++)
        {
            for (int col = 0; col < buffer.Width; col++)
            {
                Cell cell = buffer.ReadCell(col, row);
                frame.WriteCell(col, row, cell.Rune, cell.Style, cell.IsContinuation);
            }
        }

        diff.Compute(empty, frame, mode);
        using var output = new StreamTerminalOutput(Console.OpenStandardOutput());
        output.Write(diff.Bytes);
        // Return to the top of the 2-line region and clear each line as we go up.
        output.Write("\r\x1b[K\x1b[A\r\x1b[K"u8);
        output.Flush();
    }

    public void Dispose() => Complete();
}