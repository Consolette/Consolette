using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace Consolette.TryOut;

internal enum Outcome
{
    Good,
    Bad,
    Skipped,
}

/// <summary>What came out of the tries, as text for a person who was not there. It has no names and no folders of the user.</summary>
internal sealed class Report
{
    private readonly List<(string Name, Outcome Outcome, string Note)> _tries = [];

    public int Good => _tries.Count(t => t.Outcome == Outcome.Good);

    public int Count => _tries.Count;

    public void Add(string name, Outcome outcome, string note = "") => _tries.Add((name, outcome, note));

    public Table ToTable()
    {
        var table = new Table("", "Try", "Note");
        foreach ((string name, Outcome outcome, string note) in _tries)
        {
            StyledLine sign = outcome switch
            {
                Outcome.Good => UI.Line().Success("✓"),
                Outcome.Bad => UI.Line().Error("✗"),
                _ => UI.Line().Muted("–"),
            };
            table.Row(sign, name, note);
        }

        return table;
    }

    public string ToText(string terminal)
    {
        var text = new StringBuilder();
        text.AppendLine(CultureInfo.InvariantCulture, $"Consolette {LibraryInfo.Version}, tried on {DateTime.Now:yyyy-MM-dd HH:mm}");
        text.AppendLine(CultureInfo.InvariantCulture, $"{RuntimeInformation.OSDescription.Trim()}, {RuntimeInformation.ProcessArchitecture}, {RuntimeInformation.FrameworkDescription}");
        text.AppendLine(CultureInfo.InvariantCulture, $"Letters: {Console.OutputEncoding.WebName}").AppendLine().AppendLine(terminal.TrimEnd()).AppendLine();
        foreach ((string name, Outcome outcome, string note) in _tries)
        {
            string word = outcome switch { Outcome.Good => "good   ", Outcome.Bad => "BAD    ", _ => "skipped" };
            text.Append(word).Append("  ").Append(name).AppendLine(note.Length > 0 ? ": " + note : "");
        }

        return text.ToString();
    }
}
