using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>A text with several lines.</summary>
public static class TextAreaExamples
{
    private const string Notes = "Faster export\n\n- Orders open in half the time\n- Two new themes";

    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("TextArea", "One line of code", "Enter starts a new line, Ctrl+D is the end. One line stays after the answer.",
            () => Asked.Both(new TextArea("Release notes").StartWith(Notes), new TextArea("Release notes").StartWith(Notes).Press(ConsoleKey.D, ConsoleModifiers.Control)),
            code: "string notes = UI.AskText(\"Release notes\");"),
        Asked.Of("TextArea", "Placeholder", "A quiet example as long as nothing is typed. The user cannot send an empty text.", "string message",
            () => new TextArea("Commit message").Placeholder("What did you change, and why?").Required()),
        Asked.Of("TextArea", "Largest length", "The counter gets a color when there is not much room left.", "string text",
            () => new TextArea("Short message").MaxLength(80),
            x => x.Type("The backup of tonight starts one hour later.\nNobody has to do anything.")),
        Asked.Of("TextArea", "Line numbers", "For small scripts and settings.", "string script",
            () => new TextArea("Script").LineNumbers().StartWith("dotnet build\ndotnet test\ndotnet publish")),
        Asked.Of("TextArea", "A chat", "Enter sends, and the field grows. Shift+Enter starts a new line where the terminal knows it, Ctrl+J and Alt+Enter everywhere.", "string message",
            () => new TextArea("You").EnterSends().Placeholder("Write a message"),
            x => x.Type("Hello Ann,\nthe new version is online.")),
        Asked.Of("TextArea", "Code in colors", "The colors change while you type.", "string config",
            () => new TextArea("Config").Language("json").StartWith("{\n  \"name\": \"shop\",\n  \"port\": 8080,\n  \"debug\": true\n}")),
        Asked.Of("TextArea", "The editor of the user", "Ctrl+O or F4 opens the text in the program from VISUAL or EDITOR, or in the one that you name.", "string mail",
            () => new TextArea("Mail").EditIn("code --wait").Help("Write to all customers."),
            x => x.Type("Hello,\n")),
        Asked.Of("TextArea", "Many lines", "A long text scrolls inside of the window.", "string log",
            () => new TextArea("Log").StartWith(string.Join("\n", Enumerable.Range(1, 40).Select(i => $"10:{i:00}  job {i} is done")))),
        Example.Of("TextArea", "In a form", "Enter is a new line here too, and Tab goes to the next field.",
            () => new Form("New release")
                .Text("version", "Version", x => x.StartWith("2.4.0"))
                .Question("notes", new TextArea("Notes").StartWith("Faster export\nTwo new themes"))
                .Confirm("mail", "Send a mail?")),
        .. Presets.Examples<PromptStyle>("TextArea", typeof(PromptStyles),
            style => new TextArea("Notes").StartWith("Faster export\nTwo new themes").Style(style).ShowKeys(false)),
    ];
}

/// <summary>Files and folders. The pictures use a list of files, so they are the same on every computer.</summary>
public static class FilePickerExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("FilePicker", "One line of code", "Enter opens a folder or takes a file, the left arrow goes up, letters filter. The answer is the whole path.",
            () => Asked.Both(new FilePicker("Which file?").From(files).Press(ConsoleKey.End),
                new FilePicker("Which file?").From(files).Press(ConsoleKey.End).Press(ConsoleKey.Enter)),
            code: "string file = UI.PickFile(\"Which file?\");"),
        Asked.Of("FilePicker", "Only some files", "Folders stay visible. StartIn(\"~/Pictures\") sets the first folder.", "string picture",
            () => new FilePicker("Which picture?").Only("*.png", "*.jpg").From(files),
            x => x.Press(ConsoleKey.DownArrow).Press(ConsoleKey.DownArrow)),
        Asked.Of("FilePicker", "Type to filter", "A path works too: \"2026/\", \"../\", \"~/\" and \"/etc/\" open that folder at once.", "string file",
            () => new FilePicker("Which file?").From(files),
            x => x.Type("img")),
        Asked.Of("FilePicker", "Many files", "Space chooses, also in more than one folder. Ctrl+A chooses all files.", "IReadOnlyList<string> attached",
            () => new FilePicker("Attach what?").From(files).Many(),
            x => x.Press(ConsoleKey.End).Type(" ").Press(ConsoleKey.UpArrow).Type(" ")),
        Asked.Of("FilePicker", "A folder", "Enter takes the folder and the right arrow opens it.", "string target",
            () => new FilePicker("Save where?").Folders().From(files),
            x => x.Press(ConsoleKey.DownArrow)),
        Asked.Of("FilePicker", "Hidden and newest", "Hidden files also come when the user types a point. The newest files are at the top.", "string file",
            () => new FilePicker("Which file?").ShowHidden().NewestFirst().From(files)),
        Asked.Of("FilePicker", "With a preview", "Preview() shows pictures and texts by itself. Any component can be there.", "string file",
            () => new FilePicker("Which file?").From(files)
                .Preview(path => new Pane(new TextPath(path)).Title("Selected")),
            x => x.Press(ConsoleKey.End)),
        Asked.Of("FilePicker", "Not from the disk", "The files of an archive or of a server. Paths of Windows get a list of drives.", "string file",
            () => new FilePicker("Restore what?").From(@"C:\Users\ann\cv.docx", @"D:\photos\cat.png")),
        .. Presets.Examples<SelectStyle>("FilePicker", typeof(SelectStyles),
            style => new FilePicker("Which file?").Only("*.png").Style(style).From(files).Press(ConsoleKey.End).ShowKeys(false)),
    ];
}
