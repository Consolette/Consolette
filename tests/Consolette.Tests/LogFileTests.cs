using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace Consolette.Tests;

/// <summary>Several writers and one file, and what stands in its lines.</summary>
public sealed class LogFileTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("consolette-append-").FullName;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
            // A log keeps its file open until the program ends, and an old Windows does not delete a folder with such a file.
        }
    }

    private static string[] Read(string file)
    {
        using var reader = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
        return reader.ReadToEnd().TrimEnd().Split('\n', StringSplitOptions.TrimEntries);
    }

    [Fact]
    public void Several_logs_write_into_one_file_and_no_line_is_lost()
    {
        string file = Path.Combine(_folder, "app.log");
        File.WriteAllText(file, "before\n");
        Parallel.For(0, 4, new ParallelOptions { MaxDegreeOfParallelism = 4 }, writer =>
        {
            UiLog log = UI.Log.Copy().Level(LogKind.Error).AlsoTo(file);
            for (int i = 0; i < 1000; i++) log.Info($"writer {writer} line {i}");
        });
        string[] lines = Read(file);
        Assert.Equal("before", lines[0]);
        Assert.Equal(4001, lines.Length);
        for (int writer = 0; writer < 4; writer++) // nobody waits for the others, but the lines of one log keep their order
            Assert.Equal(Enumerable.Range(0, 1000).Select(i => $"writer {writer} line {i}"), lines.Where(line => line.Contains($"writer {writer} ")).Select(line => line[line.IndexOf("writer", StringComparison.Ordinal)..]));
    }

    [Fact]
    public void A_file_that_was_emptied_goes_on_at_its_start()
    {
        string file = Path.Combine(_folder, "short.log");
        UiLog log = UI.Log.Copy().Level(LogKind.Error).AlsoTo(file);
        log.Info("one");
        using (var other = new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete)) other.SetLength(0);
        log.Info("two");
        Assert.EndsWith("two", Assert.Single(Read(file)), StringComparison.Ordinal);
    }

    [Fact]
    public void A_file_that_cannot_be_opened_says_why()
    {
        Assert.ThrowsAny<Exception>(() => UI.Log.Copy().AlsoTo(_folder));
    }

    [Fact]
    public void Names_with_values_stay_together()
    {
        var values = new Dictionary<string, object?> { ["a"] = 1, ["b \"x\""] = new[] { 1.5, 2 }, ["c"] = new Dictionary<int, string> { [7] = "seven" } };
        var screen = MemoryScreen.Pipe();
        screen.Run(() => UI.Log.Copy().Style(LogStyles.Json).Info("x", ("tags", values), ("node", new JsonObject { ["n"] = 1 }), ("empty", new Dictionary<string, int>())));
        JsonElement line = JsonDocument.Parse(screen.Text).RootElement;
        Assert.Equal("{\"a\":1,\"b \\\"x\\\"\":[1.5,2],\"c\":{\"7\":\"seven\"}}", line.GetProperty("tags").GetRawText());
        Assert.Equal(1, line.GetProperty("node").GetProperty("n").GetInt32());
        Assert.Equal("{}", line.GetProperty("empty").GetRawText());
        Assert.Equal("a: 1, b: 2", UI.Text(new Dictionary<string, int> { ["a"] = 1, ["b"] = 2 }));
    }

    private sealed class BrokenException(string text) : Exception(text)
    {
        public override string Message => throw new NotSupportedException();
    }

    [Fact]
    public void An_error_without_a_message_is_still_shown()
    {
        string text = new ExceptionView(new BrokenException("x")).ToText(60);
        Assert.Contains("BrokenException", text, StringComparison.Ordinal);
        Assert.Contains("(no message: it throws NotSupportedException)", text, StringComparison.Ordinal);
        Assert.Contains("BrokenException", new ExceptionView(new AggregateException(new BrokenException("x"))).ToText(60), StringComparison.Ordinal);
        foreach (LogStyle style in LogStyles.All)
        {
            var view = new LogView().Style(style);
            view.Log.Error("Not saved", new BrokenException("x"));
            Assert.Contains("no message", view.ToText(300), StringComparison.Ordinal);
        }
    }
}
