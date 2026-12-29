using Consolette.Rendering;

namespace Consolette;

// A banner that moves for a moment, for the beginning of a program.
public sealed partial class Banner
{
    private static readonly TimeSpan Usual = TimeSpan.FromSeconds(1.4);

    private (BannerMove Kind, Func<double> At)? _move;

    /// <summary>
    /// Prints the banner and lets it move for a moment: <c>new Banner("Ship it").Play();</c>. Then the finished picture stays, as with
    /// <c>Print()</c>. A pipe, a file and <see cref="UI.Plain"/> get only the finished picture, at once.
    /// </summary>
    public void Play(BannerMove move = BannerMove.Light, TimeSpan? time = null) => PlayAsync(move, time).GetAwaiter().GetResult();

    /// <summary>Prints the banner and lets it move for a moment, without blocking the thread.</summary>
    public async Task PlayAsync(BannerMove move = BannerMove.Light, TimeSpan? time = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        UiOutput output = UI.Output;
        TimeSpan length = time ?? Usual;
        // Light and flowing colors cannot be seen without colors, so nobody has to wait for them.
        if (output.Stage is null || UI.Plain || length <= TimeSpan.Zero || (move != BannerMove.Write && output.Colors <= ColorMode.Ansi16))
        {
            Print();
            return;
        }

        long began = output.Clock.GetTimestamp();
        Banner moving = At(move, () => output.Clock.GetElapsedTime(began) / length);
        using LiveArea area = UI.Live(moving);
        try
        {
            await UI.Rest(() => length - output.Clock.GetElapsedTime(began), output, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            moving._move = null; // what stays is the finished picture, also when somebody ends it early
        }
    }

    /// <summary>
    /// The banner at one moment of a movement, from 0 for its beginning to 1 for the finished picture. It is for a window that you draw yourself;
    /// everywhere else use <see cref="Play"/>.
    /// </summary>
    public Banner At(BannerMove move, double moment) => At(move, () => moment);

    private Banner At(BannerMove move, Func<double> moment)
    {
        var moving = (Banner)MemberwiseClone();
        moving._move = (move, moment);
        // Colors can only flow when there are some.
        if (move == BannerMove.Flow && moving._gradient is null) moving._themeGradient = true;
        return moving;
    }

    /// <summary>What a movement does with the columns and rows of a banner at one moment.</summary>
    private readonly record struct Moment(BannerMove Kind, double At, int Columns, int Rows)
    {
        /// <summary>The columns that the light needs from its brightest place to its end.</summary>
        private double Reach => Kind == BannerMove.Write ? 5 : Math.Max(6, Columns / 8.0);

        /// <summary>True for a column that is not written yet.</summary>
        public bool Hides(int x) => Kind == BannerMove.Write && At < 1 && x >= At * (Columns + Reach);

        /// <summary>How bright it is here, from 0 to 1. The light leans like the letters of a slanted text.</summary>
        public double Light(int x, int y)
        {
            if (Kind == BannerMove.Flow || At >= 1) return 0;
            double middle = Kind == BannerMove.Write ? At * (Columns + Reach) : At * (Columns + Rows + 2 * Reach) - Reach;
            // Six steps look as smooth as a hundred, and the letters around the light need far fewer codes.
            return Math.Round(Math.Max(0, 1 - Math.Abs(x + (Kind == BannerMove.Write ? 0 : y) - middle) / Reach) * 6) / 6 * 0.85;
        }

        /// <summary>The place in the gradient. The colors run forth and back once, so they end where they began.</summary>
        public double Flow(double at)
        {
            if (Kind != BannerMove.Flow || At is <= 0 or >= 1) return at;
            double place = (at + 2 * At) % 2;
            // The strokes of the letters are two columns wide, so sixteen steps look smooth and need few codes.
            return Math.Round((place > 1 ? 2 - place : place) * 16) / 16;
        }
    }
}
