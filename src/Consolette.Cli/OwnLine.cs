using System.Text;

namespace Consolette.Cli;

/// <summary>
/// The answers that come from a file or a pipe: <c>./deploy.sh &lt; answers.txt</c>. Every question of a script is a program of its own, so
/// each one takes only its line and leaves the rest for the next, as "read" does. The reader of .NET takes everything at once.
/// </summary>
internal sealed class OwnLine(Stream input) : TextReader
{
    /// <summary>From now on questions take only their lines out of the normal input.</summary>
    public static void Use()
    {
        if (Console.IsInputRedirected && _used is null) Console.SetIn(_used = new OwnLine(Console.OpenStandardInput()));
    }

    private static OwnLine? _used;

    /// <summary>One line without its end. Null when nothing comes any more.</summary>
    public override string? ReadLine()
    {
        var line = new List<byte>();
        int next;
        while ((next = input.ReadByte()) is not (-1 or '\n')) line.Add((byte)next);
        if (next < 0 && line.Count == 0) return null;
        if (line is [.., (byte)'\r']) line.RemoveAt(line.Count - 1);
        return Encoding.UTF8.GetString([.. line]).TrimStart('\ufeff');
    }

    /// <summary>All that is left, for a question that takes a long text.</summary>
    public override string ReadToEnd()
    {
        using var rest = new StreamReader(input, new UTF8Encoding(false), leaveOpen: true);
        return rest.ReadToEnd();
    }
}
