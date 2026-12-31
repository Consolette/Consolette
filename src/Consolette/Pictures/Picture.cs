using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// A picture: <c>Picture.Load("logo.png").Print()</c>. PNG, JPEG, GIF and BMP files work without any other package. It is as
/// wide as the window, at most one column for every pixel, and transparent parts stay empty. A terminal that can draw real pixels
/// shows them, at most as high as its window. All others get colored blocks, and with only 256 or 16 colors the missing ones are mixed from
/// dots. <see cref="Style"/> always uses characters. A GIF file moves in <see cref="UI.Live(UiComponent, Action)"/>.
/// </summary>
public sealed partial class Picture : UiBlock<Picture>
{
    private PixelData _data;
    private PixelStyle? _style;
    private IReadOnlyList<UiColor>? _palette;
    private int _rows;
    private bool _expand, _gray, _exact;
    private bool? _silhouette, _flat;
    private (int Columns, int Rows)? _box;
    private UiColor _page; // what is seen behind transparent pixels

    // Shrinking a large photo takes a moment, so a picture that is drawn again and again keeps the last result. A moving one has one for each
    // of its pictures, so only the first round takes time.
    private (Look Look, ScreenBuffer?[] Drawn)? _last;
    private TimeSpan? _began;
    private PictureMark? _mark; // the same in a window with real pixels

    /// <summary>Everything that decides how it looks.</summary>
    private readonly record struct Look(int Width, int Height, int Columns, bool Gray, object? Palette, ColorMode Colors, UiTheme Theme, PixelStyle Style, bool IsPlain, int Only, Area Area, UiColor Page);

    /// <summary>A part of the picture, in its own pixels.</summary>
    private readonly record struct Area(double X, double Y, double Width, double Height);

    private Picture(PixelData data) => _data = data;

    /// <summary>Loads a PNG, JPEG, GIF or BMP file. A broken file or another kind of file throws <see cref="InvalidDataException"/>.</summary>
    public static Picture Load(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        byte[] file = File.ReadAllBytes(path);
        try
        {
            return From(file);
        }
        catch (InvalidDataException e)
        {
            throw new InvalidDataException($"Cannot show \"{path}\". {e.Message}", e);
        }
    }

    /// <summary>Reads the content of a PNG, JPEG, GIF or BMP file.</summary>
    public static Picture From(byte[] file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return new Picture(PixelData.Read(file));
    }

    /// <summary>Reads a PNG, JPEG, GIF or BMP file from a stream, for example from a download.</summary>
    public static Picture From(Stream file)
    {
        ArgumentNullException.ThrowIfNull(file);
        using var all = new MemoryStream();
        file.CopyTo(all);
        return From(all.ToArray());
    }

    /// <summary>Makes a picture from a function that gives the color of every pixel. <see cref="UiColor.None"/> is transparent.</summary>
    public static Picture From(int width, int height, Func<int, int, UiColor> pixel)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentNullException.ThrowIfNull(pixel);
        PixelData data = PixelData.Create(width, height);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                UiColor color = pixel(x, y);
                var (r, g, b) = color.ToRgb();
                data.Set(x, y, r, g, b, color.Kind == ColorKind.None ? (byte)0 : (byte)255);
            }
        }

        return new Picture(data);
    }

    /// <summary>The size in pixels, after <see cref="Cut"/> and <see cref="Turn"/>.</summary>
    public (int Width, int Height) Pixels => (_data.Width, _data.Height);

    /// <summary>
    /// True for a GIF file with more than one picture. It moves in <see cref="UI.Live(UiComponent, Action)"/>, everywhere else you see its
    /// first picture.
    /// </summary>
    public bool Moves => _data.Movie is not null;

    /// <summary>Applies a preset from <see cref="PixelStyles"/>.</summary>
    public Picture Style(PixelStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>Sets the largest height in rows. The picture becomes smaller as a whole.</summary>
    public Picture MaxHeight(int rows)
    {
        _rows = Math.Max(1, rows);
        return this;
    }

    /// <summary>Shows only this part, in pixels from the upper left corner.</summary>
    public Picture Cut(int x, int y, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(x);
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(width, _data.Width - x);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(height, _data.Height - y);
        return Changed(_data.Cut(x, y, width, height));
    }

    /// <summary>Turns the picture to the right by 90, 180 or 270 degrees.</summary>
    public Picture Turn(int degrees)
    {
        if (degrees is not (0 or 90 or 180 or 270)) throw new ArgumentOutOfRangeException(nameof(degrees), degrees, "A picture can be turned by 90, 180 or 270 degrees.");
        return Changed(_data.Turn(degrees / 90));
    }

    private Picture Changed(PixelData data)
    {
        (_data, _last, _silhouette, _flat) = (data, null, null, null);
        return this;
    }

    /// <summary>Fills exactly this box, for example a tile: what is too wide or too high is cut off at both sides.</summary>
    public Picture Cover(int columns, int rows)
    {
        _box = (Math.Max(1, columns), Math.Max(1, rows));
        return this;
    }

    /// <summary>Puts a color behind the picture. A black logo with transparent parts is seen in a dark terminal then.</summary>
    public Picture On(UiColor color)
    {
        (_page, _silhouette) = (color, null);
        return this;
    }

    /// <summary>Uses the whole width, also when the picture is smaller.</summary>
    public Picture Expand(bool expand = true)
    {
        _expand = expand;
        return this;
    }

    /// <summary>Shows the picture without colors.</summary>
    public Picture Gray(bool gray = true)
    {
        _gray = gray;
        return this;
    }

    /// <summary>
    /// Uses only these colors and mixes the others from small dots, like a print. Without colors it uses the ones of the theme.
    /// </summary>
    public Picture Dither(params UiColor[] colors)
    {
        ArgumentNullException.ThrowIfNull(colors);
        _palette = [.. colors.Where(c => c.Kind != ColorKind.None)];
        return this;
    }

    /// <summary>
    /// Uses only the colors of an old terminal: 16 or 256. The others are mixed from small dots. Such a terminal gets that without this call;
    /// <see cref="ColorMode.TrueColor"/> never makes dots.
    /// </summary>
    public Picture Dither(ColorMode colors)
    {
        (_palette, _exact) = (ColorsOf(colors), colors == ColorMode.TrueColor);
        return this;
    }

    private static UiColor[]? ColorsOf(ColorMode colors) => colors switch
    {
        ColorMode.Ansi16 => [.. Enumerable.Range(0, 16).Select(i => UiColor.Ansi16((byte)i))],
        ColorMode.Ansi256 => [.. Enumerable.Range(16, 240).Select(i => UiColor.Ansi256((byte)i))], // the first 16 are different in every terminal
        ColorMode.None => [UiColor.Rgb(0, 0, 0), UiColor.Rgb(255, 255, 255)],
        _ => null,
    };

    private protected override bool IsAscii => _style?.Ascii == true;

    private protected override List<Row> Layout(int width, UiTheme theme) => Layout(width, 0, theme);

    private protected override List<Row> Layout(int width, int height, UiTheme theme)
    {
        if (_data.Movie is not { } movie) return Layout(width, height, theme, 0);
        lock (movie) // it has the pixels of one picture only, and a live picture is drawn by its own thread
        {
            (_, _) = (IsSilhouette, IsFlat); // what the first one says is for all
            return Layout(width, height, theme, movie.At(Since(LiveStage.Moment)));
        }
    }

    /// <summary>The time since it began to move. It starts with its first picture, also when it comes later, and after it stood still.</summary>
    private TimeSpan Since(TimeSpan? time)
    {
        if (time is null || _began is null || time < _began) _began = time;
        return (time - _began) ?? default;
    }

    /// <summary>The last picture of a film that was unpacked.</summary>
    internal int Unpacked => _data.Movie?.Shown ?? 0;

    /// <summary>The drawn pictures that are kept in memory.</summary>
    internal int Kept => _last?.Drawn.Length ?? 0;

    private List<Row> Layout(int width, int height, UiTheme theme, int index)
    {
        PixelStyle style = theme.Glyphs == ThemeGlyphs.Ascii ? PixelStyles.Ascii : _style ?? PixelStyles.Fine;
        // Without colors half blocks would all look the same. Letters still show light and dark.
        if (PlainText.IsActive && style.Shape is PixelShape.Half or PixelShape.Fine or PixelShape.Quarter or PixelShape.Block && !IsSilhouette) style = PixelStyles.Letters;
        int rows = height > 0 && _rows > 0 ? Math.Min(height, _rows) : Math.Max(height, _rows);
        int most = height == 0 && _data.Movie is not null ? LiveArea.MostRows : 0;
        if (most > 0) rows = rows > 0 ? Math.Min(rows, most) : most;
        bool isReal = _style is null && style.Shape == PixelShape.Fine;
        if (isReal && index == 0 && Sharp(width, rows, height > 0, theme) is { } sharp) return sharp;
        int highest = rows;
        // The nearest of a few colors would make wide stripes of a sky, so they are mixed from dots. A logo has no stripes, only a few flat colors.
        ColorMode few = PlainText.Colors is ColorMode.Ansi256 or ColorMode.Ansi16 && _palette is null && !_exact && !IsFlat ? PlainText.Colors : ColorMode.TrueColor;
        // A dot has one color, and the finest blocks would mix it with others.
        if (style.Shape == PixelShape.Fine && (few != ColorMode.TrueColor || _palette is not null)) style = PixelStyles.HalfBlocks;
        else if (style.Shape is not (PixelShape.Half or PixelShape.Block or PixelShape.Dot)) few = ColorMode.TrueColor;
        (int columns, int wide, int high) = (0, 0, 0);
        var area = new Area(0, 0, _data.Width, _data.Height);
        if (BoxIn(width, rows) is { } box)
        {
            (int across, int down) = style.Group;
            (wide, high) = (Math.Max(1, box.Columns / style.Columns) * across, box.Rows * down);
            (columns, rows, area) = (box.Columns, box.Rows, Middle(box.Columns, 2 * box.Rows));
        }
        else
        {
            (columns, rows, double across, double down) = PixelMap.Fit(_data.Width, _data.Height, width, rows, _expand, style);
            (wide, high) = (Math.Max(1, (int)Math.Round(_data.Width * across)), Math.Max(1, (int)Math.Round(_data.Height * down)));
        }

        if (most > 0) LiveArea.HasFilm(rows);
        const int MostCells = 2_000_000; // 40 MB: a very long film is unpacked again in every round
        int count = _data.Movie?.Count ?? 1;
        bool keepsAll = (long)columns * rows * count < MostCells;
        var look = new Look(wide, high, columns, _gray, _palette, few, theme, style, PlainText.IsActive, keepsAll ? 0 : index, area, _page);
        if (_last is not { } last || last.Look != look) _last = last = (look, new ScreenBuffer?[keepsAll ? count : 1]);
        if (last.Drawn[keepsAll ? index : 0] is null && _data.Movie is { } movie)
        {
            index = Unpack(movie, index, keepsAll ? last.Drawn : null, columns * rows, Drawn);
            if (!keepsAll) _last = (look with { Only = index }, last.Drawn);
        }

        ScreenBuffer drawn = last.Drawn[keepsAll ? index : 0] ??= Drawn();
        // A film shows its first picture in a window that stands still. A moving one would need too many pixels.
        if (isReal && (_data.Movie is null || LiveStage.Moment is null) && WindowPictures.IsPossible)
        {
            if (!ReferenceEquals(_mark?.Blocks, drawn)) _mark = MarkOf(drawn, highest, theme);
            drawn = _mark!.Marked;
        }

        List<Row> all = RowKit.FromBuffer(drawn);
        if (all.Count > 0 && all[^1].Columns() < columns) all[^1].Pad(columns);
        return all;

        ScreenBuffer Drawn()
        {
            var place = (Math.Max(1, columns / style.Columns) * style.Group.Across, rows * style.Group.Down);
            return Shrink(area, wide, high, place, theme, _palette ?? ColorsOf(few), style.Shape == PixelShape.Fine ? 2 : 12).Draw(style, theme, columns);
        }
    }

    /// <summary>
    /// Unpacks a film up to a picture and says which one was reached. The ones on the way are drawn too, so each one is unpacked only once. When
    /// it is too much work, the film goes on from here and is a bit late: with a jump there would be even more to do the next time, and in the
    /// end it would stand still.
    /// </summary>
    private int Unpack(GifFile movie, int index, ScreenBuffer?[]? keep, int cells, Func<ScreenBuffer> draw)
    {
        const long MostWork = 5_000_000; // about 50 ms, counted in pixels
        long work = 0;
        for (int at = index < movie.Shown ? 0 : Math.Min(movie.Shown + 1, index); ; at++)
        {
            movie.Show(at);
            if (at == index) return at;
            keep?[at] ??= draw();
            work += movie.PixelsOf(at) + (keep is null ? 0 : cells * 256L); // a character is made of 8 × 8 fields, and that takes as long as 256 pixels
            if (work < MostWork) continue;
            TimeSpan now = (LiveStage.Moment - _began) ?? default;
            _began += now - movie.Begin(at, now);
            return at;
        }
    }

    /// <summary>
    /// The picture with real pixels, or null when only characters are possible here. It must be in the window as a whole, so without an area
    /// of its own (<paramref name="fixedHeight"/>) it is at most as high as the window.
    /// </summary>
    private List<Row>? Sharp(int width, int rows, bool fixedHeight, UiTheme theme)
    {
        if (PictureSheet.MostRows is not (> 0 and var most)) return null;
        if (BoxIn(width, rows) is { } box) return box.Rows > most ? null : PictureSheet.Place(box.Columns, box.Rows, (w, h) => Bytes(Middle(w, h), w, h, w, h, theme));
        if (!fixedHeight) rows = rows > 0 ? Math.Min(rows, most) : most;
        (int columns, rows, double across, _) = PixelMap.Fit(_data.Width, _data.Height, width, rows, _expand, PixelStyles.HalfBlocks);
        return PictureSheet.Place(columns, rows, (w, h) => RealPixels(w, h, columns, rows, across, theme));
    }

    /// <summary>The picture for a window with real pixels. <paramref name="blocks"/> have been drawn for at most <paramref name="most"/> rows, 0 for any number.</summary>
    private PictureMark MarkOf(ScreenBuffer blocks, int most, UiTheme theme)
    {
        (int columns, int rows) = (blocks.Width, blocks.Height);
        var print = new PicturePrint();
        lock (_data.Movie ?? (object)_data)
        {
            _data.Movie?.Show(0);
            _data.AddTo(ref print);
        }

        foreach (int number in (ReadOnlySpan<int>)[columns, rows, _box?.Columns ?? 0, _box?.Rows ?? 0, _gray ? 1 : 0, _expand ? 1 : 0, _palette?.Count ?? -1]) print.Add((ulong)number);
        foreach (UiColor color in _palette ?? []) print.Add(color);
        print.Add(_page);
        print.Add(theme);
        double scale = PixelMap.Fit(_data.Width, _data.Height, columns, most, _expand, PixelStyles.HalfBlocks).Across;
        return new PictureMark(blocks, null, print.Value, (w, h) => _box is null ? RealPixels(w, h, columns, rows, scale, theme) : Bytes(Middle(w, h), w, h, w, h, theme));
    }

    /// <summary>
    /// The picture for its place of <paramref name="width"/> × <paramref name="height"/> real pixels. One of its pixels is a
    /// square here too, so the last row of characters can stay empty at the bottom.
    /// </summary>
    private byte[] RealPixels(int width, int height, int columns, int rows, double scale, UiTheme theme)
    {
        double size = scale * Math.Min((double)width / columns, height / (2.0 * rows));
        int wide = Math.Clamp((int)Math.Round(_data.Width * size), 1, width), high = Math.Clamp((int)Math.Round(_data.Height * size), 1, height);
        return Bytes(new Area(0, 0, _data.Width, _data.Height), wide, high, width, height, theme);
    }

    /// <summary>A part of the picture in the upper left corner of its place.</summary>
    private byte[] Bytes(Area area, int wide, int high, int width, int height, UiTheme theme)
    {
        lock (_data.Movie ?? (object)_data)
        {
            _data.Movie?.Show(0);
            return Shrink(area, wide, high, (width, height), theme, _palette, 12).Pixels(width, height);
        }
    }

    /// <summary>The box of <see cref="Cover"/> in this place, or null. In a narrow window it gets smaller as a whole.</summary>
    private (int Columns, int Rows)? BoxIn(int width, int height)
    {
        if (_box is not { } box) return null;
        int columns = Math.Clamp(width, 1, box.Columns), rows = Math.Max(1, (int)Math.Round((double)box.Rows * columns / box.Columns));
        return (columns, height > 0 ? Math.Min(rows, height) : rows);
    }

    /// <summary>The largest part in the middle that has the shape of a box.</summary>
    private Area Middle(double width, double height)
    {
        double scale = Math.Min(_data.Width / width, _data.Height / height);
        (width, height) = (width * scale, height * scale);
        return new Area((_data.Width - width) / 2, (_data.Height - height) / 2, width, height);
    }

    /// <summary>True for a picture with a few colors and nothing between them, such as a logo or a chart. Only its edges are mixed.</summary>
    private bool IsFlat => _flat ??= FindFlat();

    private bool FindFlat()
    {
        const int Few = 16;
        var counts = new Dictionary<int, int>();
        int all = 0, step = Math.Max(1, _data.Width * _data.Height / 10_000);
        for (int i = 0; i < _data.Width * _data.Height; i += step)
        {
            ReadOnlySpan<byte> pixel = _data.Rgba.AsSpan(_data.At(i % _data.Width, i / _data.Width), 4);
            if (pixel[3] < 128) continue;
            int color = pixel[0] << 16 | pixel[1] << 8 | pixel[2];
            counts[color] = counts.GetValueOrDefault(color) + 1;
            all++;
        }

        int[] most = [.. counts.Values];
        Array.Sort(most);
        int flat = 0;
        for (int i = Math.Max(0, most.Length - Few); i < most.Length; i++) flat += most[i];
        return flat >= all * 0.9;
    }

    /// <summary>True for a picture in one brightness, such as a logo: its shape says everything.</summary>
    private bool IsSilhouette => _silhouette ??= FindSilhouette();

    private bool FindSilhouette()
    {
        int least = 255, most = 0, step = Math.Max(1, _data.Width * _data.Height / 10_000);
        bool hasPage = _page.Kind != ColorKind.None;
        var page = _page.ToRgb();
        for (int i = 0; i < _data.Width * _data.Height; i += step)
        {
            ReadOnlySpan<byte> pixel = _data.Rgba.AsSpan(_data.At(i % _data.Width, i / _data.Width), 4);
            bool isEmpty = pixel[3] < 128;
            if (isEmpty && !hasPage) continue;
            var (red, green, blue) = isEmpty ? page : (pixel[0], pixel[1], pixel[2]);
            int light = (red * 54 + green * 183 + blue * 19) >> 8;
            (least, most) = (Math.Min(least, light), Math.Max(most, light));
        }

        return most - least < 40;
    }

    /// <summary>
    /// A part of the picture in another size. Every new pixel is the average of all the old ones it covers, mixed as light and not as
    /// numbers, so thin lines do not disappear and nothing gets darker. For a very large photo <paramref name="most"/> old pixels
    /// beside and below each other are enough. The color behind the picture fills its whole <paramref name="place"/>.
    /// </summary>
    private PixelMap Shrink(Area area, int width, int height, (int Width, int Height) place, UiTheme theme, IReadOnlyList<UiColor>? palette, int most)
    {
        double stepX = area.Width / width, stepY = area.Height / height;
        int skipX = Math.Max(1, (int)(stepX / most)), skipY = Math.Max(1, (int)(stepY / most));
        bool hasPage = _page.Kind != ColorKind.None;
        var map = new PixelMap(hasPage ? Math.Max(width, place.Width) : width, hasPage ? Math.Max(height, place.Height) : height) { Photo = true };
        UiColor page = hasPage ? _page : ScreenText.PageColor(theme);
        var (pageR, pageG, pageB) = page.ToRgb();
        for (int y = 0; y < height; y++)
        {
            double top = area.Y + y * stepY, bottom = Math.Min(_data.Height, top + stepY);
            for (int x = 0; x < width; x++)
            {
                double left = area.X + x * stepX, right = Math.Min(_data.Width, left + stepX);
                double r = 0, g = 0, b = 0, solid = 0, all = 0;
                for (int sy = (int)top; sy < bottom; sy += skipY)
                {
                    double high = Math.Min(sy + 1, bottom) - Math.Max(sy, top);
                    int at = _data.At((int)left, sy), step = _data.At(skipX, 0) - _data.At(0, 0);
                    for (int sx = (int)left; sx < right; sx += skipX, at += step)
                    {
                        double part = high * (Math.Min(sx + 1, right) - Math.Max(sx, left));
                        if (part <= 0) continue;
                        double weight = part * _data.Rgba[at + 3] / 255;
                        r += Gamma.Light[_data.Rgba[at]] * weight;
                        g += Gamma.Light[_data.Rgba[at + 1]] * weight;
                        b += Gamma.Light[_data.Rgba[at + 2]] * weight;
                        solid += weight;
                        all += part;
                    }
                }

                double alpha = all > 0 ? solid / all : 0;
                if (alpha < 0.12 && !hasPage) continue; // stays empty
                if (solid > 0) (r, g, b) = (r / solid, g / solid, b / solid);
                // What is half transparent mixes with the background that the theme is made for.
                double rest = alpha > (hasPage ? 0.999 : 0.97) ? 0 : 1 - alpha;
                r = r * (1 - rest) + Gamma.Light[pageR] * rest;
                g = g * (1 - rest) + Gamma.Light[pageG] * rest;
                b = b * (1 - rest) + Gamma.Light[pageB] * rest;
                map[x, y] = Mixed(r, g, b);
            }
        }

        if (hasPage)
        {
            UiColor rest = Mixed(Gamma.Light[pageR], Gamma.Light[pageG], Gamma.Light[pageB]);
            for (int y = 0; y < map.Height; y++)
            {
                for (int x = y < height ? width : 0; x < map.Width; x++) map[x, y] = rest;
            }
        }

        if (palette is not null) map.Reduce(palette.Count > 0 ? palette : [page, theme.Text, theme.Muted, .. theme.Series]);
        return map;

        UiColor Mixed(double r, double g, double b)
        {
            if (_gray) r = g = b = 0.2126 * r + 0.7152 * g + 0.0722 * b;
            return UiColor.Rgb(Gamma.Number(r), Gamma.Number(g), Gamma.Number(b));
        }
    }
}
