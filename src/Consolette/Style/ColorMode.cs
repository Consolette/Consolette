namespace Consolette.Style;

/// <summary>Color capabilities of the output, from none to 24-bit true color.</summary>
public enum ColorMode
{
    /// <summary>No color at all (<c>NO_COLOR</c> or redirected output).</summary>
    None = 0,

    /// <summary>Base 16-color ANSI palette.</summary>
    Ansi16 = 1,

    /// <summary>256-color palette.</summary>
    Ansi256 = 2,

    /// <summary>24-bit true color.</summary>
    TrueColor = 3,
}