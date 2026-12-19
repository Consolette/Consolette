using System.Net;
using Xunit;

namespace Consolette.Tests;

/// <summary>Downloads without a network: the client answers by itself.</summary>
public sealed class DownloadTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("consolette").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static HttpClient Client(Func<HttpResponseMessage> answer) => new(new Answers(answer));

    private static HttpResponseMessage File(Stream content) => new(HttpStatusCode.OK) { Content = new StreamContent(content) };

    [Fact]
    public async Task A_file_is_written_and_one_line_stays()
    {
        byte[] bytes = [.. Enumerable.Range(0, 300_000).Select(i => (byte)i)];
        using HttpClient client = Client(() => File(new MemoryStream(bytes)));
        var screen = new MemoryScreen(70, 5);
        string path = Path.Combine(_folder, "tool.zip"), got = "";
        await screen.Run(async () => got = await UI.Download("https://example.com/tool.zip", path, client));
        Assert.Equal(path, got);
        Assert.Equal(bytes, await System.IO.File.ReadAllBytesAsync(path));
        Assert.Equal([path], Directory.GetFiles(_folder));
        Assert.StartsWith("✓ tool.zip", screen.Text);
        Assert.Contains("100%", screen.Text);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public async Task A_folder_keeps_the_name_of_the_address()
    {
        using HttpClient client = Client(() => File(new MemoryStream([1])));
        string path = "";
        await new MemoryScreen().Run(async () => path = await UI.Download("https://example.com/files/my%20tool.zip?x=1", _folder, client));
        Assert.Equal(Path.Combine(_folder, "my tool.zip"), path);
    }

    [Fact]
    public async Task An_error_of_the_server_leaves_no_file()
    {
        using HttpClient client = Client(() => new HttpResponseMessage(HttpStatusCode.NotFound));
        var screen = new MemoryScreen(70, 5);
        await Assert.ThrowsAsync<HttpRequestException>(() => screen.Run(() => UI.Download("https://example.com/a", Path.Combine(_folder, "a"), client)));
        Assert.StartsWith("✗ a", screen.Text);
        Assert.Contains("404", screen.Text);
        Assert.Empty(Directory.GetFiles(_folder));
    }

    [Fact]
    public async Task Half_a_file_goes_away_and_the_old_one_stays()
    {
        string path = Path.Combine(_folder, "a.bin");
        await System.IO.File.WriteAllTextAsync(path, "old");
        using HttpClient client = Client(() => File(new Broken()));
        await Assert.ThrowsAnyAsync<IOException>(() => new MemoryScreen().Run(() => UI.Download("https://example.com/a.bin", path, client)));
        Assert.Equal([path], Directory.GetFiles(_folder));
        Assert.Equal("old", await System.IO.File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task What_is_written_to_a_stream_is_counted()
    {
        var screen = new MemoryScreen(70, 5);
        using var target = new MemoryStream();
        await screen.Run(async () =>
        {
            using var source = new MemoryStream(new byte[200_000]);
            await source.CopyToAsync(target.TrackWrite("Upload", 200_000));
        });
        Assert.Equal(200_000, target.Length);
        Assert.StartsWith("✓ Upload", screen.Text); // done without a dispose, because the size is reached
        Film.IsGivenBack(screen);
    }

    [Fact]
    public void Without_a_size_it_is_done_at_the_end_of_the_stream()
    {
        var screen = new MemoryScreen(70, 5);
        screen.Run(() =>
        {
            using Stream upload = new MemoryStream().TrackWrite("Upload");
            upload.Write([1, 2, 3], 0, 3);
            screen.Wait(0.1);
            Assert.Contains("3 B", screen.Text);
        });
        Assert.StartsWith("✓ Upload", screen.Text);
    }

    private sealed class Answers(Func<HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(answer());
    }

    /// <summary>The connection ends in the middle of the file.</summary>
    private sealed class Broken() : MemoryStream(new byte[1000])
    {
        private bool _read;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_read) throw new IOException("the connection is lost");
            _read = true;
            return await base.ReadAsync(buffer, cancellationToken);
        }
    }
}
