namespace Consolette.Tests;

/// <summary>Typing filters every list, and the program can say how.</summary>
public class ListFilterTests
{
    private sealed record Job(string Name, string Text, string[] Tags);

    private static readonly Job[] Jobs =
    [
        new("build", "Compiles the project", ["code"]),
        new("deploy", "Sends it to the server", ["ops", "danger"]),
        new("compose", "Writes a text", ["office"]),
    ];

    private static Select<Job> List() => new Select<Job>("Run?").Items(Jobs, job => job.Name).Describe(job => job.Text);

    [Fact]
    public void The_description_is_searched_too_but_the_name_comes_first()
    {
        Assert.Equal(["deploy"], List().Filter("server").FilteredItems.Select(job => job.Name));
        Assert.Equal(["compose", "build"], List().Filter("comp").FilteredItems.Select(job => job.Name));
        Assert.Equal(["build"], List().Filter("build proj").FilteredItems.Select(job => job.Name)); // one word in each
        Assert.Empty(List().Filter("srvr").FilteredItems); // letters are left out only in names
    }

    [Fact]
    public void A_list_can_search_in_another_text_or_with_its_own_rule()
    {
        Assert.Equal(["deploy"], List().SearchBy(job => string.Join(' ', job.Tags)).Filter("dang").FilteredItems.Select(job => job.Name));
        Assert.Equal(["build", "compose"], List().Filter((job, typed) => job.Tags[0].Contains(typed)).Filter("o").FilteredItems.Where(job => job.Name != "deploy").Select(job => job.Name));
        Assert.Equal(["compose"], new MultiSelect<Job>("Run?").Items(Jobs, job => job.Name).Filter((job, typed) => job.Name.EndsWith(typed)).Filter("se").FilteredItems.Select(job => job.Name));
    }

    [Fact]
    public void A_start_text_stands_in_the_filter_and_can_be_deleted()
    {
        Job? got = null;
        UI.Test(() => got = List().Filter("dep").Ask(), k => k.See("dep").Backspace(3).See("compose").Enter());
        Assert.Equal("deploy", got!.Name); // the cursor stays where it was
    }
}
