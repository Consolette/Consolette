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

    /// <summary>The question and [Y/n] as one text, so the options wrap like the last word and are never cut.</summary>
    private List<List<TextSegment>> Layout(int width)
        => TextLayout.Wrap([new TextSegment((Prompt + " ").TrimStart() + (DefaultToYes ? "[Y/n]" : "[y/N]"), _promptStyle)], width);

    /// <summary>Measures the size the component wants at the given maximum width.</summary>
    public (int Width, int Height) Measure(int availableWidth) => TextLayout.SizeOf(Layout(availableWidth));

    /// <summary>Renders the component into the buffer at (x, y) and returns the rows used.</summary>
    public int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
        => TextLayout.Draw(buffer, x, y, Layout(width), height);

    public void Render(ScreenBuffer buffer, int x, int y, int width) => RenderComponent(buffer, x, y, width, int.MaxValue);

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