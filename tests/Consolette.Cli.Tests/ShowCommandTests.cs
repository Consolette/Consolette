using System.Collections.Concurrent;
using System.Text;
using Consolette.Cli;

namespace Consolette.Cli.Tests;

/// <summary>
/// The command <c>cui show</c>: what it waits for, and what it does with files. That a text stays as it is on the terminal and in a pipe is
/// checked in real shells, in tests/shell.
/// </summary>
public class ShowCommandTests
{
    /// <summary>A program that writes something, waits and writes again. It ends when nobody has more for it.</summary>
    private sealed class Source : Stream
    {
        private readonly BlockingCollection<byte[]> _parts = [];

        public int Reads { get; private set; }

        public Source Send(string text)
        {
            _parts.Add(Encoding.UTF8.GetBytes(text));
            return this;
        }

        public Source End()
        {
            _parts.CompleteAdding();
            return this;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            Reads++;
            if (!_parts.TryTake(out byte[]? part, Timeout.Infinite)) return 0;
            part.CopyTo(buffer, offset);
            return part.Length;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    /// <summary>The terminal behind the command. A test can wait until something is there.</summary>
    private sealed class Screen
    {
        private readonly BlockingCollection<string> _parts = [];

        public string Text { get; private set; } = "";

        public bool Write(ReadOnlySpan<byte> bytes)
        {
            _parts.Add(Encoding.UTF8.GetString(bytes));
            return true;
        }

        public string WaitFor(string text)
        {
            while (!Text.Contains(text, StringComparison.Ordinal))
            {
                Assert.True(_parts.TryTake(out string? part, TimeSpan.FromSeconds(30)), $"\"{text}\" never came");
                Text += part;
            }

            return Text;
        }

        public string All()
        {
            while (_parts.TryTake(out string? part)) Text += part;
            return Text;
        }
    }

    private static readonly TimeSpan Forever = TimeSpan.FromHours(1), Short = TimeSpan.FromMilliseconds(200);

    private static string? Take(Stream source, Screen screen, TimeSpan patience) =>
        ShowCommand.Take(source, screen.Write, patience) is { } all ? Encoding.UTF8.GetString(all) : null;

    [Fact]
    public void A_text_that_can_be_a_table_is_taken_as_a_whole()
    {
        var screen = new Screen();
        Assert.Equal("NAME  SIZE\nweb   12\n", Take(new Source().Send("NAME  SI").Send("ZE\nweb ").Send("  12\n").End(), screen, Forever));
        Assert.Equal("", screen.All());
    }

    [Fact]
    public void Nothing_is_nothing() => Assert.Equal("", Take(new Source().End(), new Screen(), Forever));

    [Fact]
    public async Task A_text_that_is_no_table_comes_without_waiting()
    {
        var screen = new Screen();
        var ping = new Source().Send("PING london (10.0.0.1): 56 data bytes\n");
        Task<string?> taken = Task.Run(() => Take(ping, screen, Forever));
        screen.WaitFor("56 data bytes\n"); // the program still runs
        ping.Send("64 bytes from 10.0.0.1: icmp_seq=0\n");
        screen.WaitFor("icmp_seq=0\n");
        ping.Send("the end, without a last line").End();
        Assert.Null(await taken);
        Assert.Equal("PING london (10.0.0.1): 56 data bytes\n64 bytes from 10.0.0.1: icmp_seq=0\nthe end, without a last line", screen.All());
    }

    [Fact]
    public async Task What_could_be_a_table_does_not_wait_forever()
    {
        var screen = new Screen();
        var log = new Source().Send("NAME  STATE\nweb   started\n");
        Task<string?> taken = Task.Run(() => Take(log, screen, Short));
        screen.WaitFor("started\n");
        log.Send("db    started\n").End();
        Assert.Null(await taken);
        Assert.Equal("NAME  STATE\nweb   started\ndb    started\n", screen.All());
    }

    [Fact]
    public async Task The_time_begins_with_the_first_letter()
    {
        var server = new Source();
        var screen = new Screen();
        Task<string?> taken = Task.Run(() => Take(server, screen, Short));
        await Task.Delay(3 * Short);
        server.Send("name,town\nAnn,London\n").End();
        Assert.Equal("name,town\nAnn,London\n", await taken);
        Assert.Equal("", screen.All());
    }

    [Fact]
    public async Task Json_is_not_cut_in_the_middle()
    {
        var server = new Source().Send("[{\"name\":\"web\"},");
        var screen = new Screen();
        Task<string?> taken = Task.Run(() => Take(server, screen, TimeSpan.FromSeconds(1)));
        await Task.Delay(TimeSpan.FromSeconds(2)); // a table would be given up by now
        server.Send("{\"name\":\"db\"}]").End();
        Assert.Equal("[{\"name\":\"web\"},{\"name\":\"db\"}]", await taken);
        Assert.Equal("", screen.All());
    }

    [Fact]
    public async Task Json_without_an_end_comes_in_the_end()
    {
        var server = new Source().Send("[{\"name\":\"web\"},");
        var screen = new Screen();
        Task<string?> taken = Task.Run(() => Take(server, screen, TimeSpan.FromMilliseconds(20)));
        Assert.Equal("[{\"name\":\"web\"},", screen.WaitFor("web\"},"));
        server.End();
        Assert.Null(await taken);
    }

    [Fact]
    public void A_very_long_text_goes_on_as_it_is()
    {
        string line = "web   " + new string('x', 993) + "\n", all = "NAME  TEXT\n" + string.Concat(Enumerable.Repeat(line, 1200));
        var source = new Source();
        foreach (char[] part in all.Chunk(20_000)) source.Send(new string(part));
        var screen = new Screen();
        Assert.Null(Take(source.End(), screen, Forever));
        Assert.True(all == screen.All(), "Something is missing or changed");
    }

    [Fact]
    public void Nobody_reads_on_when_the_next_program_has_ended()
    {
        var source = new Source().Send("no table\n").Send("two\n").Send("three\n").End();
        Assert.Null(ShowCommand.Take(source, _ => false, Forever));
        Assert.Equal(1, source.Reads);
    }

    // ------------------------------------------------------------------ files

    private static string Show(string name, string text) => Cui.File(text, file => Cui.Run("show", file, "--width", "60"), name).ReplaceLineEndings("\n").TrimEnd();

    [Fact]
    public void A_file_becomes_what_its_name_says()
    {
        Assert.Equal("""
            name  town
            ────────────
            Ann   London
            """, Show("people.csv", "name,town\nAnn,London\n"));
        Assert.Equal("""
            name  town
            ────────────
            Ann   London
            """, Show("people.tsv", "name\ttown\nAnn\tLondon\n"));
        Assert.Equal("""
            NAME  SIZE
            ──────────
            web     12
            """, Show("servers.txt", "NAME  SIZE\nweb   12\n"));
        Assert.DoesNotContain("**", Show("README.md", "# Hello\n\nThis is **Ann**.\n"));
        Assert.Contains("│ int a = 5; │", Show("Program.cs", "int a = 5;\n"));
        Assert.Contains("hello Evan", Show("hello.patch", "--- a/hello.txt\n+++ b/hello.txt\n@@ -1 +1 @@\n-hello Ann\n+hello Evan\n"));
    }

    [Theory]
    [InlineData("people.csv", "name,town\nAnn,London\n", "table --file")]
    [InlineData("people.json", "{\"name\": \"Ann\", \"town\": {\"name\": \"London\"}}", "json")]
    [InlineData("README.md", "# Hello\n\nThis is **Ann**.\n\n- one\n- two\n", "markdown")]
    [InlineData("Program.cs", "int a = 5;\n", "code")]
    public void It_looks_the_same_as_with_the_command_for_it(string name, string text, string command) =>
        Assert.Equal(Cui.File(text, file => Cui.Run([.. command.Split(' '), file, "--width", "60"]), name), Cui.File(text, file => Cui.Run("show", file, "--width", "60"), name));

    [Fact]
    public void Json_in_a_file_is_a_table_or_a_tree_or_code()
    {
        Assert.Equal("""
            name  town
            ────────────
            Ann   London
            """, Show("people.json", """[{"name": "Ann", "town": "London"}]"""));
        Assert.Contains("\"name\": \"London\"", Show("people.json", """[{"name": "Ann", "town": {"name": "London"}}]"""));
        Assert.Contains("// my theme", Show("settings.json", "{\n  // my theme\n  \"theme\": \"Nord\"\n}\n"));
    }

    [Fact]
    public void A_picture_is_shown_too()
    {
        string picture = Path.Combine(Folder(), "docs", "images", "icon.png");
        Assert.Equal(Cui.Run("picture", picture, "--width", "20"), Cui.Run("show", picture, "--width", "20"));

        static string Folder()
        {
            string folder = AppContext.BaseDirectory;
            while (!File.Exists(Path.Combine(folder, "Consolette.slnx"))) folder = Path.GetDirectoryName(folder)!;
            return folder;
        }
    }

    [Fact]
    public void A_file_that_is_not_there_is_a_mistake() =>
        Assert.Contains("nothing.csv", Program.App().Test(["show", "nothing.csv"]).Errors);
}
