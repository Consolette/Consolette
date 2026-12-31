namespace Consolette.Cli;

/// <summary>The commands that ask for a text, for yes or no, and with buttons.</summary>
internal static class AskCommands
{
    private enum YesNo
    {
        Yes,
        No,
    }

    public static void Add(UiCommand cui)
    {
        cui.AddCommand("ask", "Asks for a text and prints the answer", c => c
            .Argument<string>("question", "The question")
            .Option<string?>("default|d", "The answer when only Enter is pressed", null).Called("text")
            .Option<string?>("value", "Text that is already typed and can be changed", null).Called("text")
            .Option<string?>("placeholder", "An example, shown while the answer is empty", null).Called("text")
            .Option<string?>("suggest", "Words that Tab completes", null).Called("a,b")
            .Flag("password", "Do not show the answer")
            .Group("Good answers", AnswerCheck.Options)
            .Option<PromptStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<PromptStyle>(typeof(PromptStyles))).Called("name")
            .Do(Ask)
            .Example("name=$(cui ask \"Your name\" --default Ann)", "Into a variable")
            .Example("token=$(cui ask Token --password)", "Nobody can read along")
            .Example("version=$(cui ask Version --match '^[0-9]+\\.[0-9]+$' --hint 'Write it like 1.2')", "Only a good answer")
            .ExitCode(Questions.CancelledCode, Questions.Cancelled));

        cui.AddCommand("write", "Asks for a long text, with more than one line", c => c
            .Argument<string>("question", "The question")
            .Option<string?>("file|f", "Start with the text of this file; without it with the text of the pipe", null).File()
            .Option<string?>("placeholder", "An example, shown while the text is empty", null).Called("text")
            .Option<string?>("language|l", "Color it as code of this language", null).Called("name")
            .Flag("numbers", "Numbers before the lines")
            .Flag("required", "Do not take an empty text")
            .Option<PromptStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<PromptStyle>(typeof(PromptStyles))).Called("name")
            .Do(Write)
            .Example("cui write \"What did you change?\" | git commit -F -", "Ctrl+D ends the text")
            .Example("git log -1 --format=%B | cui write Message | git commit --amend -F -", "Start with a text that is already there")
            .ExitCode(Questions.CancelledCode, Questions.Cancelled));

        cui.AddCommand("confirm", "Asks a question with yes or no", c => c
            .Argument<string>("question", "The question")
            .Option<YesNo?>("default|d", "The answer when only Enter is pressed", null)
            .Option<string?>("yes", "Another word for yes", null).Called("text")
            .Option<string?>("no", "Another word for no", null).Called("text")
            .Option<string?>("type", "Yes only when somebody types this word, before something that cannot be undone", null).Called("word")
            .Option<ConfirmStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<ConfirmStyle>(typeof(ConfirmStyles))).Called("name")
            .Do(Confirm)
            .Example("cui confirm \"Deploy to production?\" && ./deploy.sh", "Go on only after a yes")
            .Example("cui confirm \"Delete the database?\" --type prod || exit", "Nobody says yes to this by accident")
            .ExitCode(0, "Yes").ExitCode(1, "No").ExitCode(Questions.CancelledCode, Questions.Cancelled));

        cui.AddCommand("dialog", "Asks with a text and buttons", c => c
            .Argument<string>("title", "The question")
            .Arguments<string>("text", "More about it; \"-\" takes the text of the pipe")
            .Options<string>("button|b", "A button of your own. Its text is printed").Called("text")
            .Option("tone", "The color of the first button", Tone.Accent)
            .Option<DialogStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<DialogStyle>(typeof(DialogStyles))).Called("name")
            .Do(Dialog)
            .Example("cui dialog \"Delete 3 files?\" \"This cannot be undone.\" --tone error && rm a b c", "Yes and No, as an exit code")
            .Example("answer=$(cui dialog \"Save the changes?\" -b Save -b Discard -b Cancel)", "Your own buttons")
            .ExitCode(0, "Yes, or a button of your own").ExitCode(1, "No").ExitCode(Questions.CancelledCode, "Cancelled with Ctrl+C"));
    }

    private static void Ask(string question, string? standard, string? value, string? placeholder, string? suggest, bool password, AnswerCheck good, PromptStyle? style)
    {
        Func<string, string?>? fits = good.Fits();
        if (password)
        {
            var secret = new PasswordBox(question);
            if (good.Required) secret.Required();
            Program.Raw(secret.If(fits, (box, check) => box.Validate(check)).If(standard, (box, text) => box.Default(text)).If(style, (box, look) => box.Style(look)).Answer());
            return;
        }

        var name = new TextBox(question);
        if (good.Required) name.Required();
        Program.Raw(name.Placeholder(placeholder ?? "").Suggest(Source.Parts(suggest)).If(fits, (box, check) => box.Validate(check))
            .If(standard, (box, text) => box.Default(text)).If(value, (box, text) => box.StartWith(text)).If(style, (box, look) => box.Style(look)).Answer());
    }

    private static void Write(string question, string? file, string? placeholder, string? language, bool numbers, bool required, PromptStyle? style)
    {
        var area = new TextArea(question);
        if (required) area.Required();
        Program.Raw(area.LineNumbers(numbers).Placeholder(placeholder ?? "").StartWith(Source.Lines(Source.Piped(file) ?? ""))
            .If(language, (box, name) => box.Language(name)).If(style, (box, look) => box.Style(look)).Answer());
    }

    private static int Confirm(string question, YesNo? standard, string? yes, string? no, string? type, ConfirmStyle? style) =>
        new Confirm(question)
            .If(standard, (box, word) => box.Default(word == YesNo.Yes)).If(yes, (box, word) => box.Yes(word)).If(no, (box, word) => box.No(word))
            .If(type, (box, word) => box.MustType(word)).If(style, (box, look) => box.Style(look)).Answer(prints: false) ? 0 : 1;

    private static int Dialog(string title, string[] text, string[] buttons, Tone tone, DialogStyle? style)
    {
        const string Yes = "Yes", No = "No";
        bool own = buttons.Length > 0;
        Dialog dialog = new Dialog(title).If(style, (box, look) => box.Style(look));
        if (text.Length > 0) dialog.Show(UI.Ansi(Source.TextOf(text, null)));
        foreach (var (i, button) in (own ? buttons : [Yes, No]).Index()) dialog.Button(button, i == 0 ? tone : Tone.Accent);
        string answer = dialog.Answer();
        if (own) Program.Raw(answer);
        return own || answer == Yes ? 0 : 1;
    }
}
