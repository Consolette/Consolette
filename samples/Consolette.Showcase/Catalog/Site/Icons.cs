namespace Consolette.Showcase.Catalog.Site;

/// <summary>The few signs of the website, drawn with lines.</summary>
internal static class Icons
{
    public static string Search { get; } = Draw("<circle cx=\"8\" cy=\"8\" r=\"5\"/><path d=\"m12 12 4 4\"/>");
    public static string Menu { get; } = Draw("<path d=\"M2 4.5h14M2 9h9M2 13.5h12\"/>");

    /// <summary>Half light and half dark.</summary>
    public static string HalfMoon { get; } = Draw("<circle cx=\"9\" cy=\"9\" r=\"6.5\"/><path fill=\"currentColor\" stroke=\"none\" d=\"M9 2.5a6.5 6.5 0 0 1 0 13z\"/>");

    private static string Draw(string lines) => $"<svg class=\"icon\" viewBox=\"0 0 18 18\" aria-hidden=\"true\">{lines}</svg>";
}
