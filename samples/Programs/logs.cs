#:package Consolette@*

// Shows a log and stays at its end. The key / filters, Enter shows an entry with all its lines, End follows again.
//   dotnet run logs.cs app.log
//   some-program | dotnet run logs.cs

using System.Text.RegularExpressions;
using Consolette;

UI.CatchErrors();
if (args.Length == 0 ? !Console.IsInputRedirected : !File.Exists(args[0]))
{
    UI.Error(args.Length == 0 ? "Which log? For example: dotnet run logs.cs app.log" : $"There is no file {args[0]}");
    return 1;
}

StreamReader log = Open();
string open = ""; // the text of the last entry, which may go on
Entry? last = null;

var table = new DataGrid<Entry>(args.Length == 0 ? "Log" : Path.GetFileName(args[0]), [])
    .Column("Time", entry => entry.Time)
    .Column("Level", entry => entry.Level, level => level
        .ToneWhen(entry => entry.IsOneOf(Entry.Errors), Tone.Error)
        .ToneWhen(entry => entry.IsOneOf(Entry.Warnings), Tone.Warning))
    .Column("Text", entry => entry.Text)
    .WhenEmpty("Nothing yet")
    .Follow();

if (UI.Terminal.IsInteractive) new Thread(Read) { IsBackground = true }.Start();
else Read(); // nobody looks, for example in a pipe, so the table gets what is there now
table.Browse();
return 0;

StreamReader Open() => new(args.Length == 0
    ? Console.OpenStandardInput()
    : File.Open(args[0], FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));

void Read()
{
    var letters = new char[1_000_000];
    while (true)
    {
        int count = log.Read(letters, 0, letters.Length);
        if (count > 0) Show(new string(letters, 0, count));
        else if (args.Length == 0 || !UI.Terminal.IsInteractive) return;
        else if (new FileInfo(args[0]) is { Exists: true } file && file.Length < log.BaseStream.Position)
        {
            (log, open, last) = (Open(), "", null); // somebody has begun the file anew
            table.Replace();
        }
        else Thread.Sleep(200); // until somebody writes more
    }
}

// What has come is read together with the last entry, because its other lines may only come now.
void Show(string more)
{
    string[] texts = Entry.Split(open + more);
    bool goesOn = texts[0] != open;
    if (goesOn && last is not null) table.Remove(last);
    Entry[] entries = [.. texts.Skip(goesOn ? 0 : 1).Select(Entry.Of)];
    table.Add(entries);
    (open, last) = (texts[^1], entries.LastOrDefault(last));
}

// "2026-12-31 14:05:22 [WRN] The bank is slow" has a time, a level and a text.
sealed class Entry(string time, string level, string text)
{
    public const string Errors = "fatal|ftl|critical|crit|error|err|fail", Warnings = "warning|warn|wrn";
    const string Levels = $@"({Errors}|{Warnings}|information|info|inf|debug|dbg|verbose|vrb|trace|trc)\b";
    const string Clock = @"(\d[\d/T -]*)?\d\d:\d\d:\d\d[\d.,]*(Z| ?[+-]\d\d:?\d\d)?", Signs = @"[\[(<|]*";

    public string Time => time;
    public string Level => level;
    public string Text => text;

    public bool IsOneOf(string levels) => levels.Split('|').Contains(level.ToLowerInvariant());

    // An entry begins with a time, or in a log without times with any letter. Other lines belong to the one before.
    public static string[] Split(string text)
    {
        string start = Regex.IsMatch(text, $@"(^|\n){Signs}{Clock}") ? Signs + Clock : @"\S";
        return Regex.Split(text, $@"(?<=\n)(?={start})", RegexOptions.ExplicitCapture);
    }

    public static Entry Of(string text) => new(Cut(ref text, Clock), Cut(ref text, Levels), text.Trim());

    // Takes this from the start of the text, and the signs around it.
    static string Cut(ref string text, string what)
    {
        Match found = Regex.Match(text, $@"^{Signs}(?<it>{what})[\])>|:\s-]*", RegexOptions.IgnoreCase);
        text = text[found.Length..];
        return found.Groups["it"].Value;
    }
}
