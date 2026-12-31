using System.Globalization;
using System.IO.Pipes;
using Consolette.Rendering;
using Consolette.Showcase.Catalog;
using Xunit;

namespace Consolette.Showcase.Tests;

/// <summary>With <c>UI.Serve</c> several people use a program at the same time, so everything has to be right when many threads draw it.</summary>
public class CrowdTests
{
    /// <summary>The films are made for the first person who needs them and shown to everybody, so they are whole also when this person goes away in between.</summary>
    [Fact]
    public async Task Every_example_looks_the_same_when_other_people_draw_at_the_same_time()
    {
        Example[] examples = [.. Catalog.Catalog.Entries.SelectMany(entry => entry.Examples)];
        CultureInfo comma = new(string.Empty) { NumberFormat = { NumberDecimalSeparator = ",", NumberGroupSeparator = "." } }, point = CultureInfo.InvariantCulture;
        (UiTheme Theme, int Width, CultureInfo Culture, bool Plain, bool HasGone)[] people =
            [(UiThemes.Aurora, 100, point, false, false), (UiThemes.Paper, 37, comma, false, true), (UiThemes.Mocha, 64, point, true, false), (UiThemes.Classic, 100, comma, false, true)];
        var alone = new List<string[]>();
        foreach (var person in people) alone.Add(Draw(person));

        string[][] together = await Task.WhenAll(people.Concat(people).Select(person => Task.Factory.StartNew(() => Draw(person), TaskCreationOptions.LongRunning)));
        for (int i = 0; i < together.Length; i++)
            Assert.Equal([], examples.Where((_, at) => together[i][at] != alone[i % people.Length][at]).Select(example => $"{example.Component}: {example.Name}"));

        string[] Draw((UiTheme Theme, int Width, CultureInfo Culture, bool Plain, bool HasGone) person)
        {
            string[] pictures = [];
            using var nobodyPresses = new AnonymousPipeServerStream(PipeDirection.In);
            UI.WriteTo(UiOutput.Terminal(new MemoryStream(), person.HasGone ? Stream.Null : nobodyPresses, () => (person.Width, 24)), () =>
            {
                (UI.Culture, UI.Plain) = (person.Culture, person.Plain);
                pictures = [.. examples.Select(example => ScreenText.Ansi(example.Draw(person.Theme, person.Width), ColorMode.TrueColor))];
            });
            return pictures;
        }
    }
}
