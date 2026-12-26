namespace Consolette;

// Big letters: UI.Banner.
public static partial class UI
{
    /// <summary>Writes a text in big letters, as big as the window allows. The looks are in <see cref="BannerStyles"/>.</summary>
    public static void Banner(StyledLine text, BannerStyle? style = null) => new Banner(text).Style(style ?? BannerStyles.Half).Print();
}
