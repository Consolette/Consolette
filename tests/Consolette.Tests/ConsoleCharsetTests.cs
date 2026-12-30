using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

public sealed class ConsoleCharsetTests
{
    /// <summary>A pipe of Windows has the letters of an old console, but Git Bash wants UTF-8 and says so, the way every Unix does. The first variable that is set counts.</summary>
    [Theory]
    [InlineData(null, null, "en_US.UTF-8", true)]
    [InlineData("", "", "de_DE.utf8", true)]
    [InlineData(null, "C.UTF-8", "German_Germany.1252", true)]
    [InlineData("C", null, "en_US.UTF-8", false)]
    [InlineData(null, "de_DE.ISO8859-1", "en_US.UTF-8", false)]
    [InlineData(null, null, "en_US", false)]
    [InlineData(null, null, null, false)]
    public void A_shell_says_that_its_pipes_are_utf8(string? all, string? letters, string? lang, bool expected) =>
        Assert.Equal(expected, ConsoleCharset.PipesAreUtf8(all, letters, lang));
}
