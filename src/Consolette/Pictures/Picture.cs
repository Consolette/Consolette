namespace Consolette;

/// <summary>
/// A picture: <c>Picture.Load("logo.png").Print()</c>. PNG and BMP files work without any other package. It is as wide as
/// the window, at most one column for every pixel, and transparent parts stay empty. A terminal that can draw real pixels
/// shows them, all others get colored blocks of the same size. <see cref="Style"/> always uses characters.
/// </summary>
public sealed partial class Picture : UiBlock<Picture>
{
    private readonly PixelData _data;
    private PixelStyle? _style;
    private IReadOnlyList<UiColor>? _palette;
    private int _rows;
    private bool _expand, _gray;
    private bool? _silhouette;

    // Shrinking a large photo takes a moment, so a picture that is drawn again and again keeps the last result.
    private (int Width, int Height, bool Gray, object? Palette, UiTheme Theme, PixelMap Map)? _last;

    private Picture(PixelData data) => _data = data;

    /// <summary>Loads a PNG or BMP file. A broken file or another kind of file throws <see cref="InvalidDataException"/>.</summary>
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

    /// <summary>Reads the content of a PNG or BMP file.</summary>
    public static Picture From(byte[] file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return new Picture(PixelData.Read(file));
    }

    /// <summary>Reads a PNG or BMP file from a stream, for example from a download.</summary>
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

    /// <summary>The size of the file in pixels.</summary>
    public (int Width, int Height) Pixels => (_data.Width, _data.Height);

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

    /// <summary>Uses only the colors of an old terminal: 16 or 256. The others are mixed from small dots.</summary>
    public Picture Dither(ColorMode colors)
    {
        _palette = colors switch
        {
            ColorMode.Ansi16 => [.. Enumerable.Range(0, 16).Select(i => UiColor.Ansi16((byte)i))],
            ColorMode.Ansi256 => [.. Enumerable.Range(16, 240).Select(i => UiColor.Ansi256((byte)i))],
            ColorMode.None => [UiColor.Rgb(0, 0, 0), UiColor.Rgb(255, 255, 255)],
            _ => null,
        };
        return this;
    }

    private protected override bool IsAscii => _style?.Ascii == true;

    private protected override List<Row> Layout(int width, UiTheme theme) => Layout(width, 0, theme);

    private protected override List<Row> Layout(int width, int height, UiTheme theme)
    {
        PixelStyle style = theme.Glyphs == ThemeGlyphs.Ascii ? PixelStyles.Ascii : _style ?? PixelStyles.HalfBlocks;
        // Without colors half blocks would all look the same. Letters still show light and dark.
        if (PlainText.IsActive && style.Shape is PixelShape.Half or PixelShape.Quarter or PixelShape.Block && !IsSilhouette) style = PixelStyles.Letters;
        int rows = height > 0 && _rows > 0 ? Math.Min(height, _rows) : Math.Max(height, _rows);
        (int columns, rows, double across, double down) = PixelMap.Fit(_data.Width, _data.Height, width, rows, _expand, style);
        if (_style is null && style.Shape == PixelShape.Half && PictureSheet.Place(columns, rows, (w, h) => RealPixels(w, h, columns, rows, across, theme)) is { } sharp) return sharp;
        int wide = Math.Max(1, (int)Math.Round(_data.Width * across)), high = Math.Max(1, (int)Math.Round(_data.Height * down));
        PixelMap map = _last is { } last && last.Width == wide && last.Height == high && last.Gray == _gray
            && ReferenceEquals(last.Palette, _palette) && ReferenceEquals(last.Theme, theme) ? last.Map : Shrink(wide, high, theme);
        _last = (wide, high, _gray, _palette, theme, map);
        List<Row> all = RowKit.FromBuffer(map.Draw(style, theme, columns));
        if (all.Count > 0 && all[^1].Columns() < columns) all[^1].Pad(columns);
        return all;
    }

    /// <summary>
    /// The picture for its place of <paramref name="width"/> × <paramref name="height"/> real pixels. One of its pixels is a
    /// square here too, so the last row of characters can stay empty at the bottom.
    /// </summary>
    private byte[] RealPixels(int width, int height, int columns, int rows, double scale, UiTheme theme)
    {
        double size = scale * Math.Min((double)width / columns, height / (2.0 * rows));
        int wide = Math.Clamp((int)Math.Round(_data.Width * size), 1, width), high = Math.Clamp((int)Math.Round(_data.Height * size), 1, height);
        return Shrink(wide, high, theme).Pixels(width, height);
    }

    /// <summary>True for a picture in one brightness, such as a logo: its shape says everything.</summary>
    private bool IsSilhouette => _silhouette ??= FindSilhouette();

    private bool FindSilhouette()
    {
        int least = 255, most = 0, step = Math.Max(1, _data.Width * _data.Height / 10_000);
        for (int i = 0; i < _data.Width * _data.Height; i += step)
        {
            ReadOnlySpan<byte> pixel = _data.Rgba.AsSpan(i * 4, 4);
            if (pixel[3] < 128) continue;
            int light = (pixel[0] * 54 + pixel[1] * 183 + pixel[2] * 19) >> 8;
            (least, most) = (Math.Min(least, light), Math.Max(most, light));
        }

        return most - least < 40;
    }

    /// <summary>
    /// The picture in another size. Every new pixel is the average of all the old ones it covers, mixed as light and not as
    /// numbers, so thin lines do not disappear and nothing gets darker.
    /// </summary>
    private PixelMap Shrink(int width, int height, UiTheme theme)
    {
        var map = new PixelMap(width, height) { Photo = true };
        double stepX = (double)_data.Width / width, stepY = (double)_data.Height / height;
        // For a very large photo 12 × 12 of the old pixels are enough.
        int skipX = Math.Max(1, (int)(stepX / 12)), skipY = Math.Max(1, (int)(stepY / 12));
        UiColor page = Rendering.ScreenText.PageColor(theme);
        var (pageR, pageG, pageB) = page.ToRgb();
        for (int y = 0; y < height; y++)
        {
            double top = y * stepY, bottom = Math.Min(_data.Height, top + stepY);
            for (int x = 0; x < width; x++)
            {
                double left = x * stepX, right = Math.Min(_data.Width, left + stepX);
                double r = 0, g = 0, b = 0, solid = 0, all = 0;
                for (int sy = (int)top; sy < bottom; sy += skipY)
                {
                    double high = Math.Min(sy + 1, bottom) - Math.Max(sy, top);
                    for (int sx = (int)left; sx < right; sx += skipX)
                    {
                        double part = high * (Math.Min(sx + 1, right) - Math.Max(sx, left));
                        if (part <= 0) continue;
                        int at = (sy * _data.Width + sx) * 4;
                        double weight = part * _data.Rgba[at + 3] / 255;
                        r += Light[_data.Rgba[at]] * weight;
                        g += Light[_data.Rgba[at + 1]] * weight;
                        b += Light[_data.Rgba[at + 2]] * weight;
                        solid += weight;
                        all += part;
                    }
                }

                double alpha = all > 0 ? solid / all : 0;
                if (alpha < 0.12) continue; // stays empty
                (r, g, b) = (r / solid, g / solid, b / solid);
                // What is half transparent mixes with the background that the theme is made for.
                double rest = alpha > 0.97 ? 0 : 1 - alpha;
                r = r * (1 - rest) + Light[pageR] * rest;
                g = g * (1 - rest) + Light[pageG] * rest;
                b = b * (1 - rest) + Light[pageB] * rest;
                if (_gray) r = g = b = 0.2126 * r + 0.7152 * g + 0.0722 * b;
                map[x, y] = UiColor.Rgb(Number(r), Number(g), Number(b));
            }
        }

        if (_palette is not null) map.Reduce(_palette.Count > 0 ? _palette : [page, theme.Text, theme.Muted, .. theme.Series]);
        return map;
    }

    private static readonly double[] Light = [.. Enumerable.Range(0, 256).Select(v => v <= 10 ? v / 255.0 / 12.92 : Math.Pow((v / 255.0 + 0.055) / 1.055, 2.4))];

    // The way back from light to a number, from a table: this runs three times for every pixel.
    private static readonly byte[] Numbers = [.. Enumerable.Range(0, 4097).Select(i =>
    {
        double light = i / 4096.0;
        return (byte)Math.Round(255 * (light <= 0.0031308 ? light * 12.92 : 1.055 * Math.Pow(light, 1 / 2.4) - 0.055));
    })];

    private static byte Number(double light)
    {
        // Dark colors are close together, so they are not rounded in the table.
        if (light < 0.02) return (byte)Math.Round(255 * (light <= 0.0031308 ? light * 12.92 : 1.055 * Math.Pow(light, 1 / 2.4) - 0.055));
        return Numbers[(int)Math.Round(Math.Clamp(light, 0, 1) * 4096)];
    }
}
