using System.Globalization;

namespace Consolette.Cli;

/// <summary>
/// The commands that ask something. The question is drawn on the terminal, also when the output goes into a variable or
/// a pipe. Only the answer goes to the output.
/// </summary>
internal static class AskCommands
{
    private enum YesNo
    {
        Yes,
        No,
    }

    /// <summary>One line of a list: its number, what is shown, and what is printed when it is chosen.</summary>
    private sealed record Choice(int Number, string Name, string More, string Answer);

    /// <summary>What a list can choose from: words, lines, or rows with columns.</summary>
    private sealed record Choices(string? File, string From, string? Columns, string? Take, bool Unique)
    {
        public static UiOptions<Choices> Options(UiCommand command) => command
            .Option<string?>("file|f", "Read this file instead of the pipe", null).File()
            .Option("from", "What the items are: lines, or rows with columns", "lines").OneOf([.. Data.Formats])
            .Option<string?>("columns|c", "Of rows: show only these columns", null).Called("a,b")
            .Option<string?>("take", "Of rows: print this column as the answer, else the first one", null).Called("column")
            .Flag("unique", "Show equal items only once")
            .As((file, from, columns, take, unique) => new Choices(file, from, columns, take, unique));

        public List<Choice> Of(string[] words)
        {
            List<Choice> all;
            if (words.Length > 0 && words is not ["-"]) all = [.. words.Select((word, i) => new Choice(i + 1, word, "", word))];
            else
            {
                string text = Source.Piped(File) ?? throw new UiAppException("There is nothing to choose from. Send lines through a pipe, or give words.", 2);
                all = From == "lines"
                    ? [.. Source.Lines(text).Split('\n').Where(l => l.Trim().Length > 0).Select((line, i) => new Choice(i + 1, UI.Ansi(line).ToText(short.MaxValue).Trim(), "", line))]
                    : Rows(Data.Parse(text, From));
            }

            if (Unique) all = [.. all.DistinctBy(c => c.Answer)];
            return all.Count > 0 ? all : throw new UiAppException("There is nothing to choose from.", 1);
        }

        private List<Choice> Rows(Data data)
        {
            if (data.Rows.Count == 0) return []; // only the names of the columns, or nothing
            int take = Take is null ? 0 : data.Column(Take);
            Data shown = Columns is null ? data : data.Pick(Columns);
            int[] widths = [.. Enumerable.Range(0, shown.Headers.Count).Select(c => shown.Rows.Max(r => (r[c] ?? "").Length))];
            // The columns stand below each other: the first one is the name, the others are muted.
            return [.. shown.Rows.Select((row, i) => new Choice(i + 1, (row[0] ?? "").PadRight(shown.Headers.Count > 1 ? widths[0] : 0),
                string.Join("  ", row.Skip(1).Select((cell, c) => shown.IsNumeric(c + 1) ? (cell ?? "").PadLeft(widths[c + 1]) : (cell ?? "").PadRight(widths[c + 1]))).TrimEnd(),
                data.Rows[i][take] ?? ""))];
        }
    }

    public static void Add(UiCommand cui)
    {
        cui.Command("ask", "Asks for a text and prints the answer", c => c
            .Argument<string>("question", "The question")
            .Option<string?>("default|d", "The answer when only Enter is pressed", null).Called("text")
            .Option<string?>("value", "Text that is already typed and can be changed", null).Called("text")
            .Option<string?>("placeholder", "An example, shown while the answer is empty", null).Called("text")
            .Option<string?>("suggest", "Words that Tab completes", null).Called("a,b")
            .Flag("password", "Do not show the answer")
            .Flag("required", "Do not take an empty answer")
            .Option<PromptStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<PromptStyle>(typeof(PromptStyles))).Called("name")
            .Do(Ask)
            .Example("name=$(cui ask \"Your name\" --default Ann)", "Into a variable")
            .Example("token=$(cui ask Token --password)", "Nobody can read along")
            .ExitCode(130, "cancelled with Esc or Ctrl+C"));

        cui.Command("confirm", "Asks a question with yes or no", c => c
            .Argument<string>("question", "The question")
            .Option<YesNo?>("default|d", "The answer when only Enter is pressed", null)
            .Option<string?>("yes", "Another word for yes", null).Called("text")
            .Option<string?>("no", "Another word for no", null).Called("text")
            .Option<ConfirmStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<ConfirmStyle>(typeof(ConfirmStyles))).Called("name")
            .Do(Confirm)
            .Example("cui confirm \"Deploy to production?\" && ./deploy.sh", "Go on only after a yes")
            .ExitCode(0, "yes").ExitCode(1, "no").ExitCode(130, "cancelled with Esc or Ctrl+C"));

        cui.Command("select", "Shows a list and prints what is chosen", c => c
            .Arguments<string>("items", "The items; without them the lines of the pipe")
            .Group("Items", Choices.Options)
            .Option<string?>("title|t", "A text above the list", null)
            .Flag("many|m", "Choose several with Space, one line for each")
            .Option<string?>("chosen", "Items that are chosen at the beginning", null).Called("a,b")
            .Flag("index", "Print the number of the item, beginning with 1")
            .Option<SelectStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<SelectStyle>(typeof(SelectStyles))).Called("name")
            .Do(Select)
            .Example("env=$(cui select dev staging production --title \"Where to?\")", "From words")
            .Example("git branch --format='%(refname:short)' | cui select | xargs git switch", "From a pipe into a pipe")
            .Example("docker ps | cui select --from columns --columns NAMES,IMAGE --take \"CONTAINER ID\"", "Rows of another command")
            .ExitCode(130, "cancelled with Esc or Ctrl+C"));

        cui.Command("search", "Finds a line in a long list while you type", c => c
            .Arguments<string>("items", "The items; without them the lines of the pipe")
            .Group("Items", Choices.Options)
            .Option<string?>("title|t", "A text before the search", null)
            .Option<string?>("query|q", "Text that is already typed", null).Called("text")
            .Flag("many|m", "Choose several with Space, one line for each")
            .Flag("index", "Print the number of the item, beginning with 1")
            .Do(Search)
            .Example("git ls-files | cui search --title Open | xargs code", "Open a file of a project")
            .ExitCode(130, "cancelled with Esc or Ctrl+C"));

        cui.Command("folder", "Finds a folder while you type and prints it", c => c
            .Argument("start", "Look in this folder", ".").Folder()
            .Flag("hidden", "Also hidden folders")
            .Do((start, hidden) => FindPath(start, hidden, folders: true, null))
            .Example("cd \"$(cui folder ~/Projects)\"", "Or shorter: ui_cd ~/Projects")
            .ExitCode(130, "cancelled with Esc or Ctrl+C"));

        cui.Command("file", "Finds a file while you type and prints it", c => c
            .Argument("start", "Look in this folder", ".").Folder()
            .Flag("hidden", "Also hidden files")
            .Option<string?>("only", "Only files like this", null).Called("*.md")
            .Do((start, hidden, only) => FindPath(start, hidden, folders: false, only))
            .Example("nano \"$(cui file)\"", "Edit it")
            .ExitCode(130, "cancelled with Esc or Ctrl+C"));
    }

    // On a terminal the answer stands below the question anyway, so the question leaves nothing there.
    private static bool ShowsAnswer => UI.Output.IsInteractive;

    private static void Ask(string question, string? standard, string? value, string? placeholder, string? suggest, bool password, bool required, PromptStyle? style)
    {
        if (password)
        {
            PasswordBox secret = Common(new PasswordBox(question), style);
            if (required) secret.Required();
            if (standard is not null) secret.Default(standard);
            UI.Write(Answer(secret));
            return;
        }

        TextBox box = Common(new TextBox(question), style).Placeholder(placeholder ?? "");
        if (standard is not null) box.Default(standard);
        if (value is not null) box.StartWith(value);
        if (suggest is not null) box.Suggest(suggest.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
        if (required) box.Required();
        UI.Write(Answer(box));
    }

    /// <summary>Asks on the terminal. Without one, for example in a scheduled job, the answer comes from the input or is the default.</summary>
    private static TResult Answer<TPrompt, TResult>(Prompt<TPrompt, TResult> prompt) where TPrompt : Prompt<TPrompt, TResult>
    {
        try
        {
            return prompt.Ask();
        }
        catch (InvalidOperationException e)
        {
            throw new UiAppException($"Nobody can answer here: there is no terminal. {(e.Message.StartsWith("The answer", StringComparison.Ordinal) ? e.Message : "")}".TrimEnd(), 1);
        }
    }

    private static TPrompt Common<TPrompt, TResult>(Prompt<TPrompt, TResult> prompt, PromptStyle? style) where TPrompt : Prompt<TPrompt, TResult>
    {
        prompt.LeaveNothing(ShowsAnswer);
        return style is null ? (TPrompt)prompt : prompt.Style(style);
    }

    private static int Confirm(string question, YesNo? standard, string? yes, string? no, ConfirmStyle? style)
    {
        var confirm = new Confirm(question);
        if (standard is { } word) confirm.Default(word == YesNo.Yes);
        if (yes is not null) confirm.Yes(yes);
        if (no is not null) confirm.No(no);
        if (style is not null) confirm.Style(style);
        return Answer(confirm) ? 0 : 1;
    }

    private static void Select(string[] items, Choices choices, string? title, bool many, string? chosen, bool index, SelectStyle? style)
    {
        List<Choice> all = choices.Of(items);
        string[] before = chosen?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) ?? [];
        if (many)
        {
            var several = Filled<MultiSelect<Choice>, IReadOnlyList<Choice>>(new MultiSelect<Choice>(Label(title)), all);
            several.Preselect(c => before.Contains(c.Answer, StringComparer.Ordinal));
            if (style is not null) several.Style(style);
            Print(Answer(several), index);
            return;
        }

        var one = Filled<Select<Choice>, Choice>(new Select<Choice>(Label(title)), all);
        int first = all.FindIndex(c => before.Contains(c.Answer, StringComparer.Ordinal));
        if (first > 0) one.Selected(first);
        if (style is not null) one.Style(style);
        Print([Answer(one)], index);
    }

    private static void Search(string[] items, Choices choices, string? title, string? query, bool many, bool index)
    {
        List<Choice> all = choices.Of(items);
        if (many)
        {
            var several = Filled<MultiSelect<Choice>, IReadOnlyList<Choice>>(new MultiSelect<Choice>(Label(title)), all);
            if (query is not null) several.Type(query);
            Print(Answer(several), index);
            return;
        }

        var one = Filled<SearchBox<Choice>, Choice>(new SearchBox<Choice>(title ?? "Search"), all).Placeholder("type to search");
        if (query is not null) one.Type(query);
        Print([Answer(one)], index);
    }

    private static StyledLine? Label(string? title) => title is null ? null : UI.Line(title);

    private static TList Filled<TList, TResult>(ListPrompt<TList, Choice, TResult> list, List<Choice> items) where TList : ListPrompt<TList, Choice, TResult>
    {
        list.LeaveNothing(ShowsAnswer);
        list.Show(c => c.More.Length > 0 ? UI.Line(c.Name).Muted("  " + c.More) : UI.Line(c.Name));
        return list.Items(items);
    }

    private static void Print(IEnumerable<Choice> chosen, bool index)
    {
        foreach (Choice choice in chosen) UI.Write(index ? choice.Number.ToString(CultureInfo.InvariantCulture) : choice.Answer);
    }

    private static void FindPath(string start, bool hidden, bool folders, string? only)
    {
        if (!Directory.Exists(start)) throw new UiAppException($"There is no folder \"{start}\".", 2);
        List<string> found = Paths.Below(start, hidden, folders, only);
        if (found.Count == 0) throw new UiAppException(folders ? $"There are no folders in \"{start}\"." : $"There are no files like this in \"{start}\".", 1);
        string answer = Answer(new SearchBox<string>(folders ? "Folder" : "File").Items(found).Placeholder("type to search").LeaveNothing(ShowsAnswer));
        // The path begins the way the start was written, so it also works after "cd" or in a script.
        UI.Write(start is "." or "./" ? answer : Path.Combine(start, answer));
    }
}
