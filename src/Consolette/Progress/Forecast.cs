namespace Consolette;

/// <summary>
/// Speed and time that is left. Both are smooth: the speed forgets old values slowly, and the time that is left counts
/// down like a clock and only moves gently to a new estimate. Work often comes in pieces, such as one file per second,
/// so the speed is only measured when a piece is done.
/// </summary>
internal sealed class Forecast
{
    private const double Memory = 6; // seconds after which an old speed counts only a third

    private readonly Lock _gate = new(); // at the end the work draws the last rows, and the thread of the pictures may still draw
    private double _seen = double.NaN, _time, _value, _begin, _speed, _pause, _left = double.NaN;

    /// <summary>What gets done in a second. Null in the first half second, when nobody can know it.</summary>
    public double? Speed
    {
        get
        {
            lock (_gate) return Known ? _speed / Late : null;
        }
    }

    /// <summary>The seconds that are left, or null.</summary>
    public double? Left
    {
        get
        {
            lock (_gate) return Known && !double.IsNaN(_left) ? _left : null;
        }
    }

    private bool Known => !double.IsNaN(_seen) && _seen - _begin >= 0.5 && _speed > 0;

    /// <summary>1 while the work comes as usual. More when the next piece is much later than the ones before it.</summary>
    private double Late => Math.Max(1, (_seen - _time) / (_pause * 3 + 1));

    public void See(in ProgressTask.Moment now) => See(now.Elapsed.TotalSeconds, now.Value, now.Max, now.From);

    /// <summary>Tells it how far the work is after so many seconds. <paramref name="from"/> was done before the first one.</summary>
    public void See(double time, double value, double? max, double from = 0)
    {
        lock (_gate) Look(time, value, max, from);
    }

    private void Look(double time, double value, double? max, double from)
    {
        if (double.IsNaN(_seen) || time < _seen || value < _value)
        {
            (_seen, _time, _begin, _value, _speed, _pause, _left) = (time, time, time, value, 0, 0, double.NaN);
            // The first look usually comes when a part is already done.
            if (time <= 0 || value <= from) return;
            (_begin, _speed) = (0, (value - from) / time);
        }

        double passed = time - _seen, step = time - _time;
        _seen = time;
        if (!double.IsNaN(_left)) _left = Math.Max(0, _left - passed);
        if (value > _value && step >= 0.05)
        {
            double now = (value - _value) / step;
            // At the beginning this is the plain average, later the last seconds count most.
            double weight = Math.Max(1 - Math.Exp(-step / Memory), step / Math.Max(step, time - _begin));
            _speed += (now - _speed) * weight;
            _pause += (step - _pause) * weight;
            (_time, _value) = (time, value);
        }

        if (max is not { } end || _speed <= 0)
        {
            _left = double.NaN;
            return;
        }

        // The piece that is worked on now is a part done already, only nobody said it.
        double estimate = Math.Max(0, (end - value) / _speed * Late - Math.Min(time - _time, _pause));
        if (double.IsNaN(_left) || !Known) _left = estimate;
        else _left += (estimate - _left) * (1 - Math.Exp(-passed / 3));
    }
}
