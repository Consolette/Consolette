namespace Consolette.Showcase.Catalog;

/// <summary>
/// One picture of an example that moves, and how long it stays. The showcase in the terminal and the website take the time from
/// here, so a film has the same speed everywhere.
/// </summary>
/// <param name="Picture">What is shown.</param>
/// <param name="Milliseconds">How long it stays.</param>
/// <param name="AfterKey">A person reads it and then presses the next key, so it stays at least <see cref="KeyMs"/>.</param>
public sealed record Step(UiComponent Picture, int Milliseconds, bool AfterKey = false)
{
    /// <summary>In this time a person reads a small picture and presses the next key.</summary>
    public const int KeyMs = 1400;

    /// <summary>The end stays longer, before the film begins again.</summary>
    public const int EndMs = 2500;

    /// <summary>A film of a program that gets keys: one picture between two keys.</summary>
    public static IReadOnlyList<Step> Keys(params IReadOnlyList<UiComponent> pictures) => [.. pictures.Select((picture, i) => new Step(picture, i < pictures.Count - 1 ? KeyMs : EndMs, AfterKey: true))];

    /// <summary>A film of work: a new picture comes after this time, the same time as in the code of the example.</summary>
    public static IReadOnlyList<Step> Work(int milliseconds, params IReadOnlyList<UiComponent> pictures) => [.. pictures.Select((picture, i) => new Step(picture, i < pictures.Count - 1 ? milliseconds : EndMs))];

    /// <summary>A film without an end, such as a spinner: after the last picture comes the first one.</summary>
    public static IReadOnlyList<Step> Round(int milliseconds, params IReadOnlyList<UiComponent> pictures) => [.. pictures.Select(picture => new Step(picture, milliseconds))];

    /// <summary>The picture that is seen after this time. The film plays again and again.</summary>
    public static Step At(IReadOnlyList<Step> film, TimeSpan time)
    {
        long left = (long)time.TotalMilliseconds % Math.Max(1, film.Sum(step => (long)step.Milliseconds));
        foreach (Step step in film)
        {
            left -= step.Milliseconds;
            if (left < 0) return step;
        }

        return film[^1];
    }

    /// <summary>The same film in at most this many pictures. It takes the same time, and its first and its last picture stay.</summary>
    public static IReadOnlyList<Step> Fewer(IReadOnlyList<Step> film, int most)
    {
        if (film.Count <= most || most < 2) return film;
        int[] kept = [.. Enumerable.Range(0, most).Select(i => (int)Math.Round((double)i * (film.Count - 1) / (most - 1)))];
        return [.. kept.Select((first, i) => film[first] with { Milliseconds = film.Skip(first).Take((i < most - 1 ? kept[i + 1] : film.Count) - first).Sum(step => step.Milliseconds) })];
    }
}
