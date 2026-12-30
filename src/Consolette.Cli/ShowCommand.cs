using System.Runtime.InteropServices;
using System.Text;

namespace Consolette.Cli;

/// <summary>
/// One word for everything: <c>docker ps | cui show</c>. What it does not know, what is too long or too slow goes on as it came, and so does
/// everything when nobody looks at it. So this command can stand behind any other one.
/// </summary>
internal static class ShowCommand
{
    /// <summary>More than this nobody reads as a table, and it would need much memory.</summary>
    private const int Most = 1_000_000;

    /// <summary>So long the rest may take after the first letter. JSON is not cut in the middle, so it gets more.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(2);

    public static void Add(UiCommand cui) => cui.AddCommand("show", "Finds out what it gets and shows it in the right way", c => c
        .Argument<string?>("file", "The file; without it the pipe", null).File()
        .Do(Show)
        .Example("docker ps | cui show", "Columns, CSV and lists in JSON become a table")
        .Example("curl -s https://api.github.com/users/dotnet | cui show", "Other JSON gets colors, and a patch too")
        .Example("cui show README.md", "Markdown, source code and pictures by the name of the file")
        .About("Every other text stays as it is, and so does everything in a pipe or a file. With --width or --color always it is drawn there too."));

    private static int Show(string? file)
    {
        bool isPipe = file is null or "-";
        if (isPipe && !Pipe.IsThere) throw Source.Missing();
        if (!isPipe && Program.IsSeen && ShowFile(file!)) return 0;

        // The first Ctrl+C is for the program before the pipe: what it says at its end is still shown. The second one ends this program too.
        bool pressed = false;
        using PosixSignalRegistration? signal = isPipe ? PosixSignalRegistration.Create(PosixSignal.SIGINT, one => (one.Cancel, pressed) = (!pressed, true)) : null;
        using Stream input = isPipe ? Pipe.Open() : File.OpenRead(Source.Readable(file!));
        NextProgram? next = NextProgram.Find();
        Stream? output = next is null ? Console.OpenStandardOutput() : null;
        if (!isPipe || !Program.IsSeen) PassOn(input, Write);
        else if (Take(input, Write, Patience) is { } all)
        {
            if (KnownText.Find(Encoding.UTF8.GetString(all), Program.Width) is { } known) Program.Print(known);
            else Write(all);
        }

        return next is { HasEnded: true } ? NextProgram.EndedCode : 0;

        bool Write(ReadOnlySpan<byte> bytes)
        {
            if (next is not null) return next.Write(bytes);
            output!.Write(bytes);
            output.Flush();
            return true;
        }
    }

    /// <summary>Passes bytes on. False when nobody reads them any more.</summary>
    internal delegate bool Writer(ReadOnlySpan<byte> bytes);

    /// <summary>
    /// The whole text, as long as it can be something that is known. Else it goes on as it comes, and the answer is null.
    /// </summary>
    internal static byte[]? Take(Stream input, Writer write, TimeSpan patience)
    {
        var all = new MemoryStream();
        var part = new byte[32 * 1024];
        long end = 0; // the time begins with the first letter: a server may think as long as it wants
        bool isLong = false;
        while (true)
        {
            // Nobody can wait for a pipe and for the time, so another thread reads.
            Task<int> next = Task.Run(() => input.Read(part));
            while (!next.Wait(all.Length == 0 ? -1 : (int)Math.Max(0, end - Environment.TickCount64)))
            {
                if (isLong || KnownText.JsonSoFar(Text(all)) != KnownText.JsonPart.Open)
                {
                    if (write(Text(all)) && next.GetAwaiter().GetResult() is > 0 and int late && write(part.AsSpan(0, late))) PassOn(input, write);
                    return null;
                }

                (isLong, end) = (true, end + (long)(patience.TotalMilliseconds * 9));
            }

            int length = next.GetAwaiter().GetResult();
            if (length == 0) return all.ToArray();
            if (all.Length == 0) end = Environment.TickCount64 + (long)patience.TotalMilliseconds;
            all.Write(part, 0, length);
            if (all.Length <= Most && !IsOnlyText(Text(all))) continue;
            if (write(Text(all))) PassOn(input, write);
            return null;
        }

        static ReadOnlySpan<byte> Text(MemoryStream all) => all.GetBuffer().AsSpan(0, (int)all.Length);
    }

    /// <summary>True when the first line is there and is no beginning of something that is known.</summary>
    private static bool IsOnlyText(ReadOnlySpan<byte> text)
    {
        text = text.TrimStart(" \t\r\n"u8);
        int end = text.IndexOf((byte)'\n');
        return end >= 0 && !KnownText.MayBegin(Encoding.UTF8.GetString(text[..end]));
    }

    private static void PassOn(Stream input, Writer write)
    {
        var part = new byte[32 * 1024];
        while (input.Read(part) is > 0 and int length && write(part.AsSpan(0, length)))
        {
        }
    }

    /// <summary>Shows a file: its name says what it is, and else its text. False when it is only text.</summary>
    private static bool ShowFile(string file)
    {
        string name = Path.GetFileName(file), end = Path.GetExtension(file).ToLowerInvariant();
        if (end is ".png" or ".jpg" or ".jpeg" or ".gif" or ".bmp")
        {
            CodeCommands.ShowPicture(file);
            return true;
        }

        if (new FileInfo(Source.Readable(file)).Length > Most) return false;
        string text = Source.Read(file, File.ReadAllText);
        UiComponent? code = CodeLanguages.Has(name) ? new CodeBlock(text, name) : null;
        UiComponent? known = end switch
        {
            ".md" or ".markdown" => new Markdown(text).Style(MarkdownStyles.Page),
            ".csv" or ".tsv" => KnownText.Find(text, Program.Width, isTable: true),
            ".json" or ".jsonl" or ".ndjson" or ".diff" or ".patch" => KnownText.Find(text, Program.Width) ?? code,
            _ => code ?? KnownText.Find(text, Program.Width),
        };
        if (known is not null) Program.Print(known);
        return known is not null;
    }
}
