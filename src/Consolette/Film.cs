using System.Text;
using System.Text.Json;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The output of a program while it moves: <c>UI.Film(() => UI.Progress("Copying", 40, Copy)).Save("demo.svg")</c>. The file plays by
/// itself, for example in the README of a project. Make it with <see cref="UI.Film(Action, Action{UiKeys}, int, int)"/>.
/// </summary>
public sealed class Film
{
    /// <summary>The last picture stays this long before the film begins again.</summary>
    private const double Rest = 3;

    private readonly (TimeSpan At, Recording Window)[] _pictures;
    private readonly (TimeSpan At, string Codes)[] _written;
    private readonly TimeSpan _length;
    private readonly (int Width, int Height) _size;
    private double _speed = 1;

    internal Film((TimeSpan At, Recording Window)[] pictures, (TimeSpan At, string Codes)[] written, TimeSpan length, (int Width, int Height) size) =>
        (_pictures, _written, _length, _size) = (pictures, written, length, size);

    /// <summary>How long the film plays.</summary>
    public TimeSpan Length => _length / _speed;

    /// <summary>Plays the film faster, or slower with a number below 1: <c>.Speed(2)</c>.</summary>
    public Film Speed(double times)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(times);
        _speed = times;
        return this;
    }

    /// <summary>The picture at this second, for a check or as a picture that stands still. After the end it is the last one.</summary>
    public Recording At(double second)
    {
        Recording window = new(ScreenBuffer.Create(_size.Width, 0));
        foreach ((TimeSpan at, Recording picture) in _pictures)
        {
            if (at.TotalSeconds / _speed > second) break;
            window = picture;
        }

        return window;
    }

    /// <summary>
    /// The film as an SVG picture in the colors of the current theme. It plays by itself and again and again, without a script. A title
    /// adds a title bar. For readers who want no movement it is the last picture.
    /// </summary>
    public string ToSvg(StyledLine? title = null) =>
        ScreenText.Film([.. _pictures.Select(picture => (picture.At.TotalSeconds / _speed, picture.Window.Picture))], Length.TotalSeconds + Rest, _size.Width, ThemeManager.Current, title?.PlainText);

    /// <summary>The film as text with times, for players of terminal recordings (.cast, version 2).</summary>
    public string ToCast(StyledLine? title = null)
    {
        var cast = new StringBuilder();
        Line(json =>
        {
            json.WriteStartObject();
            json.WriteNumber("version", 2);
            json.WriteNumber("width", _size.Width);
            json.WriteNumber("height", _size.Height);
            if (title is { IsEmpty: false }) json.WriteString("title", title.PlainText);
            json.WriteEndObject();
        });
        foreach ((TimeSpan at, string codes) in _written)
        {
            Line(json =>
            {
                json.WriteStartArray();
                json.WriteNumberValue(Math.Round(at.TotalSeconds / _speed, 3));
                json.WriteStringValue("o");
                json.WriteStringValue(codes);
                json.WriteEndArray();
            });
        }

        return cast.ToString();

        void Line(Action<Utf8JsonWriter> write)
        {
            using var bytes = new MemoryStream();
            using (var json = new Utf8JsonWriter(bytes)) write(json);
            cast.Append(Encoding.UTF8.GetString(bytes.GetBuffer(), 0, (int)bytes.Length)).Append('\n');
        }
    }

    /// <summary>Saves the film as <c>.svg</c>, a picture that plays by itself, or as <c>.cast</c> for players of terminal recordings.</summary>
    public void Save(string path, StyledLine? title = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        string content = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".svg" => ToSvg(title),
            ".cast" => ToCast(title),
            var other => throw new ArgumentException($"Cannot save a film as \"{other}\". Use .svg or .cast. A picture that stands still is .At(second).Save(\"…\").", nameof(path)),
        };
        if (Path.GetDirectoryName(path) is { Length: > 0 } folder) Directory.CreateDirectory(folder);
        File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    /// <summary>The text of the last picture.</summary>
    public override string ToString() => At(double.MaxValue).Text;
}
