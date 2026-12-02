using Consolette.Rendering;
using Consolette.Layout;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette.Input;

/// <summary>
/// A yes/no confirmation prompt.
/// </summary>
public sealed class Confirm : IFormInput
{
    private readonly IInputReader? _reader;
    private bool? _result;
    private string _prompt = string.Empty;
    private bool _defaultToYes;
    private UiStyle _promptStyle = UiStyle.Plain;

    public bool? Result => _result;
    public string Prompt { get => _prompt; set => _prompt = value ?? string.Empty; }
    public bool DefaultToYes { get => _defaultToYes; set => _defaultToYes = value; }

    /// <summary>Reader-less constructor: the field can be rendered by tests and
    /// full-screen pages, and <see cref="Ask"/> reads the real console.</summary>
    public Confirm()
    {
    }

    public Confirm(IInputReader reader)
    {
        _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    }

    public Confirm WithPrompt(string prompt)
    {
        Prompt = prompt;
        return this;
    }

    public Confirm WithDefaultToYes(bool defaultToYes)
    {
        DefaultToYes = defaultToYes;
        return this;
    }

    public Confirm WithPromptStyle(UiStyle style)
    {
        _promptStyle = style;
        return this;
    }

    public void Focus()
    {
        // Confirm has no visual focus state; kept for IFormInput.
    }

    public void Blur()
    {
        // Confirm has no visual focus state; kept for IFormInput.
    }

    public void HandleKey(ConsoleKeyInfo key)
    {
        if (key.Key == ConsoleKey.Y || key.KeyChar == 'y' || key.KeyChar == 'Y')
        {
            _result = true;
        }
        else if (key.Key == ConsoleKey.N || key.KeyChar == 'n' || key.KeyChar == 'N')
        {
            _result = false;
        }
        else if (key.Key == ConsoleKey.Enter)
        {
            _result = DefaultToYes;
        }
    }

    /// <summary>Measures the size the component wants at the given maximum width.</summary>
    public (int Width, int Height) Measure(int availableWidth)
    {
        string options = DefaultToYes ? "[Y/n]" : "[y/N]";
        int optionWidth = options.Length + 1;
        var lines = WrapPrompt(Prompt, Math.Max(1, availableWidth - optionWidth));
        int width = 0;
        foreach (var line in lines)
            width = Math.Max(width, CharacterWidth.Width(line));
        // The last line may have options appended, so add that width.
        width = Math.Max(width, Math.Min(availableWidth, width + optionWidth));
        return (Math.Min(availableWidth, width), lines.Count);
    }

    /// <summary>Renders the component into the buffer at (x, y), using at most (width, height).</summary>
    public int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
    {
        Render(buffer, x, y, width);
        // Return the number of rows used (approximation: the height we were given).
        return height;
    }

    public void Render(ScreenBuffer buffer, int x, int y, int width)
    {
        string options = DefaultToYes ? "[Y/n]" : "[y/N]";
        int optionWidth = options.Length + 1; // +1 for the space before options

        // Wrap the prompt so it never gets cut, then put [Y/n] after the last word.
        var lines = WrapPrompt(Prompt, Math.Max(1, width - optionWidth));
        int row = y;
        for (int i = 0; i < lines.Count; i++)
        {
            string line = lines[i];
            if (i == lines.Count - 1)
            {
                // Last line: append options if they fit, otherwise put them on a new line.
                int room = line.Length + (line.Length > 0 ? 1 : 0) + options.Length;
                if (room <= width)
                {
                    line = line + (line.Length > 0 ? " " : string.Empty) + options;
                }
                else
                {
                    buffer.WriteText(x, row++, line, _promptStyle);
                    line = options;
                }
            }

            buffer.WriteText(x, row++, line, _promptStyle);
        }
    }

    private static List<string> WrapPrompt(string prompt, int maxWidth)
    {
        if (string.IsNullOrEmpty(prompt)) return [string.Empty];
        if (prompt.Length <= maxWidth) return [prompt];

        var words = prompt.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var lines = new List<string>();
        var current = new System.Text.StringBuilder();

        foreach (var word in words)
        {
            if (current.Length > 0 && current.Length + 1 + word.Length > maxWidth)
            {
                lines.Add(current.ToString());
                current.Clear();
            }

            if (current.Length > 0) current.Append(' ');
            current.Append(word);
        }

        if (current.Length > 0) lines.Add(current.ToString());
        return lines;
    }

    /// <summary>
    /// Asks the user and returns the result. The field follows the size of the window. Enter accepts the default.
    /// </summary>
    public bool Ask(CancellationToken cancellationToken = default)
    {
        IInputReader reader = _reader ?? UI.CreateInteractiveReader();
        var region = new PromptRegion();
        Focus();
        while (true)
        {
            Draw(region);
            if (!region.WaitForKey(reader, cancellationToken)) continue;
            if (!reader.TryReadKey(out ConsoleKeyInfo key, cancellationToken))
            {
                throw new OperationCanceledException(cancellationToken);
            }

            if (key.Key != ConsoleKey.Enter) HandleKey(key);
            else if (Result is not null) break;
        }

        Blur();
        Draw(region);
        Console.Out.WriteLine();
        return Result ?? DefaultToYes;
    }

    private void Draw(PromptRegion region)
    {
        int width = PromptRegion.WindowWidth();
        var frame = ScreenBuffer.Create(width, 1);
        Render(frame, 0, 0, width);
        region.Print(frame);
    }
}