namespace Consolette;

// Big letters: UI.Banner.
public static partial class UI
{
    /// <summary>Writes a text in big letters, as big as the window allows.</summary>
    public static void Banner(string text) => new Banner(text).Print();
}
