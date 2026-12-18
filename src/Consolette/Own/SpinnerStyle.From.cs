namespace Consolette;

public sealed partial record SpinnerStyle
{
    /// <summary>A spinner from your own pictures: <c>SpinnerStyle.From("◐", "◓", "◑", "◒") with { Interval = 120 }</c>.</summary>
    public static SpinnerStyle From(params string[] frames)
    {
        ArgumentNullException.ThrowIfNull(frames);
        return frames.Length == 0
            ? throw new ArgumentException("A spinner needs at least one picture.", nameof(frames))
            : new SpinnerStyle { Frames = [.. frames.Select(frame => frame ?? string.Empty)], Ascii = Array.TrueForAll(frames, frame => System.Text.Ascii.IsValid(frame)) };
    }
}
