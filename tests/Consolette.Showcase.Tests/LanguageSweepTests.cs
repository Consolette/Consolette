using System.Text;
using Consolette.Rendering;
using Consolette.Showcase.Catalog;
using Consolette.Tests;

namespace Consolette.Showcase.Tests;

/// <summary>Draws the whole catalog in a language with longer words: every picture fits, and no translation shows its own signs.</summary>
public sealed class LanguageSweepTests : IDisposable
{
    public void Dispose() => UI.Language = "en";

    public static TheoryData<string> Components => [.. Catalog.Catalog.Components];

    [Theory]
    [MemberData(nameof(Components))]
    public void Every_example_can_be_shown_with_longer_words(string component)
    {
        foreach (int width in new[] { 72, 30 })
        {
            TestLanguage.Use(TestLanguage.Long);
            foreach (Example example in Catalog.Catalog.ForComponent(component))
            {
                ScreenBuffer buffer = example.Draw(UiThemes.Aurora, width);
                Assert.Equal(TestLanguage.Long, UI.Language);
                var text = new StringBuilder();
                for (int i = 0; i < buffer.Width * buffer.Height; i++) text.Append(buffer.ReadCell(i % buffer.Width, i / buffer.Width).Rune);
                Assert.True(buffer.Width <= width, $"{component}, {example.Name}: {buffer.Width} columns");
                if (!example.Code.Contains("{0")) Assert.DoesNotContain("{0", text.ToString());
            }
        }
    }
}
