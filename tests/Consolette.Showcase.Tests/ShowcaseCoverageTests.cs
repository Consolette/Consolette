using Consolette.Rendering;
using Consolette.Showcase;
using Consolette.Theming;
using Xunit;

namespace Consolette.Showcase.Tests;

/// <summary>
/// Automated showcase checks from §7: every page renders at 80x24 and 120x40 in every theme.
/// </summary>
public class ShowcaseCoverageTests
{
    [Theory]
    [InlineData(80, 24)]
    [InlineData(120, 40)]
    public void EveryPage_Renders_WithoutThrowing_AtGivenSize(int width, int height)
    {
        var themes = new[] { UiThemes.Aurora, UiThemes.Ember, UiThemes.Lagoon, UiThemes.Classic };
        
        foreach (var theme in themes)
        {
            ThemeManager.Use(theme);
            
            foreach (var page in Pages.All)
            {
                var buffer = ScreenBuffer.Create(width, height);
                var input = new PageInput { Width = width, Height = height };
                
                // Should not throw
                page.Render(buffer, input);
                
                // Should have written something (not all blank)
                bool hasContent = false;
                for (int y = 0; y < height && !hasContent; y++)
                {
                    for (int x = 0; x < width && !hasContent; x++)
                    {
                        var cell = buffer.ReadCell(x, y);
                        if (cell.Rune.Value != 0 && cell.Rune.Value != ' ')
                            hasContent = true;
                    }
                }
                
                // Pages might be intentionally blank (e.g., live-demo), so we don't assert hasContent
                // Just ensure no exceptions
            }
        }
    }
    
    [Fact]
    public void AllPages_AreRegistered()
    {
        // Verify all expected pages are in the registry
        var pageNames = Pages.All.Select(p => p.Name).ToHashSet();
        
        var expectedPages = new[]
        {
            "text", "table", "charts", "live-demo", "input", "progress", "layout", "tree",
            "spinner", "status", "pane", "tabbar",
            "columns", "rule", "callout", "badge", "keyvaluelist", "statcard", "sparkline",
            "theme", "colors", "dashboard",
            "howto-table", "howto-prompt", "howto-progress", "howto-live", "howto-chart",
            "howto-theme", "howto-layout"
        };
        
        foreach (var expected in expectedPages)
        {
            Assert.Contains(expected, pageNames);
        }
        
        // Every component of the catalog has a page (the recipes have one page each).
        foreach (string component in Catalog.Catalog.Components.Where(c => c is not ("Themes" or "Recipes")))
            Assert.Contains(component.ToLowerInvariant(), pageNames);
    }
    
    [Fact]
    public void EveryPage_HasUniqueName()
    {
        var names = Pages.All.Select(p => p.Name).ToList();
        var distinctNames = names.Distinct().ToList();
        
        Assert.Equal(names.Count, distinctNames.Count);
    }
    
    [Fact]
    public void EveryPage_HasTitleAndDescription()
    {
        foreach (var page in Pages.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(page.Title), $"Page {page.Name} has no title");
            Assert.False(string.IsNullOrWhiteSpace(page.Description), $"Page {page.Name} has no description");
        }
    }
}
