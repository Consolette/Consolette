using System.Buffers.Text;
using System.IO.Compression;
using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>A picture for terminals that know the graphics codes of kitty.</summary>
internal static class KittyPicture
{
    private const int Part = 4096; // a longer code is not allowed

    /// <summary>Shows a picture at the cursor. <paramref name="behind"/>: text can stand on it.</summary>
    public static void Write(Stream to, byte[] pixels, int width, int height, int columns, int rows, bool behind) =>
        Send(to, pixels, width, height, "a=T", $"c={columns},r={rows},C=1,", behind ? ",z=-1" : "");

    /// <summary>A number for the terminal that no other program there has. 0 is for the trial of <see cref="TerminalQuestion"/>.</summary>
    public static uint NumberOf(uint picture) => (uint)(Environment.ProcessId & 0x3F_FFFF) << 10 | picture;

    /// <summary>Gives the terminal a picture and shows it nowhere. A window says later which part of it stands where.</summary>
    public static void Keep(Stream to, byte[] pixels, int width, int height, uint number) => Send(to, pixels, width, height, "a=t", $"i={number},", "");

    private static void Send(Stream to, byte[] pixels, int width, int height, string what, string place, string level)
    {
        using var small = new MemoryStream();
        using (var pack = new ZLibStream(small, CompressionLevel.Fastest, leaveOpen: true)) pack.Write(pixels);
        byte[] text = new byte[Base64.GetMaxEncodedToUtf8Length((int)small.Length)];
        Base64.EncodeToUtf8(small.GetBuffer().AsSpan(0, (int)small.Length), text, out _, out int length);

        // T: show it now. t: only keep it. o=z: packed. C=1: the cursor stays. q=2: no answer. z=-1: text can stand on it.
        string start = $"{what},f=32,s={width},v={height},o=z,{place}q=2{level},";
        for (int at = 0; at < length; at += Part)
        {
            int size = Math.Min(Part, length - at);
            to.Write(Encoding.ASCII.GetBytes($"\e_G{(at == 0 ? start : "")}m={(at + size < length ? 1 : 0)};"));
            to.Write(text.AsSpan(at, size));
            to.Write("\e\\"u8);
        }
    }
}
