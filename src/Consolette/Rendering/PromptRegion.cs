using System.Text;

namespace Consolette.Rendering;

/// <summary>
/// The lines of a question, a list or a progress bar that are drawn again and again at the same
/// place in the normal output. It remembers how wide every printed line was. When the window got
/// narrower, the terminal has wrapped these lines, so before the next frame their real number is
/// counted again with the new width.
/// </summary>
internal class PromptRegion(UiOutput? output = null)
{
    private readonly List<int> _printed = new();
    private int _width = Math.Max(1, (output ?? UI.Output).Width);

    private UiOutput Output => output ?? UI.Output;

    /// <summary>True when the window has another width than at the last frame.</summary>
    public virtual bool IsOutdated => Output.Width != _width;

    /// <summary>The size a question may have. The cursor of the terminal stands below the picture, so one row of the window is not for it.</summary>
    public virtual (int Width, int Height) Room => (Output.Width, Math.Max(1, Output.Size.Height - 1));

    /// <summary>The answered question leaves a line. One that lay on top of a picture gives the picture back instead.</summary>
    public virtual bool KeepsLine => true;

    /// <summary>Draws the rows of a question over the ones before.</summary>
    public virtual void Show(List<Row> rows)
    {
        var frame = ScreenBuffer.Create(Output.Width, Math.Max(1, rows.Count));
        TextLayout.Draw(frame, 0, 0, rows, frame.Height);
        Print(frame);
    }

    /// <summary>Draws <paramref name="frame"/> over the previous frame. The cursor ends on a new line below it.</summary>
    public void Print(ScreenBuffer frame)
    {
        _width = Output.Width;
        Write(() =>
        {
            string before = EraseCodes();
            if (HasTextAbove)
            {
                Output.WriteCodes(before);
                Output.Stage!.WriteAbove();
                before = string.Empty;
            }

            Output.WriteFrame(frame, before);
        });
        _printed.Clear();
        for (int row = 0; row < frame.Height; row++) _printed.Add(FramePainter.UsedColumns(frame, row));
    }

    /// <summary>Draws the one row that stays after the answer.</summary>
    public virtual void ShowLast(IQuestion question, Row last, bool cancelled) =>
        Show(UI.Plain ? TextLayout.Wrap(last, Output.Width) : [last.Cut(Output.Width)]);

    /// <summary>The place for this question: on the picture of a full screen, on the line of a guide, or below the cursor.</summary>
    public static PromptRegion For(IQuestion question, UiOutput output) =>
        question.OnTop is { } top && UiScreen.Of(output) is { } screen ? new LayerRegion(screen, top)
        : output is GuideOutput guide ? new GuideRegion(guide)
        : new PromptRegion(output);

    /// <summary>Removes the last frame. The cursor ends where the frame began.</summary>
    public virtual void Erase()
    {
        _width = Output.Width;
        WriteCodes(EraseCodes());
        _printed.Clear();
    }

    /// <summary>A question asked while something moves: the moving picture goes away until it is answered.</summary>
    private void Write(Action draw)
    {
        if (Output.Stage is { } stage) stage.DrawPrompt(draw);
        else draw();
    }

    /// <summary>Writes codes for the question, for example the ones that hide the cursor.</summary>
    public virtual void WriteCodes(string codes) => Write(() => Output.WriteCodes(codes));

    /// <summary>Begins a question: what others write until <see cref="Close"/> goes above it.</summary>
    public void Open() => Output.Stage?.BeginQuestion(Output);

    /// <summary>The question is answered, or another program uses the terminal for a while.</summary>
    public void Close() => Output.Stage?.EndQuestion();

    /// <summary>True when others wrote something. It is shown with the next picture of the question.</summary>
    public bool HasTextAbove => Output.Stage is { HasText: true };

    /// <summary>Says that the question still waits, so what moved before it stays away.</summary>
    public void Waits() => Output.Stage?.PromptWaits();

    private string EraseCodes() => _printed.Count == 0
        ? string.Empty
        : $"\x1b[{_printed.Sum(columns => Math.Max(1, (columns + _width - 1) / _width))}A\r\x1b[J";
}
