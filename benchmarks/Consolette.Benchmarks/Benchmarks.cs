using BenchmarkDotNet.Attributes;
using Consolette.Rendering;

namespace Consolette.Benchmarks;

/// <summary>
/// Builds a component, draws it 120 columns wide and turns it into text with 24-bit colors, ready to be written.
/// Nothing is written to the terminal, so only the library is measured.
/// </summary>
[MemoryDiagnoser]
public class Benchmarks
{
    private const int Width = 120;
    private readonly string[][] _rows = [.. Enumerable.Range(0, 1000).Select(r => Enumerable.Range(0, 6).Select(c => $"Row{r}Col{c}").ToArray())];
    private readonly (string Name, double Value)[] _values = [.. Enumerable.Range(0, 100).Select(i => ($"server-{i}", 10 + i * 37 % 90 + 0.5))];

    private static readonly string[] Headers = ["A", "B", "C", "D", "E", "F"];

    [Benchmark]
    public string Table() =>
        new Table(Headers).Rows(_rows).Style(TableStyles.Rounded).ToAnsi(Width);

    [Benchmark]
    public string Chart() => BarChart.From(_values, v => v.Name, v => v.Value).ToAnsi(Width);

    [Benchmark]
    public string Tree()
    {
        var tree = new Tree();
        for (int i = 0; i < 30; i++) tree.Add($"folder {i}").AddRange(Enumerable.Range(0, 30).Select(k => $"file {k}.cs"));
        return tree.ToAnsi(Width);
    }

    [Benchmark]
    public string Markup() => UI.Line().Markup("Deploy <bold green>finished</> in <yellow>12 s</>, see the <underline>log</> for details.").ToAnsi(Width);

    [Benchmark]
    public string Nested() =>
        new Pane(new Columns(new Pane("one").Title("A"), new Pane(new Table("x", "y").Row(1, 2)).Title("B"))).Title("All").ToAnsi(Width);

    private readonly ScreenBuffer _before = ScreenBuffer.Create(200, 50), _after = ScreenBuffer.Create(200, 50);
    private int _frame;

    /// <summary>One new frame of a full screen on which one bar has moved.</summary>
    [Benchmark]
    public int Frame()
    {
        _after.Clear();
        for (int row = 0; row < 50; row++) _after.WriteText(0, row, "A row of text that does not change while the bar moves on.", default);
        new ProgressBar("Copying", _frame++ % 100).Render(_after, 80, 10, 60);
        var diff = new FrameDiff();
        diff.Compute(_before, _after, ColorMode.TrueColor);
        return diff.Bytes.Length;
    }
}
