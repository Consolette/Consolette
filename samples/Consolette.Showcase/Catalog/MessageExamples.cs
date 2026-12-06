using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>Lines that separate parts of the output.</summary>
public static class RuleExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Rule", "Parts of an output", "One call, as wide as the window.",
            () => new Stack(new Rule("Build"), Lines.Ok("12 projects"), new Rule("Tests"), Lines.Ok("334 passed")),
            code: """
                UI.Rule("Build");
                UI.Ok("12 projects");
                UI.Rule("Tests");
                UI.Ok("334 passed");
                """),
        Example.Of("Rule", "Without a title", "Only the line.",
            () => new Stack(UI.Line("before"), new Rule(), UI.Line("after")),
            code: """
                Console.WriteLine("before");
                UI.Rule();
                Console.WriteLine("after");
                """),
        Example.Of("Rule", "Short line", "Width sets the largest width.",
            () => new Rule("Total").Width(30).Style(RuleStyles.Double)),
        Example.Of("Rule", "Your own look", "Start from a preset and change what you want.",
            () => new Rule("Chapter 2").Style(RuleStyles.Centered with { Glyph = '~', Open = " « ", Close = " » " }),
            code: """
                var chapter = RuleStyles.Centered with { Glyph = '~', Open = " « ", Close = " » " };
                new Rule("Chapter 2").Style(chapter).Print();
                """),
        .. Presets.Examples<RuleStyle>("Rule", typeof(RuleStyles), style => new Rule("Release 2.0").Style(style)),
    ];
}

/// <summary>Messages that must not be overlooked.</summary>
public static class CalloutExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Callout", "Five kinds", "The kind gives the color, the sign and the title.",
            () => new Stack(
                Callout.Info("The backup starts at 04:00."),
                Callout.Tip("Press c to see the code."),
                Callout.Success("All 12 servers are up to date."),
                Callout.Warning("The certificate ends in 5 days."),
                Callout.Error("db-2 does not answer."))
                .Gap(1)),
        Example.Of("Callout", "Own title", "Long text breaks between words, the bar goes along.",
            () => Callout.Warning("The disk of db-1 will be full in two days when the logs keep growing as fast as they did this week. Delete old logs or add a disk.")
                .Title("Disk almost full")),
        Example.Of("Callout", "Details inside", "Any component can stand below the text.",
            () => Callout.Error("These servers need help:")
                .Add(Table.From(servers.Where(s => s.Cpu > 75)))
                .Style(CalloutStyles.Box)),
        Example.Of("Callout", "Several paragraphs", "Add as many texts as you need.",
            () => Callout.Info("Version 2.0 is ready.")
                .Add("Restart the service to use it.")
                .Title("Update")),
        .. Presets.Examples<CalloutStyle>("Callout", typeof(CalloutStyles),
            style => Callout.Warning("The certificate of shop.example.com ends in 5 days. Renew it before Friday.").Style(style)),
    ];
}

/// <summary>Short facts as small labels.</summary>
public static class BadgeExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Badge", "One badge", "A name, a value and a color.",
            () => new Badge("build", "passing", Tone.Success)),
        Example.Of("Badge", "Only a text", "Without a name.",
            () => new Badge("new").Add("beta", Tone.Warning).Add("old", Tone.Muted)),
        Example.Of("Badge", "From a list", "One badge for every item, more rows when the window is narrow.",
            () => Badge.From(servers, s => s.Name, s => s.Online ? Tone.Success : Tone.Error)),
        Example.Of("Badge", "Under a title", "Every component can have a title.",
            () => Badge.From(servers, s => s.Region).Style(BadgeStyles.Dot).Title("Regions")),
        .. Presets.Examples<BadgeStyle>("Badge", typeof(BadgeStyles),
            style => new Badge("build", "passing", Tone.Success).Add("coverage", "87%", Tone.Warning).Add("bugs", "2", Tone.Error).Style(style)),
    ];
}
