using System.Linq;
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
    /// <summary>Renders a sequence of objects as a table: one column per public property.</summary>
    public static int Table<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.PublicProperties)] T>(IEnumerable<T> rows) where T : class
    {
        ArgumentNullException.ThrowIfNull(rows);
        var props = typeof(T).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
        var headers = props.Select(p => p.Name).ToArray();
        var table = new Table(headers);
        foreach (T row in rows)
        {
            var cells = props.Select(p =>
            {
                object? value = p.GetValue(row);
                return value switch
                {
                    null => "\u2013",
                    bool b => b ? "\u2713" : "\u2717", // readable bools
                    DateTime dt => dt.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                    DateTimeOffset dto => dto.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                    IFormattable f => f.ToString(null, System.Globalization.CultureInfo.InvariantCulture),
                    _ => value.ToString() ?? string.Empty,
                };
            }).ToArray();
            table.AddRow(cells);
        }
        return Table(table);
    }

    public static int Table(Table table)
    {
        ArgumentNullException.ThrowIfNull(table);
        return RenderTable(table);
    }

    private static int RenderTable(Table table)
    {
        (int width, int height) = TerminalDetection.GetSize();
        int bufferWidth = Math.Max(width, 40);
        int bufferHeight = Math.Max(height, 10);

        // A table can be taller than the terminal (and a pipe has no terminal at
        // all): grow the buffer until the whole table fits so no rows are lost.
        int probe = 10;
        for (int attempt = 0; attempt < 24; attempt++)
        {
            int used = table.Render(ScreenBuffer.Create(bufferWidth, probe));
            if (used <= probe)
            {
                bufferHeight = Math.Max(bufferHeight, probe);
                break;
            }

            probe = used;
        }

        var buffer = ScreenBuffer.Create(bufferWidth, bufferHeight);
        int usedRows = table.Render(buffer);

        if (usedRows == 0)
        {
            return 0;
        }

        ColorMode mode = TerminalDetection.DetectColorMode(TerminalDetection.IsOutputInteractive());
        if (mode == ColorMode.None)
        {
            PrintPlainRows(buffer, usedRows);
        }
        else
        {
            PrintAnsiRows(buffer, usedRows, mode);
        }

        return usedRows;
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

        // endWithNewline: after the frame the cursor sits on a fresh line, so
        // text printed after the table never continues on its last row.
        diff.SetEndWithNewline(true);
        diff.Compute(empty, tableOnly, mode);
        output.Write(diff.Bytes);
        output.Flush();
    }

    /// <summary>
    /// Prints the first <paramref name="rows"/> rows of a rendered buffer as
    /// plain relative output (used by Tree.Print and other components that must
    /// print, not just render). Ends on a fresh line.
    /// </summary>
    internal static void PrintTreeRows(ScreenBuffer buffer, int rows)
    {
        ColorMode mode = TerminalDetection.DetectColorMode(TerminalDetection.IsOutputInteractive());
        if (mode == ColorMode.None)
        {
            PrintPlainRows(buffer, rows);
            return;
        }

        PrintAnsiRows(buffer, rows, mode);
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
    /// Shows a keyboard-driven single-select list and returns the chosen item.
    /// Enter accepts, arrow keys move, Esc or Ctrl+C cancels (returns null).
    /// Throws <see cref="InvalidOperationException"/> when input is redirected.
    /// </summary>
    public static T? Select<T>(string prompt, IEnumerable<T> items, Func<T, string>? labelSelector = null,
        CancellationToken cancellationToken = default)
        where T : class
    {
        IInputReader reader = CreateInteractiveReader();
        var select = new Select<T>(reader)
            .WithLabel(prompt)
            .AddItems(items);
        if (labelSelector is not null)
        {
            select.WithItemSelector(labelSelector);
        }

        return RunSelect(reader, prompt, select, cancellationToken);
    }

    /// <summary>Async version of <see cref="Select{T}"/>.</summary>
    public static Task<T?> SelectAsync<T>(string prompt, IEnumerable<T> items, Func<T, string>? labelSelector = null,
        CancellationToken cancellationToken = default)
        where T : class
        => Task.Run(() => Select(prompt, items, labelSelector, cancellationToken), cancellationToken);

    private static T? RunSelect<T>(IInputReader reader, string prompt, Select<T> select,
        CancellationToken cancellationToken)
        where T : class
    {
        (int width, _) = TerminalDetection.GetSize();
        int width1 = Math.Max(width, 40);
        int height = Math.Min(select.MaxVisibleItems + 1, 24);
        select.Focus();
        int linesPrinted = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Print the first frame; redraws move the cursor back relatively.
            var buffer = ScreenBuffer.Create(width1, height);
            select.Render(buffer, 0, 0, width1);
            PrintBuffer(buffer);
            linesPrinted = height;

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

            // Back up over the list for the redraw. PrintBuffer always leaves the
            // cursor on a fresh line below the region.
            using var out1 = new StreamTerminalOutput(Console.OpenStandardOutput());
            out1.WriteAscii($"\x1b[{linesPrinted}A\r");
            out1.Flush();
        }

        select.Blur();
        Console.Out.WriteLine();
        return select.SelectedItem;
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

        // Print the first frame; redraws move the cursor back relatively.
        RenderPromptLine(prompt, confirm);
        bool first = true;
        while (confirm.Result is null)
        {
            if (!reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
            {
                throw new OperationCanceledException();
            }

            confirm.HandleKey(key);

            if (confirm.Result is null && !first)
            {
                using var out1 = new StreamTerminalOutput(Console.OpenStandardOutput());
                out1.WriteAscii("\x1b[1A\r");
                out1.Flush();
            }

            if (confirm.Result is null)
            {
                RenderPromptLine(prompt, confirm);
                first = false;
            }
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

            // Move back up to the prompt's first line for the redraw. PrintBuffer
            // always leaves the cursor on a fresh line below the region.
            using var out1 = new StreamTerminalOutput(Console.OpenStandardOutput());
            out1.WriteAscii($"\x1b[{PromptRegionLines(prompt, box)}A\r");
            out1.Flush();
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

            using var out1 = new StreamTerminalOutput(Console.OpenStandardOutput());
            out1.WriteAscii($"\x1b[{PromptRegionLines(prompt, box)}A\r");
            out1.Flush();
        }

        Console.Out.WriteLine();
        return box.Text;
    }

    private static int PromptRegionLines(string prompt, TextBox box) =>
        (prompt.Length > 0 ? 1 : 0) + 1;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RenderPromptLine(string prompt, TextBox box)
    {
        (int width, _) = TerminalDetection.GetSize();
        var buffer = ScreenBuffer.Create(Math.Max(width, 40), 2);
        if (prompt.Length > 0)
        {
            buffer.WriteText(0, 0, prompt, ThemeManager.Current.TextStyle);
        }

        box.Render(buffer, 0, prompt.Length > 0 ? 1 : 0, buffer.Width);
        PrintBuffer(buffer);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RenderPromptLine(string prompt, Confirm confirm)
    {
        (int width, _) = TerminalDetection.GetSize();
        int promptLines = prompt.Length > 0 ? 1 : 0;
        var buffer = ScreenBuffer.Create(Math.Max(width, 40), promptLines + 1);
        if (promptLines > 0)
        {
            buffer.WriteText(0, 0, prompt, ThemeManager.Current.TextStyle);
        }

        confirm.Render(buffer, 0, promptLines, buffer.Width);
        PrintBuffer(buffer);
    }

    /// <summary>
    /// Prints a rendered buffer at the current cursor position using purely
    /// relative output, then leaves the cursor on a fresh line below it.
    /// The first frame starts at the cursor; later frames (same height) must be
    /// printed after moving the cursor back up <c>lines</c> — callers use the
    /// return value for that. Absolute positions are never used.
    /// </summary>
    internal static int PrintBuffer(ScreenBuffer buffer)
    {
        ColorMode mode = TerminalDetection.DetectColorMode(TerminalDetection.IsOutputInteractive());
        var diff = new FrameDiff();
        var empty = ScreenBuffer.Create(buffer.Width, buffer.Height);
        diff.SetEndWithNewline(true);
        diff.Compute(empty, buffer, mode);
        using var output = new StreamTerminalOutput(Console.OpenStandardOutput());
        output.Write(diff.Bytes);
        output.Flush();
        return buffer.Height;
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

    /// <summary>Prints a one-shot progress bar at the current cursor position.</summary>
    public static void Print(ProgressBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);
        if (!TerminalDetection.IsOutputInteractive())
        {
            // Redirected: print a plain line, no bar.
            double percent = bar.Max > 0 ? bar.Progress / bar.Max * 100 : 0;
            string label = string.IsNullOrEmpty(bar.Label) ? "Progress" : bar.Label;
            Console.Out.WriteLine($"{label}: {percent:0}%");
            return;
        }

        (int width, _) = TerminalDetection.GetSize();
        var buffer = ScreenBuffer.Create(Math.Max(width, 40), 1);
        bar.Render(buffer, 0, 0, buffer.Width);
        PrintBuffer(buffer);
    }

    /// <summary>Prints a bar chart at the current cursor position.</summary>
    public static void Print(BarChart chart)
    {
        ArgumentNullException.ThrowIfNull(chart);
        if (!TerminalDetection.IsOutputInteractive())
        {
            Console.Out.WriteLine("(bar chart omitted: output is redirected)");
            return;
        }

        (int width, int height) = TerminalDetection.GetSize();
        int rows = Math.Max(chart.Count, 1);
        int bufferHeight = Math.Max(1, Math.Min(rows, Math.Max(height - 1, 1)));
        var buffer = ScreenBuffer.Create(Math.Max(width, 40), bufferHeight);
        int used = chart.Render(buffer, 0, 0);
        PrintBuffer(CropBuffer(buffer, Math.Max(1, Math.Min(used, bufferHeight))));
    }

    /// <summary>Prints a share chart at the current cursor position.</summary>
    public static void Print(ShareChart chart)
    {
        ArgumentNullException.ThrowIfNull(chart);
        if (!TerminalDetection.IsOutputInteractive())
        {
            Console.Out.WriteLine("(share chart omitted: output is redirected)");
            return;
        }

        (int width, int height) = TerminalDetection.GetSize();
        int rows = Math.Max(chart.Count, 1);
        int bufferHeight = Math.Max(1, Math.Min(rows, Math.Max(height - 1, 1)));
        var buffer = ScreenBuffer.Create(Math.Max(width, 40), bufferHeight);
        int used = chart.Render(buffer, 0, 0);
        PrintBuffer(CropBuffer(buffer, Math.Max(1, Math.Min(used, bufferHeight))));
    }

    /// <summary>Prints a status indicator at the current cursor position.</summary>
    public static void Print(StatusIndicator status)
    {
        ArgumentNullException.ThrowIfNull(status);
        if (!TerminalDetection.IsOutputInteractive())
        {
            string symbol = status.Symbol ?? "●";
            Console.Out.WriteLine($"{symbol} {status.Message}");
            return;
        }

        (int width, _) = TerminalDetection.GetSize();
        var buffer = ScreenBuffer.Create(Math.Max(width, 40), 1);
        status.Render(buffer, 0, 0, buffer.Width);
        PrintBuffer(buffer);
    }

    private static ScreenBuffer CropBuffer(ScreenBuffer buffer, int rows)
    {
        int height = Math.Min(rows, buffer.Height);
        var cropped = ScreenBuffer.Create(buffer.Width, height);
        for (int row = 0; row < height; row++)
        {
            for (int col = 0; col < buffer.Width; col++)
            {
                Cell cell = buffer.ReadCell(col, row);
                cropped.WriteCell(col, row, cell.Rune, cell.Style, cell.IsContinuation);
            }
        }

        return cropped;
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