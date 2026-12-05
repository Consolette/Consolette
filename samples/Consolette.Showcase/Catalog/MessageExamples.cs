using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>Lines that separate parts of the output.</summary>
public static class RuleExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        new()
        {
            Component = "Rule", Name = "Parts of an output",
            Description = "One call, as wide as the window.",
            Build = _ => new Stack(new Rule("Build"), Lines.Ok("12 projects"), new Rule("Tests"), Lines.Ok("334 passed")),
            Code = """
                UI.Rule("Build");
                UI.Ok("12 projects");
                UI.Rule("Tests");
                UI.Ok("334 passed");
                """,
        },
        new()
        {
            Component = "Rule", Name = "Without a title",
            Description = "Only the line.",
            Build = _ => new Stack(UI.Line("before"), new Rule(), UI.Line("after")),
            Code = """
                Console.WriteLine("before");
                UI.Rule();
                Console.WriteLine("after");
                """,
        },
        new()
        {
            Component = "Rule", Name = "Short line",
            Description = "Width sets the largest width.",
            Build = _ => new Rule("Total").Width(30).Style(RuleStyles.Double),
            Code = """new Rule("Total").Width(30).Style(RuleStyles.Double).Print();""",
        },
        new()
        {
            Component = "Rule", Name = "Your own look",
            Description = "Start from a preset and change what you want.",
            Build = _ => new Rule("Chapter 2").Style(RuleStyles.Centered with { Glyph = '~', Open = " « ", Close = " » " }),
            Code = """
                var chapter = RuleStyles.Centered with { Glyph = '~', Open = " « ", Close = " » " };
                new Rule("Chapter 2").Style(chapter).Print();
                """,
        },
        .. Presets.Examples<RuleStyle>("Rule", typeof(RuleStyles), style => new Rule("Release 2.0").Style(style),
            """new Rule("Release 2.0").Style(STYLE).Print();"""),
    ];
}

/// <summary>Messages that must not be overlooked.</summary>
public static class CalloutExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        new()
        {
            Component = "Callout", Name = "Five kinds",
            Description = "The kind gives the color, the sign and the title.",
            Build = _ => new Stack(
                Callout.Info("The backup starts at 04:00."),
                Callout.Tip("Press c to see the code."),
                Callout.Success("All 12 servers are up to date."),
                Callout.Warning("The certificate ends in 5 days."),
                Callout.Error("db-2 does not answer.")).Gap(1),
            Code = """
                new Stack(
                    Callout.Info("The backup starts at 04:00."),
                    Callout.Tip("Press c to see the code."),
                    Callout.Success("All 12 servers are up to date."),
                    Callout.Warning("The certificate ends in 5 days."),
                    Callout.Error("db-2 does not answer."))
                    .Gap(1)
                    .Print();
                """,
        },
        new()
        {
            Component = "Callout", Name = "Own title",
            Description = "Long text breaks between words, the bar goes along.",
            Build = _ => Callout.Warning("The disk of db-1 will be full in two days when the logs keep growing as fast as they did this week. Delete old logs or add a disk.").Title("Disk almost full"),
            Code = """
                Callout.Warning("The disk of db-1 will be full in two days when the logs keep growing as fast as they did this week. Delete old logs or add a disk.")
                    .Title("Disk almost full")
                    .Print();
                """,
        },
        new()
        {
            Component = "Callout", Name = "Details inside",
            Description = "Any component can stand below the text.",
            Build = _ => Callout.Error("These servers need help:")
                .Add(Table.From(servers.Where(s => s.Cpu > 75)).Build())
                .Style(CalloutStyles.Box),
            Code = """
                Callout.Error("These servers need help:")
                    .Add(Table.From(servers.Where(s => s.Cpu > 75)).Build())
                    .Style(CalloutStyles.Box)
                    .Print();
                """,
        },
        new()
        {
            Component = "Callout", Name = "Several paragraphs",
            Description = "Add as many texts as you need.",
            Build = _ => Callout.Info("Version 2.0 is ready.").Add("Restart the service to use it.").Title("Update"),
            Code = """
                Callout.Info("Version 2.0 is ready.")
                    .Add("Restart the service to use it.")
                    .Title("Update")
                    .Print();
                """,
        },
        .. Presets.Examples<CalloutStyle>("Callout", typeof(CalloutStyles),
            style => Callout.Warning("The certificate of shop.example.com ends in 5 days. Renew it before Friday.").Style(style),
            """
            Callout.Warning("The certificate of shop.example.com ends in 5 days. Renew it before Friday.")
                .Style(STYLE)
                .Print();
            """),
    ];
}

/// <summary>Short facts as small labels.</summary>
public static class BadgeExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        new()
        {
            Component = "Badge", Name = "One badge",
            Description = "A name, a value and a color.",
            Build = _ => new Badge("build", "passing", Tone.Success),
            Code = """new Badge("build", "passing", Tone.Success).Print();""",
        },
        new()
        {
            Component = "Badge", Name = "Only a text",
            Description = "Without a name.",
            Build = _ => new Badge("new").Add("beta", Tone.Warning).Add("old", Tone.Muted),
            Code = """new Badge("new").Add("beta", Tone.Warning).Add("old", Tone.Muted).Print();""",
        },
        new()
        {
            Component = "Badge", Name = "From a list",
            Description = "One badge for every item, more rows when the window is narrow.",
            Build = _ => Badge.From(servers, s => s.Name, s => s.Online ? Tone.Success : Tone.Error),
            Code = "Badge.From(servers, s => s.Name, s => s.Online ? Tone.Success : Tone.Error).Print();",
        },
        new()
        {
            Component = "Badge", Name = "Under a title",
            Description = "Every component can have a title.",
            Build = _ => Badge.From(servers, s => s.Region).Style(BadgeStyles.Dot).Title("Regions"),
            Code = """Badge.From(servers, s => s.Region).Style(BadgeStyles.Dot).Title("Regions").Print();""",
        },
        .. Presets.Examples<BadgeStyle>("Badge", typeof(BadgeStyles),
            style => new Badge("build", "passing", Tone.Success).Add("coverage", "87%", Tone.Warning).Add("bugs", "2", Tone.Error).Style(style),
            """
            new Badge("build", "passing", Tone.Success)
                .Add("coverage", "87%", Tone.Warning)
                .Add("bugs", "2", Tone.Error)
                .Style(STYLE)
                .Print();
            """),
    ];
}
