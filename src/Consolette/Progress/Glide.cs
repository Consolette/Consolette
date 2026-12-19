namespace Consolette;

/// <summary>
/// The end of a bar on its way to a new value. It is fast at the beginning and slow at the end, and it is there after a fifth of a
/// second. Only the bar glides, the numbers beside it are always exact.
/// </summary>
internal sealed class Glide
{
    private static readonly TimeSpan Way = TimeSpan.FromMilliseconds(200);

    private double _from = double.NaN, _to;
    private TimeSpan _began, _seen;

    /// <summary>Where the end of the bar is at this moment.</summary>
    public double At(double part, TimeSpan time)
    {
        if (double.IsNaN(_from)) (_from, _to, _began, _seen) = (part, part, time, time);
        // The value changed at some time after the last picture, so the bar moves in this one already.
        if (!part.Equals(_to)) (_from, _to, _began) = (Now(_seen), part, _seen);
        _seen = time;
        return Now(time);
    }

    private double Now(TimeSpan time)
    {
        double left = 1 - Math.Clamp((time - _began) / Way, 0, 1);
        return _to + (_from - _to) * left * left;
    }
}
