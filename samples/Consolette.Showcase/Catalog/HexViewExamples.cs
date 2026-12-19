namespace Consolette.Showcase.Catalog;

/// <summary>Bytes.</summary>
public static class HexViewExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("HexView", "Bytes and their text", "16, 8 or 4 in a row, as the window allows. Letters, zeros and signs have their own colors.",
            () => new HexView("Café 5 €\0\n"u8.ToArray())),
        Example.Of("HexView", "Marks with names", "Mark colors some bytes and explains them below.",
            () => new HexView(Convert.FromHexString("89504E470D0A1A0A0000000D49484452000000900000006008020000007DB66C"))
                .Mark(0, 8, "signature")
                .Mark(16, 4, "width: 144", Tone.Success)
                .Mark(20, 4, "height: 96", Tone.Warning)
                .Width(60)),
        Example.Of("HexView", "Find something", "Find marks every place where the bytes stand.",
            () => new HexView("GET /orders HTTP/1.1\r\nHost: example.com\r\n\r\n"u8.ToArray()).Find("\r\n"u8, "end of a line").Width(60)),
        Example.Of("HexView", "Empty parts", "Many equal rows become one.",
            () => new HexView(new byte[512]).Mark(300, 4, "here").Width(60)),
        Example.Of("HexView", "A part of a file", "Start sets the address of the first byte, MaxRows shows only the beginning.",
            () => new HexView(System.Text.Encoding.UTF8.GetBytes(SampleData.json)).Start(0x4000).MaxRows(3).Width(60)),
        .. Presets.Examples<HexStyle>("HexView", typeof(HexStyles),
            style => new HexView("BM\0\0\0\0London, Leeds, Durham\0\0\0\u00ff"u8.ToArray()).Mark(0, 2, "kind").Width(60).Style(style)),
    ];
}
