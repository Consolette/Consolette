using Consolette.Rendering;

namespace Consolette.Showcase;

/// <summary>
/// All questions of the library in one form, to try them with the keyboard. The form scrolls in a low window. After
/// the button is pressed the page shows the answers.
/// </summary>
public sealed class InputPage : ShowcasePage
{
    private readonly Form _form = new Form("Try it")
        .Text("name", "Name", x => x.Placeholder("your name").Suggest("Ann", "Evan", "Marty", "Peter").Required())
        .Password("password", "Password", x => x.Placeholder("nobody sees it").Validate(p => p.Length is > 0 and < 4 ? "At least 4 characters" : null))
        .Number("amount", "Amount", x => x.Range(0, 100).Unit("pieces").Help("The arrows up and down change it."))
        .Question("page", new SearchBox<string>("Find").Items("tables", "charts", "trees", "questions", "live output").Placeholder("type a part of a name"))
        .Select("size", "Size", ["Small", "Medium", "Large", "Extra large"])
        .SelectMany("extras", "Extras", ["Gift box", "Fast delivery", "Insurance", "Letter"], more: x => x.Max(2))
        .Question("note", new TextArea("Note").Placeholder("a text with several lines").MaxLength(200))
        .Question("file", new FilePicker("File").Help("Type a name or a path, for example ~/"))
        .Date("day", "Delivery", x => x.Today(new DateOnly(2027, 1, 11)).Disable(DayOfWeek.Sunday))
        .Time("time", "Time", x => x.Step(15).Start(new TimeOnly(9, 0)))
        .Slider("volume", "Volume", more: x => x.Unit("%").Default(40))
        .Question("settings", new Toggles("Settings").Add("Messages", true).Add("Sounds"))
        .Rating("stars", "Rating", x => x.Words("bad", "poor", "okay", "good", "great").Optional())
        .Color("color", "Color")
        .Confirm("terms", "Order now?")
        .Submit("Send")
        .ShowKeys(false);

    public override string Name => "input";
    public override string Title => "Questions";
    public override string Description => "Text, numbers, lists, days, colors and more: try them all.";

    /// <summary>The answers, after the button was pressed.</summary>
    public FormAnswers? Answers => _form.Answer;

    public override bool IsTyping => true;

    public override void HandleKey(ConsoleKeyInfo key)
    {
        if (_form.IsAnswered) _form.Reset();
        else _form.Press(key);
    }

    public override UiComponent Draw(int width, int height)
    {
        UiComponent shown = _form;
        if (_form.Answer is { } answers)
        {
            var list = new KeyValueList();
            foreach (string name in answers.Names) list.Add(name, name == "password" ? "(hidden)" : Text(answers[name]));
            shown = new Stack(_form, list).Gap(1);
        }

        // The form gets a place of its own size, there it scrolls to the field with the cursor.
        var picture = ScreenBuffer.Create(Math.Clamp(width - 2, 1, 76), Math.Max(1, height - 3));
        shown.RenderComponent(picture, 0, 0, picture.Width, picture.Height);

        var screen = new Split("title", "form", "keys").Style(SplitStyles.None)
            .Area("title", a => a.Size(1)).Area("keys", a => a.Size(1));
        screen["title"].Show(UI.Line().Accent(Title).Pad(1));
        screen["form"].Show(new Place(new BufferView(picture)).Pad(1, 0, 0, 0));
        screen["keys"].Show(_form.IsAnswered
            ? Keys(width, ("Esc", "back"), ("any key", "start again"))
            : Keys(width, ("Esc", "back"), ("Tab", "next"), ("Space", "choose"), ("Enter", "go on")));
        return screen;
    }

    private static string Text(object? answer) => answer switch
    {
        IEnumerable<string> items => string.Join(", ", items),
        bool yes => yes ? "yes" : "no",
        IReadOnlyDictionary<string, bool> switches => string.Join(", ", switches.Select(one => $"{one.Key} {(one.Value ? "on" : "off")}")),
        _ => answer?.ToString() ?? string.Empty,
    };
}
