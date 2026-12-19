using System.Runtime.InteropServices;
using Consolette.Rendering;

namespace Consolette;

// Files from the web.
public static partial class UI
{
    private static readonly Lazy<HttpClient> Web = new(() => new HttpClient { Timeout = Timeout.InfiniteTimeSpan });

    /// <summary>
    /// Downloads a file and shows a bar: <c>await UI.Download("https://example.com/tool.zip", "tool.zip");</c>. While it runs the file is
    /// called "tool.zip.part". That file goes away after an error and at Ctrl+C, so there is never half a file with the right name.
    /// A folder as <paramref name="path"/> keeps the name of the address. Returns the full path of the file.
    /// </summary>
    /// <param name="address">The address, with http or https.</param>
    /// <param name="path">The new file, or a folder. An old file with this name is replaced.</param>
    /// <param name="client">Your own client, for example with a password in its headers.</param>
    /// <param name="cancellationToken">Stops the download.</param>
    public static async Task<string> Download(string address, string path, HttpClient? client = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(address);
        ArgumentException.ThrowIfNullOrEmpty(path);
        var from = new Uri(address, UriKind.Absolute);
        if (Directory.Exists(path)) path = Path.Combine(path, NameOf(from));
        path = Path.GetFullPath(path);
        string part = path + ".part", name = Path.GetFileName(path);

        bool begun = false; // another program may have written the file that is there before
        using var last = new LastMoment(Remove);
        last.On(PosixSignal.SIGINT, Remove);
        ProgressTask? task = null;
        try
        {
            task = Alone(name, null, ByteColumns);
            using HttpResponseMessage answer = await (client ?? Web.Value).GetAsync(from, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            answer.EnsureSuccessStatusCode();
            if (answer.Content.Headers.ContentLength is { } size) task.Max(Math.Max(size, 1));
            using (Stream source = await answer.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
            using (var target = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.Read, bufferSize: 1, useAsync: true))
            {
                begun = true;
                var block = new byte[81_920];
                while (await source.ReadAsync(block, cancellationToken).ConfigureAwait(false) is > 0 and var read)
                {
                    await target.WriteAsync(block.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                    task.Advance(read);
                }
            }

            File.Move(part, path, overwrite: true);
            task.Complete();
            return path;
        }
        catch (Exception error)
        {
            Remove();
            if (error is not OperationCanceledException) task?.Fail(error.Message);
            task?.Dispose();
            throw;
        }

        void Remove()
        {
            if (!begun) return;
            try
            {
                File.Delete(part);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // The error that led here is the one to show.
            }
        }
    }

    private static string NameOf(Uri address)
    {
        string name = Path.GetFileName(Uri.UnescapeDataString(address.AbsolutePath));
        return name.Length > 0 ? name : address.Host;
    }
}
