namespace Consolette;

/// <summary>The time for what moves by itself: the sign of a spinner, the light of a skeleton, a bar without an end.</summary>
internal static class Motion
{
    /// <summary>
    /// The time since the movement began, or null in a picture that stands still. A live picture is drawn again and again, and a window is drawn again as
    /// soon as the next step of this many milliseconds begins.
    /// </summary>
    public static TimeSpan? Time(int step = LiveStage.FrameMs) => LiveStage.Moment ?? UiScreen.Drawing?.MotionTime(TimeSpan.FromMilliseconds(step));
}
