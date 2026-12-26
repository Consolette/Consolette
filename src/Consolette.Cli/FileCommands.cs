namespace Consolette.Cli;

/// <summary>The commands that ask for files and folders.</summary>
internal static class FileCommands
{
    public static void Add(UiCommand cui)
    {
        cui.AddCommand("file", "Finds a file while you type and prints it", c => c
            .Argument("start", "Look in this folder", ".").Folder()
            .Flag("hidden", "Also hidden files")
            .Option<string?>("only", "Only files like this", null).Called("*.md")
            .Flag("many|m", "Choose several with Space, one line for each")
            .Flag("walk|w", "Go from folder to folder, with a preview, and not through all files at once")
            .Option<string?>("title|t", "The question", null)
            .Do((start, hidden, only, many, walk, title) => Find(start, hidden, folders: false, only, many, walk, title ?? (many ? "Files" : "File")))
            .Example("nano \"$(cui file)\"", "Edit it")
            .Example("cui file ~/Pictures --only \"*.png\" --walk", "Go through the folders and see the pictures")
            .ExitCode(Questions.CancelledCode, Questions.Cancelled));

        cui.AddCommand("folder", "Finds a folder while you type and prints it", c => c
            .Argument("start", "Look in this folder", ".").Folder()
            .Flag("hidden", "Also hidden folders")
            .Flag("many|m", "Choose several with Space, one line for each")
            .Flag("walk|w", "Go from folder to folder, and not through all of them at once")
            .Option<string?>("title|t", "The question", null)
            .Do((start, hidden, many, walk, title) => Find(start, hidden, folders: true, null, many, walk, title ?? (many ? "Folders" : "Folder")))
            .Example("cd \"$(cui folder ~/Projects)\"", "Or shorter: ui_cd ~/Projects")
            .ExitCode(Questions.CancelledCode, Questions.Cancelled));
    }

    private static void Find(string start, bool hidden, bool folders, string? only, bool many, bool walk, string title)
    {
        if (!Directory.Exists(start)) throw new UiAppException($"There is no folder \"{start}\".", 2);
        foreach (string path in walk ? Walk(start, hidden, folders, only, many, title) : Search(start, hidden, folders, only, many, title)) Program.Raw(path);
    }

    private static IReadOnlyList<string> Walk(string start, bool hidden, bool folders, string? only, bool many, string title)
    {
        if (many) return Set(new MultiFilePicker(title)).Answer();
        return [Set(new FilePicker(title)).Answer()];

        TPicker Set<TPicker, TResult>(FilePrompt<TPicker, TResult> picker) where TPicker : FilePrompt<TPicker, TResult>
        {
            if (folders) picker.Folders();
            else picker.Preview();
            return picker.StartIn(start).ShowHidden(hidden).If(only, (files, name) => files.Only(name));
        }
    }

    private static IEnumerable<string> Search(string start, bool hidden, bool folders, string? only, bool many, string title)
    {
        List<string> found = Paths.Below(start, hidden, folders, only);
        if (found.Count == 0) throw new UiAppException(folders ? $"There are no folders in \"{start}\"." : $"There are no files like this in \"{start}\".", 1);
        IReadOnlyList<string> chosen = many
            ? new MultiSelect<string>(title).Items(found).Answer()
            : [new SearchBox<string>(title).Items(found).Placeholder("type to search").Answer()];
        // The path begins the way the start was written, so it also works after "cd" or in a script.
        return start is "." or "./" ? chosen : chosen.Select(path => Path.Combine(start, path));
    }
}
