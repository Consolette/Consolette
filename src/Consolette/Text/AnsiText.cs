using System.Buffers;

namespace Consolette;

/// <summary>
/// Text with the colors of another program (ANSI codes), as a component: <c>UI.Ansi(output).InPane("git log")</c>.
/// Colors, bold and other effects and links are kept. Codes that move the cursor or clear the screen are left out.
/// </summary>
public sealed class AnsiText : UiBlock<AnsiText>
{
    private readonly Row _runs;

    /// <summary>Reads a text with ANSI codes.</summary>
    public AnsiText(string text) => _runs = Read(text ?? throw new ArgumentNullException(nameof(text)));

    /// <summary>The text without its colors and links. Blanks, tabs and long lines stay as they are.</summary>
    public string PlainText => string.Concat(_runs.ConvertAll(run => run.Text));

    /// <summary>The text with its styles, before it is broken into rows.</summary>
    internal Row Runs => _runs;

    internal override void WriteData(DataWriter data) => data.Text(PlainText);

    private protected override List<Row> Layout(int width, UiTheme theme) => TextLayout.Wrap(_runs, width);

    // Everything below the blank without "\n" and "\t".
    private static readonly SearchValues<char> Controls = SearchValues.Create(
        "\0\u0001\u0002\u0003\u0004\u0005\u0006\a\b\v\f\r\u000e\u000f\u0010\u0011\u0012\u0013\u0014\u0015\u0016\u0017\u0018\u0019\u001a\u001b\u001c\u001d\u001e\u001f");

    private static Row Read(string text)
    {
        text = text.Replace("\r\n", "\n", StringComparison.Ordinal);
        var runs = new Row();
        UiStyle style = default;
        bool again = false; // a "\r" came: the next text takes the place of the row
        for (int i = 0; i < text.Length;)
        {
            ReadOnlySpan<char> rest = text.AsSpan(i);
            int length = rest.IndexOfAny(Controls);
            if (length < 0) length = rest.Length;
            if (length > 0)
            {
                if (again && rest[0] != '\n') DropRow(runs);
                again = false;
                runs.Add(new TextSegment(text.Substring(i, length), style));
            }
            else if (rest[0] == '\x1b')
            {
                length = EscapeCodes.Length(rest, out _);
                style = EscapeCodes.Apply(style, rest[..length]);
            }
            else
            {
                again |= rest[0] == '\r';
                length = 1; // other control characters would move the cursor
            }

            i += length;
        }

        // The end of the last line is no row of its own.
        while (runs.Count > 0 && runs[^1].Text.EndsWith('\n'))
        {
            string last = runs[^1].Text.TrimEnd('\n');
            if (last.Length > 0) runs[^1] = runs[^1] with { Text = last };
            else runs.RemoveAt(runs.Count - 1);
        }

        return runs;
    }

    /// <summary>Takes the text of the last row away, also when it has several colors.</summary>
    private static void DropRow(Row runs)
    {
        while (runs.Count > 0)
        {
            string last = runs[^1].Text;
            int row = last.LastIndexOf('\n') + 1;
            if (row == 0) runs.RemoveAt(runs.Count - 1);
            else if (row < last.Length) runs[^1] = runs[^1] with { Text = last[..row] };
            if (row > 0) return;
        }
    }
}
