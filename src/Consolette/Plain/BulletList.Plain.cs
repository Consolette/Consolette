namespace Consolette;

public sealed partial class BulletList
{
    /// <summary>Numbers stay numbers. Signs and lines become a dash, and a check mark can be read.</summary>
    private static BulletListStyle Spoken(BulletListStyle style) => new()
    {
        Marks = [.. style.Marks.Select(mark => !style.Lines && BulletMark.Counts(mark) ? mark : "-")],
        Checks = ("[x]", "[ ]"),
        ChecksAll = style.ChecksAll,
    };
}
