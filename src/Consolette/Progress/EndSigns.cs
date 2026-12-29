namespace Consolette;

/// <summary>
/// The signs that a program has chosen for the end of its work, see <see cref="LiveStatus.Signs"/>. A theme that has only ASCII characters
/// and <see cref="UI.Plain"/> show the ones of the library: there most of the others would look the same.
/// </summary>
internal sealed class EndSigns(string? ok, string? warn, string? error)
{
    private readonly string? _ok = SignCheck.Sign(ok, nameof(ok)), _warn = SignCheck.Sign(warn, nameof(warn)), _error = SignCheck.Sign(error, nameof(error));

    /// <summary>The columns of the widest one, so that the texts behind different signs stand below each other.</summary>
    public int Room => Math.Max(WidthOf(WorkState.Done), Math.Max(WidthOf(WorkState.Warning), WidthOf(WorkState.Failed)));

    /// <summary>The sign for this state, or null when the program has not chosen one.</summary>
    public string? Of(WorkState state)
    {
        string? sign = state switch { WorkState.Done => _ok, WorkState.Warning => _warn, WorkState.Failed => _error, _ => null };
        return sign is null || UI.Plain || ThemeManager.Current.Glyphs == ThemeGlyphs.Ascii && !System.Text.Ascii.IsValid(sign) ? null : sign;
    }

    /// <summary>A look with these signs in it. <paramref name="room"/>: at least so many columns for every sign.</summary>
    public static StatusStyle Put(EndSigns? own, StatusStyle look, int room)
    {
        if (UI.Plain) return look;
        string ok = own?.Of(WorkState.Done) ?? look.Success, warn = own?.Of(WorkState.Warning) ?? look.Warning, error = own?.Of(WorkState.Failed) ?? look.Error;
        if (own is not null) room = Math.Max(room, Math.Max(CharacterWidth.Width(ok), Math.Max(CharacterWidth.Width(warn), CharacterWidth.Width(error))));
        return look with { Success = Fill(ok, room), Warning = Fill(warn, room), Error = Fill(error, room) };
    }

    private int WidthOf(WorkState state) => Of(state) is { } sign ? CharacterWidth.Width(sign) : 0;

    private static string Fill(string sign, int room) => sign + RowKit.Space(room - CharacterWidth.Width(sign));
}
