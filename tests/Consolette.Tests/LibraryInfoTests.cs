using System.Xml.Linq;

namespace Consolette.Tests;

public class LibraryInfoTests
{
    [Fact]
    public void Library_reports_name_and_version()
    {
        Assert.Equal("Consolette", LibraryInfo.Name);
        // The version stands in Directory.Build.props and nowhere else.
        Assert.Equal(typeof(LibraryInfo).Assembly.GetName().Version!.ToString(3), LibraryInfo.Version.Split('-')[0]);
    }

    [Fact]
    public void Every_editor_can_show_the_descriptions()
    {
        XElement[] members = [.. XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Consolette.xml")).Descendants("member")];
        Assert.True(members.Length > 2000, $"{members.Length} descriptions");
        Assert.All(members, member => Assert.False(
            member.Element("inheritdoc") is null && string.IsNullOrWhiteSpace(member.Value) && !member.Descendants().Any(e => e.Attribute("cref") is not null),
            $"{member.Attribute("name")?.Value} has no text"));
        Assert.DoesNotContain(members, member => member.Descendants().Any(e => e.Attribute("cref")?.Value.StartsWith("!:", StringComparison.Ordinal) == true));
    }
}
