using System.ComponentModel.DataAnnotations;

namespace Consolette.Showcase.Catalog;

/// <summary>Forms with pages, with fields that depend on others, and forms that fill a class of the program.</summary>
public static class FormPageExamples
{
    private sealed record Member([Required] string Name, [Range(18, 99)] int Age, DayOfWeek Training, bool SendNews);

    private static readonly string[] Coast = ["Leeds", "Durham", "Bury"], Alps = ["Graz", "Linz"];

    private static Form Project() => new Form("New project")
        .Page("Basics").Text("name", "Name", x => x.Required()).Confirm("docker", "Use Docker?")
        .Page("Docker").When(a => a.Yes("docker")).Text("image", "Image").Number("port", "Port", x => x.Default(8080))
        .Page("Address").Text("street", "Street");

    private const string ProjectCode = """
        FormAnswers project = new Form("New project")
            .Page("Basics").Text("name", "Name", x => x.Required()).Confirm("docker", "Use Docker?")
            .Page("Docker").When(a => a.Yes("docker")).Text("image", "Image").Number("port", "Port", x => x.Default(8080))
            .Page("Address").Text("street", "Street")
            .Ask();

        """;

    private const string MemberCode = """


        public sealed record Member([Required] string Name, [Range(18, 99)] int Age, DayOfWeek Training, bool SendNews);
        """;

    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Form", "Pages", "Each page is checked before the next one. Shift+Tab goes back.",
            () => Project().Type("shop").Press(ConsoleKey.Enter).Type("y").Press(ConsoleKey.Enter).Type("nginx"),
            code: ProjectCode + "if (project.Has(\"image\")) UI.Ok($\"{project.Text(\"image\")} on port {project.Number(\"port\")}\");"),
        Example.Of("Form", "Only the pages that are needed", "Without Docker its page is left out.",
            () => Project().Type("shop").Press(ConsoleKey.Enter).Press(ConsoleKey.Enter),
            code: ProjectCode + "UI.Ok($\"{project.Text(\"name\")} goes to {project.Text(\"street\")}\");"),
        Asked.Of("Form", "Only when it is needed", "The field appears with the answer before it, and the list has other items.", "FormAnswers trip",
            () => new Form("Trip")
                .Select("country", "Country", ["England", "Austria"])
                .Select("city", "City", a => a.Text("country") == "Austria" ? Alps : Coast)
                .Text("boat", "Name of the boat").When(a => a.Text("country") == "England"),
            x => x.Press(ConsoleKey.Tab)) with
            {
                Code = """
                    string[] coast = ["Leeds", "Durham", "Bury"], alps = ["Graz", "Linz"];
                    FormAnswers trip = new Form("Trip")
                        .Select("country", "Country", ["England", "Austria"])
                        .Select("city", "City", a => a.Text("country") == "Austria" ? alps : coast)
                        .Text("boat", "Name of the boat").When(a => a.Text("country") == "England")
                        .Ask();
                    """,
            },
        Example.Of("Form", "Your own class", "One line: the types choose the questions, the names are the labels.",
            () => new Form<Member>("New member").Type("Ann").Press(ConsoleKey.Enter).Type("12").Press(ConsoleKey.Enter),
            code: "using System.ComponentModel.DataAnnotations;\n\nMember member = UI.Fill<Member>(\"New member\");" + MemberCode),
        Example.Of("Form", "Change an object", "Every field starts with the value that is there. Only the properties that you name are asked.",
            () => new Form<Member>(new Member("Ann", 34, DayOfWeek.Friday, false), "Profile").Number(m => m.Age).Select(m => m.Training).Press(ConsoleKey.Tab),
            code: """
                using System.ComponentModel.DataAnnotations;

                var ann = new Member("Ann", 34, DayOfWeek.Friday, SendNews: false);
                ann = new Form<Member>(ann, "Profile").Number(m => m.Age).Select(m => m.Training).Ask();
                """ + MemberCode),
    ];
}
