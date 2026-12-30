using System.Runtime.CompilerServices;
using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>
/// A question in one moment: the picture shows it with some keys pressed, the code is what a user writes to ask it.
/// Both come from the same lambda, so they cannot differ.
/// </summary>
internal static class Asked
{
    public static Example Of<T>(string component, string name, string description, string variable, Func<T> question,
        Func<T, UiComponent>? keys = null, [CallerArgumentExpression(nameof(question))] string code = "") where T : UiComponent
    {
        string snippet = Example.Snippet(code);
        return new Example
        {
            Component = component,
            Name = name,
            Description = description,
            Build = _ => keys is null ? question() : keys(question()),
            Code = $"{variable} = {snippet[..^".Print();".Length]}.Ask();",
        };
    }

    /// <summary>The question and below it the line that stays after the answer.</summary>
    public static UiComponent Both(UiComponent open, UiComponent done) => new Stack(open, done).Gap(1);
}

/// <summary>One line of text.</summary>
public static class TextBoxExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("TextBox", "One line of code", "While you type, and the one line that stays after Enter.",
            () => Asked.Both(new TextBox("Project name").Type("billing"), new TextBox("Project name").Type("billing").Press(ConsoleKey.Enter)),
            code: "string name = UI.Ask(\"Project name\");"),
        Asked.Of("TextBox", "Default value", "Enter without text takes the default.", "string name",
            () => new TextBox("Project name").Default("shop")),
        Asked.Of("TextBox", "Check the answer", "Return a message, or null when the text is fine. The question waits for a better answer.", "string name",
            () => new TextBox("Project name")
                .Help("Small letters, no blanks.")
                .Validate(x => x.Contains(' ') ? "No blanks please" : null),
            x => x.Type("my shop").Press(ConsoleKey.Enter)),
        Asked.Of("TextBox", "Suggestions", "The best match is shown behind the cursor. Tab or the right arrow takes it.", "string branch",
            () => new TextBox("Branch").Suggest("main", "feature/login", "feature/logout"),
            x => x.Type("ma")),
        Asked.Of("TextBox", "Suggestions with a text", "When more than one fits, a list appears. Tab and the arrows go through it, and letters may be left out.", "string command",
            () => new TextBox("Command").Suggest(("start", "Starts the server"), ("status", "Shows what runs"), ("stop", "Stops the server"), ("logs", "Shows the last lines")),
            x => x.Type("st").Press(ConsoleKey.Tab)),
        Asked.Of("TextBox", "Mark and copy", "Shift and an arrow marks letters, with Ctrl whole words, and Ctrl+A twice marks everything. Ctrl+V puts it into any field.", "string title",
            () => new TextBox("Title"),
            x => x.Type("Faster export for large orders").Press(ConsoleKey.LeftArrow, ConsoleModifiers.Control | ConsoleModifiers.Shift).Press(ConsoleKey.LeftArrow, ConsoleModifiers.Control | ConsoleModifiers.Shift)),
        Asked.Of("TextBox", "Your own objects", "For a line with several words the word at the cursor counts.", "string names",
            () => new TextBox("Restart").Suggest(servers, s => s.Name, s => s.Region),
            x => x.Type("db-1, api").Press(ConsoleKey.Tab)),
        Asked.Of("TextBox", "Older answers", "History keeps them in a file of the user. The arrow up brings them back, Ctrl+R looks for one.", "string query",
            () => new TextBox("Query").History(["select name from users", "delete from logs", "select id from orders"]),
            x => x.Type("select").Press(ConsoleKey.R, ConsoleModifiers.Control)) with { Code = "string query = new TextBox(\"Query\").History(\"shop\").Ask();" },
        Asked.Of("TextBox", "Code in colors", "All languages of the code view work, in a TextArea too.", "string query",
            () => new TextBox("Query").Language("sql"),
            x => x.Type("select name from users where age > 18")),
        Asked.Of("TextBox", "What was understood", "Preview shows a text or any component below the field after every key.", "string when",
            () => new TextBox("When").Preview(x => DateOnly.TryParseExact(x, "yyyy-MM-dd", out DateOnly day) ? $"That is a {day.DayOfWeek}" : null),
            x => x.Type("2027-03-08")),
        Asked.Of("TextBox", "A fixed form", "# is a digit, ? a letter and * both. The user types only these.", "string phone",
            () => new TextBox("Phone").Pattern("+353 ## ### ####"),
            x => x.Type("9912")),
        Asked.Of("TextBox", "Only some answers", "Other answers are refused with a message.", "string target",
            () => new TextBox("Deploy to").OneOf("dev", "staging", "prod").Default("dev")),
        Asked.Of("TextBox", "A date", "Every type that can be read from text works: dates, times, numbers, Guid.", "DateOnly start",
            () => new TextBox<DateOnly>("Start"),
            x => x.Type("tomorrow").Press(ConsoleKey.Enter)),
        Asked.Of("TextBox", "Check on a server", "The question shows that it is checking and stays on the screen.", "string user",
            () => new TextBox("User name")
                .ValidateAsync(async x =>
                {
                    await Task.Delay(300); // ask your server
                    return x == "ann" ? "This name is taken" : null;
                }),
            x => x.Type("ann-2")),
        Example.Of("TextBox", "Inside a pane", "A question is a component like all others.",
            () => new Pane(new TextBox("Project name").Placeholder("my-shop")).Title("Step 1 of 3")),
        .. Presets.Examples<PromptStyle>("TextBox", typeof(PromptStyles),
            style => new TextBox("Project name").Help("Shown in the menu.").Style(style).Type("billing")),
    ];
}

/// <summary>Text that nobody may see.</summary>
public static class PasswordBoxExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("PasswordBox", "One line of code", "The line that stays always has 8 signs, so nobody sees how long the password is.",
            () => Asked.Both(new PasswordBox("Password").Type("horse"), new PasswordBox("Password").Type("horse").Press(ConsoleKey.Enter)),
            code: "string password = UI.AskPassword(\"Password\");"),
        Asked.Of("PasswordBox", "Another sign", "Any character can stand for the letters.", "string password",
            () => new PasswordBox("Password").Mask('*'),
            x => x.Type("secret-1")),
        Asked.Of("PasswordBox", "Show nothing", "Not even the length is visible while typing.", "string password",
            () => new PasswordBox("Password").ShowNothing().Help("Nothing appears while you type."),
            x => x.Type("secret-1")),
        Asked.Of("PasswordBox", "Rules", "Tell the user what is missing.", "string password",
            () => new PasswordBox("New password")
                .Validate(x => x.Length >= 8, "At least 8 characters")
                .Validate(x => x.Any(char.IsDigit), "At least one number"),
            x => x.Type("secret").Press(ConsoleKey.Enter)),
        Asked.Of("PasswordBox", "A new password", "It is typed two times and compared. Ctrl+T shows it.", "string password",
            () => new PasswordBox("New password").Twice().Peek(),
            x => x.Type("horse").Press(ConsoleKey.Enter).Type("hor")),
        Asked.Of("PasswordBox", "Boxed", "All styles of the text question fit here too.", "string password",
            () => new PasswordBox("Password").Style(PromptStyles.Boxed),
            x => x.Type("secret-1")),
    ];
}

/// <summary>Whole and decimal numbers.</summary>
public static class NumberBoxExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("NumberBox", "One line of code", "Letters are not accepted. The type of the default is the type of the answer.",
            () => Asked.Both(new NumberBox("Port").Default(8080), new NumberBox("Port").Default(8080).Press(ConsoleKey.Enter)),
            code: "int port = UI.Ask(\"Port\", 8080);"),
        Asked.Of("NumberBox", "Smallest and largest", "The limits are shown, and a number outside of them is refused.", "long memory",
            () => new NumberBox("Memory").Range(1, 64).Unit("GB"),
            x => x.Type("128").Press(ConsoleKey.Enter)),
        Asked.Of("NumberBox", "Steps", "The arrows up and down change the number.", "decimal price",
            () => new NumberBox<decimal>("Price").Min(0).Step(0.5m).Unit("EUR"),
            x => x.Type("12.5").Press(ConsoleKey.UpArrow)),
        Asked.Of("NumberBox", "Your own check", "Checks work like in every other question.", "long workers",
            () => new NumberBox("Workers").Validate(x => x % 2 == 0, "Only even numbers"),
            x => x.Type("7").Press(ConsoleKey.Enter)),
        Asked.Of("NumberBox", "With a time limit", "After 10 seconds the default is taken, good for scripts.", "long port",
            () => new NumberBox("Port").Default(443).Timeout(TimeSpan.FromSeconds(10))),
        Asked.Of("NumberBox", "Bar", "All styles of the text question fit here too.", "long amount",
            () => new NumberBox("Amount").Unit("pieces").Style(PromptStyles.Bar),
            x => x.Type("24")),
    ];
}

/// <summary>One item of a list.</summary>
public static class SelectExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Select", "One line of code", "Arrows move, letters filter, Enter takes the item.",
            () => Asked.Both(new Select<string>("Region").Items("London", "Durham", "Leeds").Selected(1),
                new Select<string>("Region").Items("London", "Durham", "Leeds").Selected(1).Press(ConsoleKey.Enter)),
            code: "string region = UI.Select(\"Region\", [\"London\", \"Durham\", \"Leeds\"]);"),
        Asked.Of("Select", "Your own objects", "Groups, a text beside the item, and items that cannot be chosen now.", "Server server",
            () => new Select<Server>("Restart which server?")
                .Items(servers, s => s.Name)
                .GroupBy(s => s.Region)
                .Describe(s => $"{s.Cpu}% busy")
                .Disable(s => s.Online ? null : "is offline"),
            x => x.Selected(2)),
        Asked.Of("Select", "Type to filter", "The letters that fit are marked. Capital letters do not matter.", "Server server",
            () => new Select<Server>("Server").Items(servers, s => s.Name).Describe(s => s.Region),
            x => x.Type("w1")),
        Asked.Of("Select", "Groups in groups", "Give the groups by hand when the items have no field for them.", "string city",
            () => new Select<string>("City")
                .Group("Europe", europe => europe
                    .Group("England", "London", "Leeds")
                    .Group("Italy", "Rome"))
                .Group("Asia", "Tokyo")),
        Asked.Of("Select", "One key for each item", "The marked letter takes the item at once.", "string todo",
            () => new Select<string>("The file exists").Items("Overwrite", "Skip", "Quit").Shortcuts()),
        Asked.Of("Select", "With a preview", "Any component can show more about the item under the cursor.", "Server server",
            () => new Select<Server>("Server")
                .Items(servers, s => s.Name)
                .Preview(s => new Pane($"{s.Cpu}% busy", s.Online ? "online" : "offline").Title(s.Region))),
        .. Presets.Examples<SelectStyle>("Select", typeof(SelectStyles),
            style => new Select<string>("Size").Items("Small", "Medium", "Large").Selected(1).Style(style)),
    ];
}

/// <summary>Several items of a list.</summary>
public static class MultiSelectExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("MultiSelect", "One line of code", "Space chooses, Ctrl+A chooses all, Enter is the end.",
            () => Asked.Both(new MultiSelect<string>("Extras").Items("Tests", "Docker", "Docs").Type(" ").Press(ConsoleKey.DownArrow).Type(" "),
                new MultiSelect<string>("Extras").Items("Tests", "Docker", "Docs").Type(" ").Press(ConsoleKey.DownArrow).Type(" ").Press(ConsoleKey.Enter)),
            code: "IReadOnlyList<string> extras = UI.SelectMany(\"Extras\", [\"Tests\", \"Docker\", \"Docs\"]);"),
        Asked.Of("MultiSelect", "Choose whole groups", "Space on a group chooses all its items.", "IReadOnlyList<Server> chosen",
            () => new MultiSelect<Server>("Update which servers?")
                .Items(servers, s => s.Name)
                .GroupBy(s => s.Region)
                .Disable(s => s.Online ? null : "is offline")
                .Preselect(s => s.Region == "London"),
            x => x.Selected(2)),
        Asked.Of("MultiSelect", "At least and at most", "The question says what is missing.", "IReadOnlyList<string> days",
            () => new MultiSelect<string>("Backup on").Items("Monday", "Wednesday", "Friday").Min(1).Max(2),
            x => x.Press(ConsoleKey.Enter)),
        .. Presets.Examples<SelectStyle>("MultiSelect", typeof(SelectStyles),
            style => new MultiSelect<string>("Extras").Items("Tests", "Docker", "Docs").Preselect("Docker").Style(style).ShowKeys(false)),
    ];
}

/// <summary>A long list with a search field.</summary>
public static class SearchBoxExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("SearchBox", "One line of code", "Type a part of the name. The best match is at the top.",
            () => new SearchBox<string>("City").Items("London", "Leeds", "Lerwick", "Lewes", "Durham", "Bury", "Bolton").Type("du"),
            code: "string city = UI.Search(\"City\", [\"London\", \"Leeds\", \"Lerwick\", \"Lewes\", \"Durham\", \"Bury\", \"Bolton\"]);"),
        Asked.Of("SearchBox", "Before you type", "The window decides how many rows are visible.", "int number",
            () => new SearchBox<int>("Order").Items(Enumerable.Range(1001, 200), x => $"Order {x}").Placeholder("type a number")),
        Asked.Of("SearchBox", "Search in more fields", "The text that is searched does not have to be the text that is shown.", "Server server",
            () => new SearchBox<Server>("Server")
                .Items(servers, s => s.Name)
                .Describe(s => s.Region)
                .SearchBy(s => $"{s.Name} {s.Region}"),
            x => x.Type("dur")),
        Asked.Of("SearchBox", "Items from your code", "Ask a database or a server for the items of every text.", "string file",
            () => new SearchBox<string>("File").Source(text => ["Cart.cs", "Checkout.cs", $"{text}.cs"]),
            x => x.Type("Order")),
        Asked.Of("SearchBox", "Nothing found", "The question stays open and says so.", "string city",
            () => new SearchBox<string>("City").Items("London", "Leeds", "Durham"),
            x => x.Type("xyz")),
        Asked.Of("SearchBox", "Boxed", "All styles of the lists fit here too.", "string city",
            () => new SearchBox<string>("City").Items("London", "Leeds", "Durham").Style(SelectStyles.Boxed),
            x => x.Type("s")),
    ];
}

/// <summary>Yes or no.</summary>
public static class ConfirmExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Confirm", "One line of code", "One key is enough: y or n. Enter takes the default.",
            () => Asked.Both(new Confirm("Use Docker?").Default(true), new Confirm("Use Docker?").Type("y")),
            code: "bool docker = UI.Confirm(\"Use Docker?\", defaultToYes: true);"),
        Asked.Of("Confirm", "Your own words", "The first letters are the keys.", "bool keep",
            () => new Confirm("What about the old file?").Yes("Keep").No("Delete").Default(true).Style(ConfirmStyles.Buttons)),
        Example.Of("Confirm", "Type a word", "For something that cannot be undone. Only the word says yes, Enter alone says no.",
            () => new Confirm("Delete the database?").MustType("prod").Type("prod"),
            code: "if (UI.Confirm(\"Delete the database?\", mustType: \"prod\")) UI.Ok(\"Deleted\");"),
        .. Presets.Examples<ConfirmStyle>("Confirm", typeof(ConfirmStyles),
            style => new Confirm("Deploy version 2.4 now?").Default(true).Style(style)),
    ];
}

/// <summary>Several questions on one screen.</summary>
public static class FormExamples
{
    private static Form User() => new Form("New user")
        .Text("name", "Name", x => x.Required())
        .Number("age", "Age", x => x.Range(18, 99))
        .Select("role", "Role", ["Developer", "Designer", "Manager"])
        .Confirm("news", "Send news?")
        .Submit("Create");

    private const string UserCode = """
        FormAnswers user = new Form("New user")
            .Text("name", "Name", x => x.Required())
            .Number("age", "Age", x => x.Range(18, 99))
            .Select("role", "Role", ["Developer", "Designer", "Manager"])
            .Confirm("news", "Send news?")
            .Submit("Create")
            .Ask();

        """;

    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Form", "Several questions", "Tab and Enter go to the next field, Shift+Tab goes back.",
            () => User().Type("Ann").Press(ConsoleKey.Enter).Type("34"),
            code: UserCode + "UI.Ok($\"{user.Text(\"name\")} is {user.Number(\"age\")}\");"),
        Example.Of("Form", "Mistakes", "Every field has its own checks. The form ends only when all are fine.",
            () => User().Type("Ann").Press(ConsoleKey.Enter).Type("12").Press(ConsoleKey.Enter),
            code: UserCode + "string role = user.Get<string>(\"role\");"),
        Example.Of("Form", "A list in a form", "The list opens when the cursor is on it.",
            () => User().Type("Ann").Press(ConsoleKey.Enter).Type("34").Press(ConsoleKey.Enter).Press(ConsoleKey.DownArrow),
            code: UserCode + "bool news = user.Yes(\"news\");"),
        Example.Of("Form", "After the answer", "One line stays on the screen.",
            () => User().Type("Ann").Press(ConsoleKey.Enter).Type("34").Press(ConsoleKey.Enter).Press(ConsoleKey.Enter).Press(ConsoleKey.Enter).Press(ConsoleKey.Enter),
            code: UserCode + "foreach (string name in user.Names) UI.Print($\"{name}: {user[name]}\");"),
        Asked.Of("Form", "With other components", "Everything can stand between the fields.", "FormAnswers order",
            () => new Form("Order")
                .Show(Callout.Tip("Free delivery from 50 EUR."))
                .Number("amount", "Amount", x => x.Default(1).Unit("pieces"))
                .Confirm("gift", "As a gift?")),
        Asked.Of("Form", "Boxed", "All styles of the text question fit here too.", "FormAnswers login",
            () => new Form("Log in").Text("user", "User").Password("password", "Password").Submit("Log in").Style(PromptStyles.Boxed),
            x => x.Type("ann")),
        Asked.Of("Form", "Ascii", "For terminals and log files that know only simple characters.", "FormAnswers login",
            () => new Form("Log in").Text("user", "User").Password("password", "Password").Style(PromptStyles.Ascii),
            x => x.Type("ann")),
    ];
}
