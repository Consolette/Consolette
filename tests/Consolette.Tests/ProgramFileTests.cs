using System.Diagnostics;

namespace Consolette.Tests;

/// <summary>On Windows cmd.exe runs a batch file such as "npm.cmd". No word may begin another command there.</summary>
public sealed class ProgramFileTests
{
    private const string Script = @"C:\tools\run.cmd";

    [Theory]
    [InlineData("hello", "hello")]
    [InlineData(@"C:\dir\f-1.txt", @"C:\dir\f-1.txt")]
    [InlineData("東京", "東京")]
    [InlineData("", "\"\"")]
    [InlineData("a b", "\"a b\"")]
    [InlineData("a&b", "\"a&b\"")]
    [InlineData("a|b>c^d", "\"a|b>c^d\"")]
    [InlineData("\"&calc", "\"\"\"&calc\"")]
    [InlineData("say \"hi\"", "\"say \"\"hi\"\"\"")]
    [InlineData(@"x\", "\"x\\\\\"")]
    [InlineData("a\\\"b", "\"a\\\\\"\"b\"")]
    [InlineData("%PATH%", "\"%%cd:~,%PATH%%cd:~,%\"")]
    [InlineData("100%", "\"100%%cd:~,%\"")]
    public void A_batch_file_gets_a_word_as_it_is(string word, string written) =>
        Assert.Equal($"/e:ON /v:OFF /d /c \"\"{Script}\" {written} end\"", ProgramFile.LineFor(Script, [word, "end"]));

    [Theory]
    [InlineData(Script, "one\ntwo")]
    [InlineData(Script, "one\rtwo")]
    [InlineData(Script, "one\0two")]
    [InlineData(@"C:\100%\run.cmd", "one")]
    public void What_cannot_be_written_safely_is_refused(string file, string word) => Assert.Null(ProgramFile.LineFor(file, [word]));

    [Theory]
    [InlineData("npm.cmd", true)]
    [InlineData("RUN.BAT", true)]
    [InlineData("run.cmd. ", true)]
    [InlineData("cmd.exe", false)]
    [InlineData("git", false)]
    [InlineData("run.cmd.exe", false)]
    public void Batch_files_are_known_by_their_name(string file, bool isBatch) => Assert.Equal(isBatch, ProgramFile.IsBatch(file));

    [Fact]
    public async Task No_word_begins_another_command()
    {
        if (!OperatingSystem.IsWindows()) return; // elsewhere no shell reads the words
        string folder = Directory.CreateTempSubdirectory("consolette batch ").FullName;
        try
        {
            string script = Path.Combine(folder, "say.cmd"), bad = Path.Combine(folder, "bad.txt");
            File.WriteAllText(script, "@echo off\r\necho [%~1] [%~2]\r\n");
            async Task<ProgramRun> Run(string file, params string[] words) =>
                await ProgramRun.Do(new ProcessStartInfo(file, words) { WorkingDirectory = folder }, _ => { }, CancellationToken.None);

            foreach ((string one, string two) in new[] { ("Ann", "a b"), ("%PATH%", "100%"), ("", "x=1,y;z"), ("東", "it's") })
            {
                ProgramRun run = await Run(script, one, two);
                Assert.True(run.Ok, run.Errors);
                if (one != "東") Assert.Equal($"[{one}] [{two}]", run.Output.Trim());
            }

            Assert.Equal("[Ann] [Ian]", (await Run(Path.Combine(folder, "say"), "Ann", "Ian")).Output.Trim()); // found as say.cmd

            File.WriteAllText(script, "@exit /b 7\r\n"); // it does not read its words, so only the line itself could begin something
            foreach (string word in new[] { "\"&echo x>bad.txt", "\"&echo x>bad.txt&\"", "a\\\"&echo x>bad.txt", "&echo x>bad.txt", "a|echo x>bad.txt", "%CMDCMDLINE:~-1%&echo x>bad.txt", "^\"&echo x>bad.txt" })
            {
                Assert.Equal(7, (await Run(script, word)).Code);
                Assert.False(File.Exists(bad), word);
            }

            ProgramRun refused = await Run(script, "one\necho x>bad.txt");
            Assert.Equal(126, refused.Code);
            Assert.Contains("several lines", refused.Errors);
            Assert.False(File.Exists(bad));
            Assert.Equal(127, (await Run(Path.Combine(folder, "nothing.cmd"), "one")).Code);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
