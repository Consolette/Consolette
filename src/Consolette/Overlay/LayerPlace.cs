namespace Consolette;

/// <summary>Where a question lies on the picture of a full screen, and what happens there to the picture below.</summary>
/// <param name="Look">The shadow, and what happens to the picture below.</param>
/// <param name="Spot">A side, a corner or the middle of the window.</param>
/// <param name="Wide">It goes from side to side, so it also touches the edge of the window.</param>
internal readonly record struct LayerPlace(OverlayStyle Look, Spot Spot, bool Wide = false)
{
    /// <summary>The cell that it belongs to: it opens directly below this one, or above it. Then the spot does not count.</summary>
    public (int Column, int Row)? At { get; init; }
}
