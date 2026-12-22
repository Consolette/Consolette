using System.Buffers.Text;
using System.IO.Compression;
using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>A picture for terminals that know the graphics codes of kitty.</summary>
internal static class KittyPicture
{
    private const int Part = 4096; // a longer code is not allowed

    public static void Write(Stream to, byte[] pixels, int width, int height, int columns, int rows, bool behind)
    {
        using var small = new MemoryStream();
        using (var pack = new ZLibStream(small, CompressionLevel.Fastest, leaveOpen: true)) pack.Write(pixels);
        byte[] text = new byte[Base64.GetMaxEncodedToUtf8Length((int)small.Length)];
        Base64.EncodeToUtf8(small.GetBuffer().AsSpan(0, (int)small.Length), text, out _, out int length);

        // T: show it now. o=z: packed. C=1: the cursor stays. q=2: no answer. z=-1: text can stand on it.
        string start = $"a=T,f=32,s={width},v={height},o=z,c={columns},r={rows},C=1,q=2{(behind ? ",z=-1" : "")},";
        for (int at = 0; at < length; at += Part)
        {
            int size = Math.Min(Part, length - at);
            to.Write(Encoding.ASCII.GetBytes($"\e_G{(at == 0 ? start : "")}m={(at + size < length ? 1 : 0)};"));
            to.Write(text.AsSpan(at, size));
            to.Write("\e\\"u8);
        }
    }
}
