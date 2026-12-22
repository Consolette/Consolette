namespace Consolette.Cli.Tests;

/// <summary>The command <c>form</c>: fields as words, answers as lines for the shell or as JSON.</summary>
public class FormTests
{
    [Fact]
    public void The_answers_are_lines_that_a_shell_can_read()
    {
        (int code, string text) = Cui.Ask(k => k.See("Project name").Type("Ann's shop").Tab().See("8080").Tab().Down().Tab().Space().Enter().Enter(),
            "form", "New project", "name", "port:number=8080", "env=dev,staging", "docker=on", "--label", "name=Project name", "--required", "name");
        Assert.Equal((0, "name='Ann'\\''s shop'\nport=8080\nenv=staging\ndocker=false"), (code, text));
    }

    [Fact]
    public void Fish_has_its_own_quotes() =>
        Assert.Equal((0, "set name 'a\\'b\\\\c'\nset empty ''"), Cui.Ask(k => k.Type("a'b\\c").Enter().Enter().Enter(), "form", "New", "name", "empty", "--fish"));

    [Fact]
    public void Json_keeps_the_kinds_of_values() =>
        Assert.Equal((0, """{"first-name":"Ann","port":8080,"docker":true,"tags":["a","b"],"start":"2026-12-24","at":"08:30","accent":"#ff8800","volume":40,"stars":4}"""),
            Cui.Ask(k => k.Type("Ann").Tab(3).Space().Down().Space().Tab().Enter().Enter().Enter().Enter().Enter().Enter(), "form", "All", "first-name", "port:number=8080", "docker=on", "tags:many=a,b",
                "start:date=2026-12-24", "at:time=08:30", "accent:color=#ff8800", "volume:slide=40", "stars:rate=4", "--json"));

    [Fact]
    public void Esc_prints_nothing_so_that_a_script_can_end() => Assert.Equal((130, ""), Cui.Ask(k => k.Type("Ann").Escape(), "form", "New", "name"));

    [Fact]
    public void Mistakes_in_the_fields_are_explained()
    {
        Assert.Contains("Did you mean number?", Cui.Wrong("form", "New", "port:numbr"));
        Assert.Contains("needs the items", Cui.Wrong("form", "New", "env:list"));
        Assert.Contains("needs a number", Cui.Wrong("form", "New", "port:number=x"));
        Assert.Contains("needs on or off", Cui.Wrong("form", "New", "docker:toggle=maybe"));
        Assert.Contains("cannot be the name of a variable", Cui.Wrong("form", "New", "first-name"));
        Assert.Contains("cannot be the name of a variable", Cui.Wrong("form", "New", "x;rm"));
        Assert.Contains("There are two fields", Cui.Wrong("form", "New", "a", "a"));
        Assert.Contains("Did you mean name?", Cui.Wrong("form", "New", "name", "--required", "nme"));
    }
}
