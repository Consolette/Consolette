namespace Consolette;

/// <summary>A color by its meaning. The theme decides which color it really is.</summary>
public enum Tone
{
    /// <summary>The normal text color.</summary>
    Default,

    /// <summary>Quiet, for things of less importance.</summary>
    Muted,

    /// <summary>Something went well.</summary>
    Success,

    /// <summary>Something needs attention.</summary>
    Warning,

    /// <summary>Something went wrong.</summary>
    Error,

    /// <summary>The main color of the theme.</summary>
    Accent,

    /// <summary>A hint.</summary>
    Info,
}

/// <summary>Finds the color of a tone in a theme.</summary>
internal static class ToneResolver
{
    public static UiStyle Resolve(Tone tone, UiTheme theme) => tone switch
    {
        Tone.Muted => theme.MutedStyle,
        Tone.Success => theme.SuccessStyle,
        Tone.Warning => theme.WarningStyle,
        Tone.Error => theme.ErrorStyle,
        Tone.Accent => theme.AccentStyle,
        Tone.Info => theme.InfoStyle,
        _ => theme.TextStyle,
    };
}
