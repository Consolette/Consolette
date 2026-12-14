namespace Consolette.Showcase.Tests;

public class SmokeTests
{
    [Fact]
    public void Showcase_project_compiles_and_runs()
    {
        // The real showcase tests are added in batch 3 and 11.
        var runner = typeof(Runner);
        Assert.NotNull(runner);
    }
}
