namespace Consolette;

/// <summary>Bytes in one line of code.</summary>
public static partial class UI
{
    /// <summary>Writes bytes as numbers with their text beside them: <c>UI.Hex(File.ReadAllBytes("logo.png"))</c>.</summary>
    public static void Hex(ReadOnlyMemory<byte> bytes) => Print(new HexView(bytes));
}
