using Consolette.Rendering;
using Consolette.Layout;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Input;

/// <summary>
/// A yes/no confirmation prompt.
/// </summary>
public sealed class Confirm : IFormInput
{
    private readonly IInputReader _reader;
    private bool? _result;
    private string _prompt = string.Empty;
    private bool _defaultToYes;
    private UiStyle _promptStyle = UiStyle.Plain;

    public bool? Result => _result;
    public string Prompt { get => _prompt; set => _prompt = value ?? string.Empty; }
    public bool DefaultToYes { get => _defaultToYes; set => _defaultToYes = value; }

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

    public void Render(ScreenBuffer buffer, int x, int y, int width)
    {
        string displayPrompt = Prompt;
        
        // Truncate to width
        int availableWidth = Math.Max(0, width - 20); // Leave space for [Y/n] or [y/N]
        if (displayPrompt.Length > availableWidth)
        {
            displayPrompt = displayPrompt.Substring(0, availableWidth);
        }

        string options = DefaultToYes ? "[Y/n]" : "[y/N]";
        string fullText = displayPrompt + " " + options;
        
        buffer.WriteText(x, y, fullText, _promptStyle);
    }
}