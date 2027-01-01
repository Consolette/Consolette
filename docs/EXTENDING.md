# Make your own

Everything in this library can be extended from your program: components, questions, looks, themes, spinners, languages for code and your own `UI.X(...)` methods. Every example on this page is compiled by the tests, and the text below it is exactly what it prints.

| You want | Take |
|---|---|
| a component made of other components | `UiPart`, one method: `Build` |
| a component that draws its own characters | `UiDrawing`, one method: `Draw(Pen pen)` |
| a question of your own | `CustomPrompt<T>`, three methods: `Key`, `Draw`, `Check` |
| a part of a window that takes keys | `IKeyTaker` on one of the first two: `HasFocus` and `TakeKey` |
| another look | a preset with `with { … }` |
| your own colors | `UiTheme.From("#ff8800")`, or a JSON file |
| a method that starts with `UI.` | `extension(UI)` |

## A component made of others

One class, one method. The part can stand everywhere: alone, in a frame, in a table cell, in a live picture. It has `Print()`, `ToText()`, `Save()` and everything else, and it follows the theme.

```csharp
using Consolette;

new Columns(new ServerCard("api-1", 72), new ServerCard("db-1", 12)).Print();

public sealed class ServerCard(string name, double cpu) : UiPart
{
    protected override UiComponent Build() =>
        new Pane(new Gauge("CPU", cpu), UI.Line().Muted(cpu > 50 ? "busy" : "quiet")).Title(name);
}
```

```text
╭─ api-1 ─────────────────────────────╮  ╭─ db-1 ──────────────────────────────╮
│ CPU ▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▱▱▱▱▱▱▱▱  72 │  │ CPU ▰▰▰▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱  12 │
│ busy                                │  │ quiet                               │
╰─────────────────────────────────────╯  ╰─────────────────────────────────────╯
```

`Build` is asked for every picture, so the part always shows the values of this moment. When it has to look different in a narrow window, ask for `Width`: `Width < 30 ? name : new Pane(…)`.

## A component that draws itself

For a drawing you get a `Pen`. It counts characters from the upper left corner, (0, 0), and knows its `Width`. You say nothing about the size: the component is as big as what you draw. There is no edge to take care of, wide characters such as 語 take two columns by themselves, and lines that meet get the right corners.

```csharp
new Seats(["Ann", "Marty", "", "Ivy"]).Print();

public sealed class Seats(string[] names) : UiDrawing
{
    protected override void Draw(Pen pen)
    {
        for (int i = 0; i < names.Length; i++)
        {
            pen.Box(i * 9, 0, 10, 3);
            pen.Text(i * 9 + 2, 1, names[i] is "" ? "free" : names[i], names[i] is "" ? Tone.Success : Tone.Default);
        }
    }

    protected override string Words => $"Seats: {string.Join(", ", names.Select(name => name is "" ? "free" : name))}";
}
```

```text
╭────────┬────────┬────────┬────────╮
│ Ann    │ Marty  │ free   │ Ivy    │
╰────────┴────────┴────────┴────────╯
```

| The pen | What it does |
|---|---|
| `Text(x, y, "Ann", Tone.Accent)` | a text, also one with colors: `UI.Line("a").Success("b")` |
| `Box(x, y, columns, rows)` | a frame, in every look of `PaneStyles` |
| `Across(x, y, columns)`, `Down(x, y, rows)` | lines |
| `Fill(x, y, columns, rows, '■', Tone.Success)` | an area of one character |
| `Paint(x, y, columns, rows, "teal")` | the background of an area |
| `Show(x, y, component, columns)` | any other component at this place |
| `Part(x, y, columns)` | a pen for a part, what it writes ends at its own edge |

`Words` is for people with a screen reader (`UI.Plain`): it says the same without a drawing. Without it the texts of the drawing are read.

## A question

Three methods: what a key does, how it looks, and what the answer is. Label, help, default, checks, a time limit, all looks, forms, pipes, `AskAsync` and the line that stays after the answer come from the library.

```csharp
Recording shown = UI.Test(
    () => new PinBox().Validate(pin => pin != "1234", "That is too easy").Ask(),
    keys => keys.Type("1234").Enter().Press(ConsoleKey.Backspace, 4).Type("7306").Enter(),
    width: 40);
Console.WriteLine(shown.Text);

public sealed class PinBox() : CustomPrompt<string>("PIN")
{
    private string _typed = "";

    protected override bool Key(ConsoleKeyInfo key)
    {
        if (key.Key == ConsoleKey.Backspace && _typed != "") _typed = _typed[..^1];
        else if (char.IsAsciiDigit(key.KeyChar) && _typed.Length < 4) _typed += key.KeyChar;
        else return false; // the key means nothing here
        return true;
    }

    protected override UiComponent Draw() => new string('●', _typed.Length) + new string('○', 4 - _typed.Length);

    protected override string? Check(out string pin) => (pin = _typed).Length == 4 ? null : "Please type 4 digits";

    protected override StyledLine Show(string pin) => "••••";
}
```

```text
✓ PIN  ••••
```

In a form it is one field more: `new Form("New card").Text("name", "Name").Question("pin", new PinBox())`.

What you can add when you need it: `Start(value)` puts the question at its default, `Show(answer)` is the text of an answer, `Keys` are the names of the keys below the question (`protected override IReadOnlyList<(string Key, string What)> Keys => [("←→", "change")];`), `Words` says how to answer in plain mode, and `AnswerNow()` answers without Enter. In a window for a screen reader the texts of `Draw` are said again when they change. With `Words` it is the text of `Show`, as soon as there is a right answer.

## A part that takes keys

Lists, fields, tables and texts work in a window by themselves. Your own component does it too when it says what a key means. Tab goes from one part to the next, and the last line of the window shows the names of your keys.

```csharp
using Consolette;

var small = new Counter("small");
var large = new Counter("large");
UI.FullScreen(new Stack(small, large));

public sealed class Counter(string name) : UiPart, IKeyTaker
{
    private int _count;

    public bool HasFocus { get; set; }

    public bool TakeKey(ConsoleKeyInfo key)
    {
        if (key.KeyChar != '+') return false; // the key means nothing here
        _count++;
        return true;
    }

    public bool TakeClick(UiClick click)
    {
        _count += click.IsDouble ? 10 : 1;
        return true;
    }

    public IEnumerable<(string Key, string Text)> Keys => [("+", "one more")];

    protected override UiComponent Build() => UI.Line($"{(HasFocus ? "▸" : " ")} {name} {_count}");
}
```

```text
  small 0
  large 0
```

That is the picture for a pipe. In a window a ▸ stands before the part with the keys. A key that you do not use goes on to the program. When your part takes text, let `IsTyping` say so: then a letter is a letter, also when it is a key of the program. Keep the part in a variable, because `UI.FullScreen(() => …)` asks for the picture again and again.

Somebody with a screen reader hears "> small 0", and after a key only the rows that are new: "> small 1". So write what a key changes into the text, and not only into a color.

In a window with `keys.Mouse()` a click gives the focus to the part. `TakeClick` is only for a part that also does something then; leave it out otherwise.
`Column` and `Row` say where it was clicked, and `TakeDrag` hears where the pointer goes until the button is up:

```csharp
UI.FullScreen(new Volume(), keys => keys.Mouse());

public sealed class Volume : UiPart, IKeyTaker
{
    private int _value = 6;

    public bool HasFocus { get; set; }

    public bool TakeKey(ConsoleKeyInfo key) => key.Key switch
    {
        ConsoleKey.LeftArrow => Set(_value - 1),
        ConsoleKey.RightArrow => Set(_value + 1),
        _ => false,
    };

    public bool TakeClick(UiClick click) => Set(click.Column);

    public bool TakeDrag(UiDrag drag) => Set(drag.Column);

    protected override UiComponent Build() =>
        UI.Markup($"<accent>{new string('█', _value)}</><muted>{new string('░', 20 - _value)}</> {_value * 5} %");

    private bool Set(int value)
    {
        _value = Math.Clamp(value, 0, 20);
        return true;
    }
}
```

```text
██████░░░░░░░░░░░░░░ 30 %
```

For a component that only does one thing after a click you need no class: `new Pane("Reload").OnClick(Reload)`. Your own part gets a menu in the same way: `new Counter("large").OnMenu(menu => menu.Add("Begin at 0", Clear))`.

## Looks

Every look is a record. Take a preset, change what you want with `with`, and keep it in one place of your program:

```csharp
PaneStyle stars = PaneStyle.From("*~*", "| |", "*~*") with { BorderTone = Tone.Warning };
TableStyle calm = TableStyles.Rounded with { Zebra = true, HeaderTone = Tone.Info };

new Pane("Three texts draw a frame.").Title("Your frame").Style(stars).Print();
new Table("City", "Ships").Row("Leeds", 12).Row("Durham", 7).Style(calm).Print();
```

```text
*~ Your frame ~~~~~~~~~~~~~~*
| Three texts draw a frame. |
*~~~~~~~~~~~~~~~~~~~~~~~~~~~*
╭────────┬───────╮
│ City   │ Ships │
├────────┼───────┤
│ Leeds  │    12 │
│ Durham │     7 │
╰────────┴───────╯
```

## Themes

One color makes a whole theme. It becomes lighter or darker until every text can be read on the background.

```csharp
UiTheme brand = UiTheme.From("#e4572e") with { Name = "Harbor" };
UI.Theme = brand;                       // for dark terminals; brand.Auto() also has a light form
brand.Save("harbor.json");              // every color in one file, to change it by hand
UI.Theme = UiTheme.Load("harbor.json"); // the user of your program can bring one too
UI.Heading($"The theme is {UI.Theme.Name}");
```

```text
The theme is Harbor
```

A file needs only one color, and it can start with a theme of the library:

```json
{ "from": "Nord", "name": "Nord with orange", "accent": "#ff8800" }
```

## Spinners and progress columns

The icons of a spinner stand one after the other. As a style they have a name, a color and a speed, and every place takes them.

```csharp
UI.Status("Loading the ship", status => status.Spinner("⚓", "⛵", "🌊"));

SpinnerStyle tide = SpinnerStyle.From("≈≈≈≈", "≈~≈≈", "≈≈~≈", "≈≈≈~") with { Interval = 250, Tone = Tone.Info };
new Spinner("Loading the ship").Style(tide).Print();
```

```text
≈≈≈≈ Loading the ship
```

Without `Interval` the speed fits the icons: once around takes about 0.6 seconds, and words stay so long that everybody can read them. Icons can have different widths, the text beside them does not move. A terminal without such signs shows the simple spinner `| / - \` instead, but your own words stay.

A column of your own shows a text or any component for every task:

```csharp
UI.Progress(p =>
{
    p.Columns(c => c.Name().Bar().Show(task => UI.Line().Muted($"{task.Progress:0} boxes"), columns: 9));
    p.Add("Unloading", 40).Value(12);
});
```

## Your own UI methods

With an extension block your component is used like the ones of the library:

```csharp
UI.Money("Balance", 129);

public static class ShopUi
{
    extension(UI)
    {
        public static void Money(string name, decimal amount) =>
            UI.Line(name + " ").Styled($"{amount:0} €", amount < 0 ? Tone.Error : Tone.Success).Print();
    }
}
```

```text
Balance 129 €
```

For a question: `public static string AskPin() => new PinBox().Ask();`. For a method in a chain, for example on `Form`, a normal extension method is enough.

## Languages for code

`UI.Code` knows about 30 languages, and `CodeLanguages.Has("app.cs")` says whether a file is in one of them. Name the words of yours once, at the start of the program. Markdown, `CodeBlock` and `DiffView` know it then too.

```csharp
CodeLanguages.Add("hcl tf", l => l.Keywords("resource variable module").Constants("true false").Comments("#", "/*", "*/"));

UI.Code("""
    resource "server" "web" {
      count = 2 # one is not enough
    }
    """, "hcl");
```

```text
╭─────────────────────────────────╮
│ resource "server" "web" {       │
│   count = 2 # one is not enough │
│ }                               │
╰─────────────────────────────────╯
```

`l.Like("csharp").Keywords("page")` starts with everything of a known language.
