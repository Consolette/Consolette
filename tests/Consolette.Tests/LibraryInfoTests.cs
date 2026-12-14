namespace Consolette.Tests;

public class LibraryInfoTests
{
    [Fact]
    public void Library_reports_name_and_version()
    {
        Assert.Equal("Consolette", LibraryInfo.Name);
        Assert.False(string.IsNullOrWhiteSpace(LibraryInfo.Version));
    }
}
