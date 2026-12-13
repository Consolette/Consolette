namespace Consolette;

// Files, folders and long texts.
public static partial class UI
{
    /// <summary>
    /// Asks for a text with several lines: <c>string notes = UI.AskText("Release notes");</c>. Enter starts a new line and Ctrl+D ends the
    /// text. A pipe gives all of its lines.
    /// </summary>
    /// <param name="question">The question.</param>
    /// <param name="startWith">A text that the user can change.</param>
    /// <param name="placeholder">A quiet example as long as nothing is typed.</param>
    public static string AskText(string question, string? startWith = null, string? placeholder = null) => LongText(question, startWith, placeholder).Ask();

    /// <summary>Asks for a text with several lines without blocking the thread.</summary>
    public static Task<string> AskTextAsync(string question, string? startWith = null, string? placeholder = null, CancellationToken cancellationToken = default) =>
        LongText(question, startWith, placeholder).AskAsync(cancellationToken);

    /// <summary>
    /// Lets the user choose a file and returns its whole path: <c>string picture = UI.PickFile("Which picture?", "*.png", "*.jpg");</c>.
    /// It starts in the folder of the program; <c>new FilePicker("...").StartIn("~/Pictures")</c> starts somewhere else.
    /// </summary>
    /// <param name="question">The question.</param>
    /// <param name="only">Shows only files with these names, for example "*.png". Nothing: all files.</param>
    public static string PickFile(string question = "File", params string[] only) => new FilePicker(question).Only(only).Ask();

    /// <summary>Lets the user choose some files with Space and returns their whole paths.</summary>
    /// <param name="question">The question.</param>
    /// <param name="only">Shows only files with these names, for example "*.png". Nothing: all files.</param>
    public static IReadOnlyList<string> PickFiles(string question = "Files", params string[] only) => new MultiFilePicker(question).Only(only).Ask();

    /// <summary>Lets the user choose a folder and returns its whole path.</summary>
    /// <param name="question">The question.</param>
    /// <param name="startIn">The first folder, "~" is the folder of the user. Null: the folder of the program.</param>
    public static string PickFolder(string question = "Folder", string? startIn = null) => new FilePicker(question).StartIn(startIn ?? string.Empty).Folders().Ask();

    private static TextArea LongText(string question, string? startWith, string? placeholder) =>
        new TextArea(question).StartWith(startWith ?? string.Empty).Placeholder(placeholder ?? string.Empty);
}
