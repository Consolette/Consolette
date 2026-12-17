using System.Reflection;
using Xunit;

namespace Consolette.Tests;

/// <summary>Themes and looks are made when somebody asks for them, and then they stay the same object.</summary>
public class LazyThemesTests
{
    private static readonly PropertyInfo[] Themes =
        [.. typeof(UiThemes).GetProperties(BindingFlags.Public | BindingFlags.Static).Where(p => p.PropertyType == typeof(UiTheme) && p.Name != nameof(UiThemes.Auto))];

    [Fact]
    public void All_HasEveryTheme_AsTheSameObjects()
    {
        Assert.Equal(Themes.Length, UiThemes.All.Count);
        foreach (PropertyInfo property in Themes)
        {
            var theme = (UiTheme)property.GetValue(null)!;
            Assert.Equal(property.Name, theme.Name);
            Assert.Contains(UiThemes.All, one => ReferenceEquals(one, theme));
        }

        Assert.Same(UiThemes.All, UiThemes.All);
    }

    [Fact]
    public void Find_KnowsEveryTheme()
    {
        foreach (UiTheme theme in UiThemes.All)
        {
            Assert.Same(theme, UiThemes.Find(theme.Name));
            Assert.Same(theme, UiThemes.Find(" " + theme.Name.ToUpperInvariant() + "- "));
        }

        Assert.Null(UiThemes.Find("no such theme"));
        Assert.Null(UiThemes.Find(null!));
    }

    [Fact]
    public void ManyThreads_GetTheSameObject()
    {
        var found = new UiTheme[64];
        Parallel.For(0, found.Length, i => found[i] = UiThemes.All[i % UiThemes.All.Count]);
        for (int i = 0; i < found.Length; i++) Assert.Same(UiThemes.All[i % UiThemes.All.Count], found[i]);
    }

    [Fact]
    public void Partners_PointToEachOther()
    {
        foreach (UiTheme theme in UiThemes.All)
        {
            UiTheme partner = AutoTheme.PartnerOf(theme);
            Assert.NotEqual(theme.IsLight, partner.IsLight);
            if (UiThemes.Find(partner.Name) is { } known && known != theme && ReferenceEquals(known, partner))
                Assert.Same(theme, AutoTheme.PartnerOf(partner));
        }

        Assert.Same(UiThemes.Latte, AutoTheme.PartnerOf(UiThemes.Mocha));
        Assert.Equal("Mocha", AutoTheme.PartnerOf(UiThemes.Mocha with { Accent = "#ff0000" }).Name);
    }

    [Fact]
    public void ALookThatNobodyChose_IsTheDefault_AndNullIsRefused()
    {
        Assert.Same(PromptStyles.Simple, new PromptSettings().Style);
        Assert.Same(SelectStyles.Pointer, new PromptSettings().ListStyle);
        Assert.Same(ConfirmStyles.Simple, new PromptSettings().ConfirmStyle);
        Assert.Same(ToastStyles.Card, new ToastSettings().Style);
        Assert.Throws<ArgumentNullException>(() => new ToastSettings { Style = null! });
        Assert.Throws<ArgumentNullException>(() => new PromptSettings { Style = null! });
    }
}
