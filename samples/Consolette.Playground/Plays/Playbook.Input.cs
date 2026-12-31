using static Consolette.Playground.Options;

namespace Consolette.Playground;

public static partial class Playbook
{
    private static Play[] Input =>
    [
        Play.Ask("TextBox", "string name", k => new TextBox(k.Text("Question")))
            .Choice("Style", Looks<PromptStyle>(typeof(PromptStyles)), (q, style) => q.Style(style))
            .Text("Question", "Project name")
            .Text("Default", "", (q, text) => q.Default(text))
            .Text("Placeholder", "", (q, text) => q.Placeholder(text))
            .Text("Help", "", (q, text) => q.Help(text))
            .Toggle("Suggestions", q => q.Suggest(("billing", "Invoices"), ("shop", "The web shop"), ("shop-mobile", "The app"), ("website", "The blog")))
            .Toggle("Line below", q => q.Preview(x => $"{x.Length} letters"))
            .Toggle("Phone number", q => q.Pattern("+353 ## ### ####"))
            .Toggle("Three or more", q => q.Validate(x => x.Length >= 3, "At least 3 letters"))
            .Number("Longest text", 5, 80, (q, letters) => q.MaxLength(letters), step: 5)
            .Toggle("Keys", q => q.ShowKeys(false), on: true),

        Play.Ask("PasswordBox", "string password", k => new PasswordBox(k.Text("Question")))
            .Choice("Style", Looks<PromptStyle>(typeof(PromptStyles)), (q, style) => q.Style(style))
            .Text("Question", "Password")
            .Toggle("Stars", q => q.Mask('*'))
            .Toggle("Show nothing", q => q.ShowNothing())
            .Toggle("Type it twice", q => q.Twice())
            .Toggle("Ctrl+T shows it", q => q.Peek())
            .Toggle("Eight or more", q => q.Validate(x => x.Length >= 8, "At least 8 letters"))
            .Text("Help", "", (q, text) => q.Help(text)),

        Play.Ask("NumberBox", "long amount", k => new NumberBox(k.Text("Question")))
            .Choice("Style", Looks<PromptStyle>(typeof(PromptStyles)), (q, style) => q.Style(style))
            .Text("Question", "Amount")
            .Number("Default", 0, 1000, (q, number) => q.Default(number), step: 5)
            .Number("Smallest", -100, 100, (q, number) => q.Min(number), step: 10)
            .Number("Largest", 10, 1000, (q, number) => q.Max(number), step: 10)
            .Number("Step", 1, 50, (q, number) => q.Step(number), 1)
            .Text("Unit", "", (q, unit) => q.Unit(unit))
            .Text("Help", "", (q, text) => q.Help(text)),

        Play.Ask("Select", "string city", k => new Select<string>(k.Text("Question")).Items("London", "Leeds", "Durham", "Bolton", "Bury"))
            .Choice("Style", Looks<SelectStyle>(typeof(SelectStyles)), (q, style) => q.Style(style))
            .Text("Question", "Which city?")
            .Toggle("Descriptions", q => q.Describe(x => x == "London" ? "the capital" : "by the sea or a river"))
            .Toggle("Groups", q => q.GroupBy(x => x is "London" or "Bolton" ? "Inland" : "Coast"))
            .Toggle("Letters as keys", q => q.Shortcuts())
            .Toggle("One is closed", q => q.Disable(x => x == "Durham" ? "full" : null))
            .Toggle("Preview", q => q.Preview(x => new Pane($"{x} has {x.Length} letters").Title(x)))
            .Text("Help", "", (q, text) => q.Help(text))
            .Toggle("Keys", q => q.ShowKeys(false), on: true),

        Play.Ask("MultiSelect", "IReadOnlyList<string> extras", k => new MultiSelect<string>(k.Text("Question")).Items("Tests", "Docker", "Docs", "Samples"))
            .Choice("Style", Looks<SelectStyle>(typeof(SelectStyles)), (q, style) => q.Style(style))
            .Text("Question", "What do you need?")
            .Toggle("Some are chosen", q => q.Preselect("Tests", "Docs"))
            .Number("At least", 0, 4, (q, items) => q.Min(items), 0)
            .Number("At most", 1, 4, (q, items) => q.Max(items))
            .Toggle("Groups", q => q.GroupBy(x => x is "Docs" or "Samples" ? "To read" : "To run"))
            .Toggle("Keys", q => q.ShowKeys(false), on: true),

        Play.Ask("SearchBox", "string city", k => new SearchBox<string>(k.Text("Question")).Items(
                "London", "Leeds", "Lerwick", "Lewes", "Durham", "Bury",
                "Bolton", "Vienna", "Graz", "Edinburgh", "Rome", "Milan"))
            .Choice("Style", Looks<SelectStyle>(typeof(SelectStyles)), (q, style) => q.Style(style))
            .Text("Question", "Find a city")
            .Text("Placeholder", "", (q, text) => q.Placeholder(text))
            .Number("Rows", 2, 12, (q, rows) => q.MaxRows(rows))
            .Toggle("Descriptions", q => q.Describe(x => $"{x.Length} letters")),

        Play.Ask("Arrange", "IReadOnlyList<string> goals", k => new Arrange<string>(k.Text("Question")).Items("Speed", "Security", "Price", "Design", "Support"))
            .Choice("Style", Looks<SelectStyle>(typeof(SelectStyles)), (q, style) => q.Style(style))
            .Text("Question", "Most important first")
            .Number("Rows", 2, 5, (q, rows) => q.MaxRows(rows))
            .Toggle("Descriptions", q => q.Describe(x => $"{x.Length} letters")),

        Play.Ask("Confirm", "bool yes", k => new Confirm(k.Text("Question")))
            .Choice("Style", Looks<ConfirmStyle>(typeof(ConfirmStyles)), (q, style) => q.Style(style))
            .Text("Question", "Deploy version 2.4 now?")
            .Toggle("Yes with Enter", q => q.Default(true))
            .Text("Word for yes", "Yes", (q, word) => q.Yes(word))
            .Text("Word for no", "No", (q, word) => q.No(word))
            .Toggle("Type a word", q => q.MustType("prod"))
            .Text("Help", "", (q, text) => q.Help(text)),

        Play.Ask("TextArea", "string notes", k => new TextArea(k.Text("Question")).StartWith("Faster export\n\n- Orders open in half the time"))
            .Choice("Style", Looks<PromptStyle>(typeof(PromptStyles)), (q, style) => q.Style(style))
            .Text("Question", "Release notes")
            .Toggle("With a text", q => q.StartWith(""), on: true)
            .Text("Placeholder", "", (q, text) => q.Placeholder(text))
            .Toggle("Line numbers", q => q.LineNumbers())
            .Toggle("Enter sends", q => q.EnterSends())
            .Toggle("Markdown colors", q => q.Language("markdown"))
            .Number("Longest text", 20, 400, (q, letters) => q.MaxLength(letters), step: 20)
            .Toggle("Must be there", q => q.Required())
            .OnlyHere(q => q.EditIn("")), // Ctrl+O opens the editor of the user

        Play.Ask("FilePicker", "string file", k => new FilePicker(k.Text("Question")).From(
                "photos/2026/beach.jpg", "photos/2026/snow.jpg", "photos/cat.png",
                "photos/.hidden.png", "photos/notes.txt", "photos/prices.csv"))
            .Choice("Style", Looks<SelectStyle>(typeof(SelectStyles)), (q, style) => q.Style(style))
            .Text("Question", "Which file?")
            .Toggle("Only pictures", q => q.Only("*.png", "*.jpg"))
            .Toggle("Hidden files", q => q.ShowHidden())
            .Toggle("Only folders", q => q.Folders())
            .Toggle("Preview", q => q.Preview(path => new Pane(new TextPath(path)).Title("Selected"))),

        Play.Ask("DatePicker", "DateOnly day", k => new DatePicker(k.Text("Question")).Today(new DateOnly(2027, 1, 11)))
            .Choice("Style", Looks<DatePickerStyle>(typeof(DatePickerStyles)), (q, style) => q.Style(style))
            .Text("Question", "Delivery")
            .Toggle("Closed on Sunday", q => q.Disable(DayOfWeek.Sunday))
            .Toggle("Only two weeks", q => q.Range(new DateOnly(2027, 1, 12), new DateOnly(2027, 1, 26)))
            .Toggle("A holiday", q => q.Mark(new DateOnly(2027, 1, 20), Tone.Warning, "Team holiday"))
            .Toggle("Week numbers", q => q.WeekNumbers())
            .Choice("First day", Every<DayOfWeek>(), (q, day) => q.StartsOn(day), "Monday"),

        Play.Ask("TimePicker", "TimeOnly at", k => new TimePicker(k.Text("Question")).Start(new TimeOnly(10, 15)))
            .Choice("Style", Looks<TimePickerStyle>(typeof(TimePickerStyles)), (q, style) => q.Style(style))
            .Text("Question", "Start")
            .Number("Minutes a step", 1, 30, (q, minutes) => q.Step(minutes), 1)
            .Toggle("Office hours", q => q.Range(new TimeOnly(8, 0), new TimeOnly(17, 0)))
            .Toggle("AM and PM", q => q.AmPm())
            .Toggle("Seconds", q => q.Seconds()),

        Play.Ask("Slider", "int volume", k => new Slider(k.Text("Question")).Default(k.Number("Default")))
            .Choice("Style", Looks<SliderStyle>(typeof(SliderStyles)), (q, style) => q.Style(style))
            .Text("Question", "Volume")
            .Number("Default", 0, 100, 60, step: 5)
            .Number("Step", 1, 25, (q, step) => q.Step(step), 1)
            .Text("Unit", "", (q, unit) => q.Unit(unit))
            .Toggle("Zones", q => q.Zones((70, Tone.Warning), (90, Tone.Error)))
            .Toggle("End words", q => q.Ends("quiet", "loud")),

        Play.Ask("Toggle", "bool dark", k => new Toggle(k.Text("Question")))
            .Choice("Style", Looks<ToggleStyle>(typeof(ToggleStyles)), (q, style) => q.Style(style))
            .Text("Question", "Dark mode")
            .Toggle("On at the start", q => q.Default(true))
            .Toggle("Own words", q => q.Words("dark", "light"))
            .Text("Help", "", (q, text) => q.Help(text))
            .Toggle("Keys", q => q.ShowKeys(false), on: true),

        Play.Ask("Rating", "int stars", k => new Rating(k.Text("Question")))
            .Choice("Style", Looks<RatingStyle>(typeof(RatingStyles)), (q, style) => q.Style(style))
            .Text("Question", "How was it?")
            .Number("Stars", 3, 10, (q, stars) => q.Max(stars), 5)
            .Number("Default", 1, 5, (q, stars) => q.Default(stars))
            .Toggle("Words", q => q.Words("bad", "poor", "okay", "good", "great"))
            .Toggle("Can be empty", q => q.Optional()),

        Play.Ask("ColorPicker", "UiColor color", k => new ColorPicker(k.Text("Question")))
            .Choice("Style", Looks<ColorPickerStyle>(typeof(ColorPickerStyles)), (q, style) => q.Style(style))
            .Text("Question", "Label")
            .Toggle("Orange first", q => q.Default("orange"))
            .Toggle("Only names", q => q.Names())
            .Toggle("Own colors", q => q.Palette("Brand", [("sea", "#0f766e"), ("sand", "#eab676"), ("coal", "#334155"), ("sun", "#f59e0b")])),

        Play.Ask("Form", "FormAnswers user", k => new Form(k.Text("Title")).Text("name", "Name", x => x.Required()).Number("age", "Age", x => x.Range(18, 99)).Select("role", "Role", ["Developer", "Designer", "Manager"]))
            .Choice("Style", Looks<PromptStyle>(typeof(PromptStyles)), (f, style) => f.Style(style), "Boxed")
            .Text("Title", "New user")
            .Toggle("Yes or no", f => f.Confirm("news", "Send news?"))
            .Toggle("A day", f => f.Date("start", "First day", x => x.Today(new DateOnly(2027, 1, 11))))
            .Toggle("Stars", f => f.Rating("stars", "Rating"))
            .Toggle("A tip", f => f.Show(Callout.Tip("Tab goes to the next field.")))
            .Toggle("For managers", f => f.Text("team", "Team").When(a => a.Text("role") == "Manager"))
            .Toggle("A second page", f => f.Page("Address").Text("street", "Street").Text("city", "City"))
            .Text("Button", "Submit", (f, text) => f.Submit(text)),

        Play.Ask("Dialog", "string button", k => new Dialog(k.Text("Title")).Show(k.Text("Text")).Button("Save").Button("Discard", Tone.Error).Button("Cancel"))
            .Choice("Style", Looks<DialogStyle>(typeof(DialogStyles)), (d, style) => d.Style(style))
            .Text("Title", "Save the changes?")
            .Text("Text", "notes.md was changed.")
            .Toggle("A question in it", d => d.Show(new TextBox("Name").Default("notes.md")))
            .Text("Help", "", (d, text) => d.Help(text)),

        Play.Program("Palette", k =>
            {
                var commands = new Palette(k.Text("Title"))
                    .Add("Open file", "o", () => UI.Ok("Opened"))
                    .Add("Save", "Ctrl+S", () => UI.Ok("Saved"))
                    .Add("Find in files", "F3", () => UI.Ok("Found 3 files"));
                if (k.On("Groups")) commands.Group("Window", g => g.Add("Split", () => UI.Ok("Two windows")).Add("Close", "Ctrl+W", () => UI.Ok("Closed")));
                if (k.Changed("Placeholder")) commands.Placeholder(k.Text("Placeholder"));
                if (k.Changed("Style")) commands.Style(k.Pick<PaletteStyle>("Style"));
                commands.Run();
            }, takesKeys: true)
            .Choice("Style", Looks<PaletteStyle>(typeof(PaletteStyles)))
            .Text("Title", "Commands")
            .Text("Placeholder")
            .Toggle("Groups"),

        Play.Program("Menu", k =>
            {
                Menu menu = new Menu(k.Text("Title"))
                    .Add("Open", () => UI.Ok("Opened"))
                    .Add("Rename", "F2", () => UI.Ok("Renamed"));
                if (k.On("A line")) menu.Line();
                menu.Add("Delete", "Del", () => UI.Ok("Deleted"), Tone.Error);
                if (k.On("Not now")) menu.Disable(entry => entry.Text == "Rename" ? "somebody has it open" : null);
                if (k.Changed("Style")) menu.Style(k.Pick<MenuStyle>("Style"));
                menu.Run();
            }, takesKeys: true)
            .Choice("Style", Looks<MenuStyle>(typeof(MenuStyles)))
            .Text("Title", "notes.md")
            .Toggle("A line")
            .Toggle("Not now"),

        Play.Program("Guide", k =>
            {
                var guide = new Guide(k.Text("Title"));
                if (k.Changed("Style")) guide.Style(k.Pick<GuideStyle>("Style"));
                guide.Run(g =>
                {
                    string name = g.Ask("Name");
                    string kind = g.Select("Kind", ["Web", "Console", "Library"]);
                    if (k.On("Yes or no")) if (g.Confirm("Add tests?", true)) g.Ok("Tests are there");
                    if (k.On("A table")) g.Show(new Table("File", "Lines").Row("Program.cs", 12).Row("README.md", 30));
                    if (k.On("A warning")) g.Warn("The folder is not empty");
                    g.End($"The {kind} project {name} is ready");
                });
            }, takesKeys: true)
            .Choice("Style", Looks<GuideStyle>(typeof(GuideStyles)))
            .Text("Title", "Create a project")
            .Toggle("Yes or no")
            .Toggle("A table")
            .Toggle("A warning"),
    ];
}
