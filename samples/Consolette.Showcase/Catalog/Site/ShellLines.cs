namespace Consolette.Showcase.Catalog.Site;

/// <summary>
/// The lines for a shell on the start page, with what they print. tests/docs/check_code.py runs every line with the real command and
/// compares, and there <c>df</c> and <c>git</c> print the texts of this file.
/// </summary>
internal static class ShellLines
{
    public const string Df = """
        Filesystem  Size  Used Avail Use% Mounted on
        /dev/sda2   234G  142G   80G  64% /
        /dev/sda1   511M   61M  451M  12% /boot
        /dev/sdb1   1.8T  1.5T  274G  85% /data
        tmpfs        16G  2.1M   16G   1% /tmp
        """;

    public const string Git = """
        README.md
        src/Cart.cs
        src/Checkout.cs
        src/Payments/Bank.cs
        src/Payments/Card.cs
        tests/CartTests.cs
        """;

    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Home", "The output of a command", "", () => Disks(), code: "df -h | cui table"),
        Example.Of("Home", "Steps and arrows", "", () => new FlowChart().Link("Build", "Test").Link("Test", "Deploy").Link("Test", "Repair", "failed"),
            code: "cui flowchart \"Build -> Test -> Deploy\" \"Test -> Repair: failed\""),
        Example.Of("Home", "Files", "", () => Tree.FromPaths(Git.Split('\n')).Style(TreeStyles.Folders), code: "git ls-files | cui tree --style Folders"),
        Example.Of("Home", "How full it is", "", () => new Gauge().Add("CPU", 41).Add("Memory", 78).Style(GaugeStyles.Arc), code: "cui gauge CPU=41 Memory=78 --style Arc"),
    ];

    private static Table Disks()
    {
        string[] lines = Df.Split('\n');
        var table = new Table("Filesystem", "Size", "Used", "Avail", "Use%", "Mounted on");
        foreach (string number in lines[0].Split(' ', StringSplitOptions.RemoveEmptyEntries)[1..5]) table.Column(number, column => column.Right());
        return table.Rows(lines[1..].Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToArray<object?>()));
    }
}
