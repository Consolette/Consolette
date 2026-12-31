using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Consolette.Playground.Dashboards;
using Consolette.Showcase.Dashboards;
using Xunit;
using WebRequest = Consolette.Playground.Dashboards.WebRequest;

namespace Consolette.Showcase.Tests;

/// <summary>What gives the dashboards their real numbers: this computer, a repository, a log and the web.</summary>
public sealed class DashboardReaderTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("consolette-dashboards-").FullName;

    public void Dispose()
    {
        // Git writes its files so that nobody changes them, and Windows does not delete such files.
        foreach (string file in Directory.GetFiles(_folder, "*", SearchOption.AllDirectories)) File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(_folder, true);
    }

    // ------------------------------------------------------------------ this computer

    [Fact]
    public void The_cores_of_Linux_are_read_line_by_line()
    {
        (long Busy, long All)[] cores = SystemCalls.LinuxCores(
        [
            "cpu  300 0 200 1000 100 0 0 0 0 0", // all of them together
            "cpu0 100 10 50 700 40 5 5 0 0 0",
            "cpu11 7 0 3 90",
            "intr 12345 0 1",
            "ctxt 99",
        ]);
        Assert.Equal([(170, 910), (10, 100)], cores);
        Assert.Empty(SystemCalls.LinuxCores([]));
    }

    [Fact]
    public void This_computer_tells_true_numbers()
    {
        var computer = new ThisComputer();
        long end = Stopwatch.GetTimestamp() + Stopwatch.Frequency; // one second of work
        double x = 0;
        while (Stopwatch.GetTimestamp() < end) x = Math.Sqrt(x + 2);
        ComputerMoment now = computer.Read();
        Assert.Same(now, computer.Read()); // who asks again at once gets the same moment

        Assert.InRange(now.Time, DateTime.Now.AddMinutes(-1), DateTime.Now);
        Assert.All(now.Cores, load => Assert.InRange(load, 0, 100));
        Assert.All(now.Memory.Concat(now.Disks), room => Assert.InRange(room.Used, 0, room.Size));
        Assert.True(now.Memory[0] is { Name: "Used", Used: > 0, Percent: > 0 }, $"{now.Memory[0]}");
        Assert.True(now is { Received: >= 0, Sent: >= 0 });

        ProcessRow self = Assert.Single(now.Processes, process => process.Id == Environment.ProcessId);
        Assert.True(self is { Threads: > 0, Memory: > 0, Load: > 0 and <= 100.5 }, $"{self}");
        if (OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() || OperatingSystem.IsLinux()) Assert.True(now.Cores.Count > 0 && now.Cores.Average() > 0);
        Assert.NotEmpty(ThisComputer.Name);
        Assert.Contains(" cores, up ", ThisComputer.About);
    }

    // ------------------------------------------------------------------ a repository

    private void Git(params string[] words)
    {
        var start = new ProcessStartInfo("git", ["-C", _folder, .. words]) { RedirectStandardOutput = true, RedirectStandardError = true };
        // Inside of a commit hook git gives its own repository, and the time of that commit, to everything that is started there.
        foreach (string own in start.Environment.Keys.Where(name => name.StartsWith("GIT_", StringComparison.Ordinal)).ToArray()) start.Environment.Remove(own);
        foreach (string who in new[] { "AUTHOR", "COMMITTER" })
            (start.Environment[$"GIT_{who}_NAME"], start.Environment[$"GIT_{who}_EMAIL"]) = ("Ann", "ann@example.com");
        using Process git = Process.Start(start)!;
        Task<string> problem = git.StandardError.ReadToEndAsync();
        git.StandardOutput.ReadToEnd();
        git.WaitForExit();
        Assert.True(git.ExitCode == 0, problem.Result);
    }

    [Fact]
    public void A_repository_tells_its_commits_and_their_files()
    {
        Git("init", "-q", "-b", "trunk");
        File.WriteAllLines(Path.Combine(_folder, "a.txt"), ["1", "2", "3"]);
        File.WriteAllLines(Path.Combine(_folder, "résumé 語.md"), ["1", "2"]);
        File.WriteAllBytes(Path.Combine(_folder, "logo.png"), [0, 1, 2, 0]);
        Git("add", ".");
        Git("commit", "-q", "--no-gpg-sign", "-m", "feat: a list | with \"signs\" and 語");
        var git = new GitFolder(Directory.CreateDirectory(Path.Combine(_folder, "deep")).FullName);
        Assert.Equal((Path.GetFileName(_folder), "trunk"), (git.Name, git.Branch));

        Commit first = Assert.Single(git.Read());
        Assert.Equal(("Ann", "feat: a list | with \"signs\" and 語", "feat"), (first.Author, first.Title, first.Kind));
        Assert.InRange(first.Time, DateTime.Now.AddMinutes(-5), DateTime.Now.AddMinutes(1));
        Changes changes = git.ChangesOf(first);
        Assert.Equal([new ChangedFile("a.txt", 3, 0), new ChangedFile("résumé 語.md", 2, 0), new ChangedFile("logo.png", 0, 0)], changes.Files);
        Assert.Equal((5, 0), (DiffView.FromPatch(string.Join('\n', changes.Patch)).Added, DiffView.FromPatch(string.Join('\n', changes.Patch)).Removed));
        Assert.Same(git.Read(), git.Read()); // nothing is new

        File.WriteAllLines(Path.Combine(_folder, "a.txt"), ["1", "two", "3", "4"]);
        Git("commit", "-q", "--no-gpg-sign", "-a", "-m", "fix: two");
        Assert.Equal(["fix: two", first.Title], git.Read().Select(commit => commit.Title));
        changes = git.ChangesOf(git.Read()[0]);
        Assert.Equal([new ChangedFile("a.txt", 2, 1)], changes.Files);
        Assert.Equal(["diff --git a/a.txt b/a.txt", "--- a/a.txt", "+++ b/a.txt", "-2", "+two", "+4"],
            changes.Patch.Where(line => line.StartsWith("diff", StringComparison.Ordinal) || line.StartsWith('+') || line.StartsWith('-')));
    }

    [Fact]
    public void A_merge_an_empty_commit_and_another_name_have_changes_too()
    {
        void Write(string file, params string[] lines) => File.WriteAllLines(Path.Combine(_folder, file), lines);
        void Commit(string title) => Git("commit", "-q", "--no-gpg-sign", "--allow-empty", "-a", "-m", title);

        Git("init", "-q", "-b", "trunk");
        Git("config", "diff.noprefix", "true"); // what somebody likes to see in the terminal does not change what is read here
        Git("config", "color.ui", "always");
        Write("a.txt", "1", "2", "3", "4", "5", "6");
        Git("add", ".");
        Commit("one");
        Git("checkout", "-q", "-b", "other");
        Write("b.txt", "from the other side");
        Git("add", ".");
        Commit("two");
        Git("checkout", "-q", "trunk");
        Commit("nothing");
        Git("merge", "-q", "--no-gpg-sign", "--no-ff", "-m", "together", "other");
        Git("mv", "a.txt", "c.txt");
        Write("c.txt", "1", "2", "3", "4", "5", "six");
        Commit("another name");

        var git = new GitFolder(_folder);
        Changes Of(string title) => git.ChangesOf(git.Read().Single(commit => commit.Title == title));
        Assert.Equal([new ChangedFile("b.txt", 1, 0)], Of("together").Files);
        Assert.Contains("+from the other side", Of("together").Patch);
        Assert.Empty(Of("nothing").Files);
        Assert.Empty(Of("nothing").Patch);
        Assert.Equal([new ChangedFile("a.txt => c.txt", 1, 1)], Of("another name").Files);
        Assert.Equal("diff --git a/a.txt b/c.txt", Of("another name").Patch[0]);
    }

    /// <summary>Nobody reads a million lines, and the dashboard must not wait for them.</summary>
    [Fact]
    public void A_very_large_commit_is_read_only_in_part()
    {
        Git("init", "-q", "-b", "trunk");
        File.WriteAllLines(Path.Combine(_folder, "large.txt"), Enumerable.Range(0, 300_000).Select(i => $"{i}"));
        File.WriteAllText(Path.Combine(_folder, "one long line.txt"), new string('x', 3_000_000));
        Git("add", ".");
        Git("commit", "-q", "--no-gpg-sign", "-m", "feat: everything");
        var git = new GitFolder(_folder);
        Changes changes = git.ChangesOf(git.Read()[0]);
        Assert.Equal([new ChangedFile("large.txt", 300_000, 0), new ChangedFile("one long line.txt", 1, 0)], changes.Files);
        Assert.InRange(changes.Patch.Count, 1000, 10_000);
        Assert.All(changes.Patch, line => Assert.InRange(line.Length, 0, 2000));
    }

    /// <summary>Git works in the folder until it has ended. On Windows nobody can delete the folder before, so there the end of every test looks at that.</summary>
    [Fact]
    public void Git_has_ended_when_enough_was_read()
    {
        if (OperatingSystem.IsWindows()) return;
        string git = Path.Combine(_folder, "git"), ended = Path.Combine(_folder, "ended");
        // This one writes without an end. When nobody reads that any more, it needs a moment to go.
        File.WriteAllText(git, $"""
            #!/bin/sh
            trap '' PIPE
            case "$*" in
            *" show "*) while printf '1\t0\tLondon.txt\n'; do :; done 2> /dev/null; sleep 0.2; touch '{ended}' ;;
            *) echo trunk ;;
            esac
            """);
        File.SetUnixFileMode(git, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        string? before = Environment.GetEnvironmentVariable("PATH");
        Environment.SetEnvironmentVariable("PATH", $"{_folder}:{before}");
        try
        {
            Changes changes = new GitFolder(_folder).ChangesOf(new Commit("a1b2c3d", Moment, "Ann Lee", "feat: everything"));
            Assert.Equal(new ChangedFile("London.txt", 1, 0), changes.Files[0]);
            Assert.True(File.Exists(ended));
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", before);
        }
    }

    [Fact]
    public void A_folder_without_a_repository_has_no_history()
    {
        var git = new GitFolder(_folder);
        Assert.Null(git.Name);
        Assert.Empty(git.Read());
        Assert.Null(new GitFolder(Path.Combine(_folder, "not there")).Name);
    }

    [Fact]
    public void Lines_of_git_become_commits_and_files()
    {
        Commit commit = GitFolder.ToCommit("a1b2c3d\u001f2026-12-30T14:32:07+00:00\u001fAnn Lee\u001ffix: a \u001f in the title");
        Assert.Equal(new Commit("a1b2c3d", new DateTimeOffset(2026, 12, 30, 14, 32, 7, TimeSpan.Zero).LocalDateTime, "Ann Lee", "fix: a \u001f in the title"), commit);
        Assert.Equal(new ChangedFile("src/A file.cs", 12, 3), GitFolder.ToFile("12\t3\tsrc/A file.cs"));
        Assert.Equal(new ChangedFile("logo.png", 0, 0), GitFolder.ToFile("-\t-\tlogo.png"));
    }

    // ------------------------------------------------------------------ a log

    private static readonly DateTime Moment = new DateTimeOffset(2026, 12, 30, 14, 32, 7, TimeSpan.Zero).LocalDateTime;

    [Theory]
    [InlineData("""10.0.0.7 - - [30/Dec/2026:14:32:07 +0000] "GET /cart HTTP/1.1" 200 512""", "GET", "/cart", 200, 0)]
    [InlineData("""10.0.0.7 - ann [30/Dec/2026:15:32:07 +0100] "POST /cart?a=1 HTTP/2.0" 201 0 "https://example.com/" "A browser 1.0" 0.042""", "POST", "/cart?a=1", 201, 42)]
    [InlineData("""2001:db8::1 - - [30/Dec/2026:14:32:07 +0000] "GET / HTTP/1.1" 500 - 1.250""", "GET", "/", 500, 1250)]
    public void A_line_of_a_log_is_a_request(string line, string method, string page, int answer, double milliseconds)
    {
        foreach (string end in new[] { "", "\r" }) // the second is a log from Windows
            Assert.Equal(new WebRequest(Moment, method, page, answer, milliseconds, line.Split(' ')[0]), AccessLog.ToRequest(line + end));
    }

    [Theory]
    [InlineData("")]
    [InlineData("the server has started")]
    [InlineData("""10.0.0.7 - - [30/Dec/2026:14:32:07 +0000] "-" 400 0""")]
    [InlineData("""10.0.0.7 - - [some day] "GET / HTTP/1.1" 200 512""")]
    [InlineData("""0.0.7 - - [30/Dec/2026:14:32:07""")]
    public void Other_lines_are_left_out(string line) => Assert.Null(AccessLog.ToRequest(line));

    private static byte[] Line(string page) => Encoding.UTF8.GetBytes($"10.0.0.7 - - [30/Dec/2026:14:32:07 +0000] \"GET {page} HTTP/1.1\" 200 512\n");

    [Fact]
    public void A_log_is_followed_while_the_server_writes()
    {
        string file = Path.Combine(_folder, "access.log");
        File.WriteAllBytes(file, [.. Line("/1"), .. Line("/2")]);
        var log = new AccessLog(file);
        string Pages() => string.Join(' ', log.Read().Select(request => request.Page));
        void Write(params byte[][] parts)
        {
            using var stream = new FileStream(file, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            foreach (byte[] part in parts) stream.Write(part);
        }

        Assert.Equal("/1 /2", Pages());
        Assert.Equal("", Pages());
        Write(Line("/3"), Line("/half")[..30]);
        Assert.Equal("/3", Pages());
        Write(Line("/half")[30..], Line("/語"));
        Assert.Equal("/half /語", Pages());

        // Somebody sends bytes that are no text. The place in the file has to be right after them.
        byte[] strange = Line("/x"), next = Line("/after");
        strange[^20] = 0xFF;
        Write(strange, next, strange, next);
        Assert.EndsWith("/after", Pages());
        Write(Line("/4"));
        Assert.Equal("/4", Pages());

        File.WriteAllBytes(file, Line("/new"));
        Assert.Equal("/new", Pages());
        File.Delete(file); // the server moves the old log away, and for a moment there is none
        Assert.Equal("", Pages());
        File.WriteAllBytes(file, Line("/newer"));
        Write(Line("/newest"));
        Assert.Equal("/newer /newest", Pages());
    }

    [Fact]
    public void Only_the_end_of_a_very_long_log_is_read()
    {
        string file = Path.Combine(_folder, "long.log");
        using (var stream = File.Create(file))
            for (int i = 0; i < 90_000; i++) stream.Write(Line($"/{i}"));
        IReadOnlyList<WebRequest> requests = new AccessLog(file).Read();
        Assert.InRange(requests.Count, 40_000, 60_000);
        Assert.Equal("/89999", requests[^1].Page);
        Assert.Equal(requests.Count, requests.Select(request => request.Page).Distinct().Count());
        Assert.Throws<FileNotFoundException>(() => new AccessLog(Path.Combine(_folder, "nothing.log")));
    }

    // ------------------------------------------------------------------ the web

    /// <summary>A web server of ten lines. It gives every visitor the same answer.</summary>
    private static async Task Serve(TcpListener server, string answer)
    {
        while (true)
        {
            using TcpClient visitor = await server.AcceptTcpClientAsync();
            NetworkStream stream = visitor.GetStream();
            _ = await stream.ReadAsync(new byte[4096]);
            await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {answer}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"));
        }
    }

    [Fact]
    public async Task Services_answer_or_not()
    {
        using TcpListener good = new(IPAddress.Loopback, 0), bad = new(IPAddress.Loopback, 0), closed = new(IPAddress.Loopback, 0);
        foreach (TcpListener server in new[] { good, bad, closed }) server.Start();
        Service[] services = [.. new[] { good, bad, closed }.Select((server, i) => new Service($"{i}", $"http://127.0.0.1:{((IPEndPoint)server.LocalEndpoint).Port}/"))];
        closed.Stop(); // nobody listens there any more
        _ = Serve(good, "200 OK");
        _ = Serve(bad, "503 Service Unavailable");

        using var web = new WebQuestions(services, TimeSpan.FromMilliseconds(50));
        IReadOnlyList<Answer> answers = await web.Ask();
        Assert.Equal([null, "answer 503", "cannot be reached"], answers.Select(answer => answer.Problem));
        Assert.All(answers, answer => Assert.InRange(answer.Milliseconds, 0, 5000));

        // A dashboard asks for news with every picture and never waits for them.
        Assert.Empty(web.Read());
        for (int round = 0; round < 2; round++)
        {
            long begin = Stopwatch.GetTimestamp();
            while (web.Read() is var news && Stopwatch.GetElapsedTime(begin) < TimeSpan.FromSeconds(20))
            {
                if (news.Count > 0) break;
                await Task.Delay(5);
            }

            Assert.InRange(Stopwatch.GetElapsedTime(begin), TimeSpan.Zero, TimeSpan.FromSeconds(20));
        }
    }
}
