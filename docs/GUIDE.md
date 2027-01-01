# Guide

Every example below is compiled and run before a commit, and the text under it is exactly what it prints. The pictures are drawn by the library itself. Short of time? [FEATURES.md](FEATURES.md) has one line of code for every task, and [five programs to copy](../samples/Programs/README.md) are ready to start: a chat, a dashboard, a setup, a deploy and a log.

- [Messages](#messages)
- [A table with your own columns](#a-table-with-your-own-columns)
- [Numbers, sizes and times](#numbers-sizes-and-times)
- [A chart](#a-chart)
- [Code, data and errors](#code-data-and-errors)
- [Progress](#progress)
- [Steps](#steps)
- [Log](#log)
- [Questions](#questions)
- [Your own types](#your-own-types)
- [A lot of data](#a-lot-of-data)
- [A screen of several parts](#a-screen-of-several-parts)
- [On top of the screen](#on-top-of-the-screen)
- [Pictures and QR codes](#pictures-and-qr-codes)
- [Save what you see](#save-what-you-see)
- [Test your program](#test-your-program)
- [A program with commands](#a-program-with-commands)
- [In the browser](#in-the-browser)
- [Through SSH](#through-ssh)
- [Small programs](#small-programs)
- [In your shell](#in-your-shell)
- [Another theme](#another-theme)
- [Make your own](#make-your-own)
- [Your own words and other languages](#your-own-words-and-other-languages)
- [What the terminal can do](#what-the-terminal-can-do)

## Messages

```csharp
using Consolette;

UI.Heading("Release 2.0");
UI.Ok("Build finished");
UI.Warn("Two warnings in the log");
UI.Line("Connected to ").Accent("db-prod").Text(" in ").Success("23 ms").Print();
```

```text
Release 2.0
✓ Build finished
! Two warnings in the log
Connected to db-prod in 23 ms
```

A list needs one line too: `UI.List("Milk", "Bread")`. With `BulletList` it has numbers, checks or lists in it.

## A table with your own columns

![Three tables: rounded with stripes, one with a simple head, and one in groups with totals](images/tables.svg)

```csharp
var orders = new[]
{
    new { Id = 1041, Customer = "Ann", Total = 129.90, Paid = true },
    new { Id = 1042, Customer = "Marty", Total = 18.50, Paid = false },
};

Table.From(orders)
    .Title("Orders")
    .Style(TableStyles.Rounded)
    .Column("Order", o => o.Id)
    .Column("Customer", o => o.Customer)
    .Column("Total", o => o.Total, c => c.Right().Format("0.00"))
    .Column("State", o => o.Paid, c => c.Show(o => o.Paid ? "paid" : "open").ToneWhen(o => !o.Paid, Tone.Warning))
    .Print();
```

```text
╭─ Orders ─────────┬────────┬───────╮
│ Order │ Customer │  Total │ State │
├───────┼──────────┼────────┼───────┤
│  1041 │ Ann      │ 129.90 │ paid  │
│  1042 │ Marty    │  18.50 │ open  │
╰───────┴──────────┴────────┴───────╯
```

## Numbers, sizes and times

Numbers and dates are easy to read without a format, and they look the same on every computer. The formats `bytes`,
`duration`, `short` and `money` work in every text, table and chart. `UI.Culture` changes the signs everywhere at once.

Every place that shows a text, from a title to a question and a cell, reads tags such as `<b>…</>` and formats such as `{size:bytes}` in `$"…"`, and a
value in `{…}` is never read as a tag. A string without the `$` is shown exactly as it is; `UI.Markup(text)` reads the tags of a string from a file.
A color from a variable needs no tag: `UI.Say("Hot", color)`, or `UI.Line("It is ").Styled("hot", color)` for a part of a line.
C# makes a plain string of `ok ? $"…" : $"…"`, so there every half needs its own line: `UI.Say(ok ? UI.Line($"<success>up</>") : UI.Line($"<error>down</>"))`.

```csharp
UI.Say($"Sent {48_200_000:bytes} in {TimeSpan.FromSeconds(83)} to {12_400:short} readers for {99.5m:money €}");

Table.From(new[] { (Name: "photos.tar", Size: 5_234_567_890L, Took: TimeSpan.FromMinutes(92)), (Name: "notes.zip", Size: 48_200L, Took: TimeSpan.FromMilliseconds(340)) })
    .Column("Backup", b => b.Name)
    .Column("Size", b => b.Size, c => c.Bytes())
    .Column("Took", b => b.Took, c => c.Duration())
    .Totals()
    .Print();
```

```text
Sent 48.2 MB in 1 min 23 s to 12.4k readers for 99.50 €
Backup         Size        Took
───────────────────────────────
photos.tar   5.2 GB  1 h 32 min
notes.zip   48.2 kB      340 ms
───────────────────────────────
Total        5.2 GB  1 h 32 min
```

## A chart

![A line chart with a limit, bars in a gradient, a gauge as an arc, a sparkline and shares](images/charts.svg)

```csharp
var months = new[] { new { Name = "October", Sales = 61.0 }, new { Name = "November", Sales = 74.5 }, new { Name = "December", Sales = 92.0 } };

BarChart.From(months, m => m.Name, m => m.Sales).Print();
```

```text
October  ███████████████████████████████████████████▊ 61.0
November █████████████████████████████████████████████████████▌ 74.5
December ██████████████████████████████████████████████████████████████████ 92.0
```

Lines, points, heatmaps and gauges work the same way. The names can be texts, days, numbers or an `enum`, and a value that is `null` is a gap.

```csharp
new LineChart()
    .Add("CPU", 12, 18, 35, 71, 92, 84, 60, 41)
    .Add("Memory", 38, 39, 41, 44, 45, 47, 48, 48)
    .Limit(80, "limit")
    .Unit("%")
    .Print();
```

```text
      ── CPU   ╌╌ Memory
100% ┤┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈
     │                                     ╭────────────────╮
 80% ┤╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╭─────╯╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╰────╮╌╌╌╌╌╌ limit ╌
     │                           ╭───╯                           ╰─────╮
 50% ┤┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈╭──╯┈┈┈╭╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╰──────╮╌
     │╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╭────╯╌╌╌╌╌╌╯                                        ╰─
 25% ┤┈┈┈┈┈┈┈┈┈┈┈╭───────╯┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈
     │───────────╯
  0% └──────────────────────────────────────────────────────────────────────────
```

A flow chart needs only the names. It finds the places of the boxes and turns when the window is narrow. `FlowChart.FromMermaid(text)` reads the diagrams that README files have, and `UI.Markdown` draws them too.

```csharp
new FlowChart()
    .Link("Build", "Test")
    .Link("Test", "Deploy", "ok")
    .Link("Test", "Fix", "failed")
    .Print();
```

```text
                                 ╭────────╮
                     ╭─ ok ─────▶│ Deploy │
╭───────╮   ╭──────╮ │           ╰────────╯
│ Build ├──▶│ Test ├─┤           ╭─────╮
╰───────╯   ╰──────╯ ╰─ failed ─▶│ Fix │
                                 ╰─────╯
```

## Code, data and errors

![C# code in colors, the changes of a file and JSON](images/code.svg)

```csharp
JsonView.From("""{"id":1041,"tags":["new","paid"],"total":129.9}""").Print();
DiffView.Of("port = 8080", "port = 9090").Title("config").Print();
```

```text
{
  "id": 1041,
  "tags": ["new", "paid"],
  "total": 129.9
}
config  +1 -1
1 - port = 8080
1 + port = 9090
```

`UI.CatchErrors()` at the start of a program shows every error that nobody catches in this way, and gives the terminal back. After a change of a program that is only one file, .NET itself does not know the lines any more; `dotnet run --no-cache app.cs` brings them back.

`UI.Code(code, "csharp")` shows code in colors, `UI.Markdown(text)` a README, `UI.Error(exception)` an error with your own lines first, `UI.Dump(value)` any object, and `UI.Hex(bytes)` bytes.

`UI.Json(order)` writes an object as JSON. On the screen it has colors, and in a pipe or a file another program can read it.

## Progress

![Four steps, seven bars with their state and a log](images/work.svg)

The bar moves while your code runs. When it is done, one line stays.

```csharp
string[] files = ["a.jpg", "b.jpg", "c.jpg"];

UI.Progress("Copying", files.Length, task =>
{
    foreach (string file in files)
    {
        Thread.Sleep(300); // copy the file
        task.Advance();
    }
});
```

For a list there is a shorter way. Several tasks stand below each other, and any thread can move them. What you print meanwhile goes above the bars. A pipe or a build server gets short lines instead. `p.Bytes()` shows the size, the speed and the time that is left, for downloads.

```csharp
string[] photos = ["a.jpg", "b.jpg", "c.jpg"];

foreach (string photo in UI.Track("Copying", photos))
    Thread.Sleep(300); // copy the photo

UI.Progress(p =>
{
    var download = p.Add("Download", 100);
    var unpack = p.Add("Unpack"); // nobody knows the end: the bar moves from side to side
    for (int i = 0; i < 100; i++, download.Advance()) Thread.Sleep(20);
    unpack.Done();
});

int tables = UI.Status("Reading the database", () => 12); // a spinner, then one line with the time
```

`Spinner` takes your own icons, one after the other: signs, emoji or words. `Signs` takes the ones of the end: good, with a warning, with an error. Both work the same way in a status, a progress and a list of steps, and the text beside them never moves.

```csharp
UI.Status("Loading", status => status.Spinner("◐", "◓", "◑", "◒"));

UI.Progress(p => p.Spinner("🌑", "🌓", "🌕", "🌗").Signs(ok: "🌟").Add("Night", 1).Advance());

new TaskList().Spinner("Reading", "Checking").Signs("🎉", "🚧", "💥").Add("the report", () => Thread.Sleep(300)).Run();
```

Many items at the same time, another program and a text that arrives in pieces need one line each.

```csharp
string[] pages = ["home", "shop", "help"];

await UI.Together("Checking", pages, async (page, stop) => await Task.Delay(500, stop), most: 8);

if (!UI.Run("Looking for .NET", "dotnet", "--version").Ok) return; // its last lines, and all of them after an error

string answer = await UI.Markdown(pages.ToAsyncEnumerable()); // for example the answer of an AI model
```

`UI.Time` shows how long your work takes, and `UI.Countdown` waits and shows how much time is left. `TimeCounter` is the same as a component, with large digits, a ring and more looks. It moves by itself in a live picture and in a full screen, also in a pane, a table or a `StatCard`.

```csharp
UI.Time("Build", time =>
{
    Thread.Sleep(800); // restore the packages
    time.Lap("Restore");
    Thread.Sleep(400); // compile
    time.Lap("Compile");
}); // ✓ Build  1.2 s, with the two parts below it

UI.Countdown("The server starts again", TimeSpan.FromSeconds(3), TimeCounterStyles.Ring);

var tea = new TimeCounter("Tea").Down(TimeSpan.FromMinutes(4)).OnEnd(() => UI.Ok("The tea is ready"));
tea.Print(); // ▸ Tea  4:00 left
```

## Steps

`Run` does the work and shows how far it is. After a step that fails, the others do not run.

```csharp
bool ok = new TaskList()
    .Add("Restore", step => step.Text("184 packages"))
    .Group("Test", g => g.Together()
        .Add("Unit", () => Thread.Sleep(300))
        .Add("Browser", async () => await Task.Delay(500)))
    .Add("Publish", () => throw new Exception("the server closed the connection"))
    .Run();
```

`.Retry(3, wait: TimeSpan.FromSeconds(2))` tries a step again, and `.Undo(Restore)` takes it back when a later step fails or the user presses Ctrl+C. Give `step.Token` to work that takes long, so that it stops at once.

The same list can show work that ran somewhere else.

```csharp
new TaskList()
    .Add("Restore", WorkState.Done, 1.2, "184 packages")
    .Add("Test", WorkState.Warning, 74, "1 test is slow")
    .Add("Publish", WorkState.Failed, 3.4, "the server closed the connection")
    .Print();
```

```text
✓ Restore     1.2 s  184 packages
! Test     1:14 min  1 test is slow
✗ Publish     3.4 s
  the server closed the connection
```

## Log

```csharp
UI.Log.Info("Server started", ("port", 5000));
UI.Log.From("Orders").Warn("The bank answers slowly", ("seconds", 12.4));
```

`UI.Log.AlsoTo("app.log")` writes every line into a file too, and into a file that ends with `.jsonl` as JSON. Several programs can write into the same file. `UI.Log.Style(LogStyles.Json)` is for a program that collects the output.

Inside of a window `new LogView()` shows the newest lines, as many as its area has rows. `UI.Log.Into(view)` sends the lines of the program there, and with `view.Scroll()` the user can go up to the older ones.

With the package `Consolette.Logging`, `builder.Logging.AddConsolette()` shows the lines of every `ILogger` in the same way, above everything that moves.

## Questions

![A list to choose from, a slider, switches, stars and a calendar](images/questions.svg)

One line of code asks and gives the answer back. After the answer one short line stays on the screen.

```csharp
string name = UI.Ask("Project name");
int port = UI.Ask("Port", 8080);
string password = UI.AskPassword("Password");
bool docker = UI.Confirm("Use Docker?", defaultToYes: true);
string region = UI.Select("Region", ["London", "Durham", "Leeds"]);
IReadOnlyList<string> extras = UI.SelectMany("Extras", ["Tests", "Docs", "Samples"]);
string city = UI.Search("City", ["London", "Durham", "Leeds", "Bolton", "Bury"]);
string notes = UI.AskText("Release notes");             // several lines, Ctrl+D is the end
string message = new TextArea("You").EnterSends().Ask(); // a chat: Enter sends, Ctrl+J is a new line
string picture = UI.PickFile("Which picture?", "*.png"); // also UI.PickFiles and UI.PickFolder
```

A check returns what is wrong, or `null` when the answer is good. The question stays until it is:

```csharp
string version = UI.Ask("Version", validate: v => Version.TryParse(v, out _) ? null : "Please type a version like 1.2.3");
```

With `new` you build a question step by step. `Ask()` asks it, `Print()` only draws it, and it fits into every
other component.

```csharp
new Select<string>("Region")
    .Group("England", "London", "Durham", "Leeds")
    .Group("Italy", "Rome", "Milan")
    .Describe(x => x == "London" ? "nearest" : null)
    .Style(SelectStyles.Boxed)
    .Print();
```

Every list filters while the user types, and it takes any type. Functions say what the list shows of an item:

```csharp
Server[] servers = [new("api-1", "London", 41.5), new("db-1", "Leeds", 93.2), new("db-2", "Leeds", 12)];

Server target = new Select<Server>("Server")
    .Items(servers, s => s.Name)
    .Describe(s => $"{s.Cpu} %")
    .GroupBy(s => s.City)
    .Preview(s => new Pane(new ProgressBar("CPU", s.Cpu)).Title(s.Name))
    .Ask();

public sealed record Server(string Name, string City, double Cpu);
```

Your own keys work on the current item while the list stays open:

```csharp
string branch = new Select<string>("Branch")
    .Items("main", "fix/login", "old/menu")
    .On("Ctrl+D", "delete", (list, name) => list.Remove(name))
    .OrNew(name => name.Trim())       // the typed text can be a new item
    .Ask();
IReadOnlyList<string> goals = UI.Arrange("Most important first", ["Speed", "Looks", "Size"]);
```

Days, times, numbers, switches, stars and colors have questions of their own. The user changes them with the arrows
or types the value:

```csharp
DateOnly day = UI.PickDate("Delivery");
TimeOnly at = UI.PickTime("Start", stepMinutes: 15);
int volume = UI.Slide("Volume", 0, 100);
bool dark = UI.Toggle("Dark mode");
int stars = UI.Rate("How was it?");
UiColor color = UI.PickColor("Label");
```

```csharp
new DatePicker("Delivery")
    .Today(new DateOnly(2027, 1, 11))
    .Disable(DayOfWeek.Sunday)
    .Start(new DateOnly(2027, 1, 15))
    .Print();
```

```text
? Delivery  Fri, 15 Jan 2027
       ‹ January 2027 ›
  Mo  Tu  We  Th  Fr  Sa  Su
                   1   2   3×
   4   5   6   7   8   9  10×
  11  12  13  14 ▐15▌ 16  17×
  18  19  20  21  22  23  24×
  25  26  27  28  29  30  31×
  ←→ day   ↑↓ week   Enter choose   PgUp/PgDn month   t today
```

A form shows several questions at the same time:

```csharp
FormAnswers user = new Form("New user")
    .Text("name", "Name", x => x.Required())
    .Number("age", "Age", x => x.Range(18, 99))
    .Select("role", "Role", ["Developer", "Designer"])
    .Confirm("news", "Send news?")
    .Ask();
UI.Ok($"{user.Text("name")} is {user.Number("age")}");
```

`Page` makes several pages out of it, and `When` shows a field or a page only when it is needed. A list can depend on
an answer too. Every page is checked before the next one, and Shift+Tab goes back:

```csharp
FormAnswers project = new Form("New project")
    .Page("Basics").Text("name", "Name").Confirm("docker", "Use Docker?")
    .Page("Docker").When(a => a.Yes("docker")).Text("image", "Image").Number("port", "Port", x => x.Default(8080))
    .Page("Place").Select("city", "City", a => a.Yes("docker") ? new[] { "London", "Leeds" } : ["Durham"])
    .Ask();
```

A class or a record of your own needs no names in quotes. The types choose the questions, the names of the properties
are the labels, and `[Required]`, `[Range]` and `[Display]` are used. A list of simple values such as `List<string>` is
one line with commas, and a value with a comma in it stands in quotes:

```csharp
using System.ComponentModel.DataAnnotations;

User user = UI.Fill<User>("New user");
user = UI.Fill("Profile", user);                       // starts with the values of the object
user = new Form<User>("Age", user).Number(u => u.Age).Select(u => u.Day).Ask();

public sealed record User([Required] string Name, [Range(18, 99)] int Age, DayOfWeek Day);
```

Before something that cannot be undone, for a new password, and at the end of a program:

```csharp
if (UI.Confirm("Delete the database?", mustType: "prod")) UI.Ok("Deleted");
string secret = new PasswordBox("New password").Twice().Peek().Ask();   // Ctrl+T shows it
if (UI.WaitForKey("Restarting, a key stops it", TimeSpan.FromSeconds(10))) return;
```

- Typing filters every list, in the names and in the descriptions; letters may be left out. `.SearchBy(…)` and
  `.Filter((item, typed) => …)` change what is searched.
- Shift with an arrow, Home or End marks a part of what is typed, with Ctrl whole words, and Ctrl+A twice marks all of it.
  Then Ctrl+C copies, Ctrl+X cuts, and Ctrl+V puts it into any field of the program. A password can be replaced, not copied.
  In a window [with the mouse](#a-screen-of-several-parts) the pointer marks it too.
- Esc and Ctrl+C cancel, unless something is marked: `Ask()` throws `OperationCanceledException`, `TryAsk(out var answer)`
  returns false on Esc.
- `yes | tool` works: every question reads one line of the pipe.
- `name=$(tool)` works too: the question is drawn on the terminal, only your own output goes into the pipe.
- Without a terminal the default is taken. When a pipe is empty and somebody sits at the terminal, a question without a
  default is asked there; else it gives a clear error.
- `UI.Prompts` sets the style of all questions and where the keys come from.

## Your own types

Say once how your type is shown and read. Tables, lists, texts, questions and the options of a program then know it.

```csharp
UI.Values.For<Money>()
    .Show(m => $"{m.Amount:0.00} {m.Currency}")
    .Read(Money.Parse)
    .Wanted("an amount like 12.50 EUR")
    .Right();

Money price = UI.Ask<Money>("Price");                       // "Please type an amount like 12.50 EUR"
DayOfWeek day = UI.Ask("Day", DayOfWeek.Friday);            // an enum is a list
new Table("Item", "Price").Row("Tea", price).Print();       // 12.50 EUR, on the right side

record struct Money(decimal Amount, string Currency)
{
    public static Money Parse(string text) =>
        text.Split(' ') is [var amount, var currency] ? new(decimal.Parse(amount), currency) : throw new FormatException("The currency is missing");
}
```

It also changes known types: `UI.Values.For<DateOnly>().Show(d => d.ToString("dd.MM.yyyy"))`.

## A lot of data

`UI.Browse` shows any list on the whole window: arrows move, `/` filters, `Ctrl+S` sorts and `q` closes it. `Enter` shows the details of a row
and Esc hides them again. When they are longer than their place, the next `Enter` gives them the whole window. There they scroll, and `/` searches
in them. `UI.Pick` returns the row that the user takes, and `Ctrl+D` shows the details. `UI.PickMany` returns several rows.

```csharp
Server[] servers = [new("api-1", "London", 41.5), new("db-1", "Bolton", 78.4), new("cache-1", "Leeds", 63.2)];

UI.Browse(servers);
Server one = UI.Pick("Open a server", servers);
IReadOnlyList<Server> some = UI.PickMany("Restart", servers);

Server busy = new DataGrid<Server>("Look at", servers)
    .Column("Name", s => s.Name)
    .Column("Load", s => s.Load, c => c.Format("0.0 '%'").ToneWhen(s => s.Load > 75, Tone.Error))
    .SortByDescending("Load")
    .Details(s => new Gauge().Add("Load", s.Load))
    .Ask();

record Server(string Name, string Region, double Load);
```

Shift with `↑` or `↓` marks rows, `Ctrl+A` marks all of them, and `Ctrl+C` copies them with tabs between the cells, so everything lands in the
right columns of a spreadsheet. `MarkedItems` has the marked rows for a key of your own:

```csharp
Server[] servers = [new("api-1", "London"), new("db-1", "Bolton"), new("cache-1", "Leeds")];

var table = new DataGrid<Server>("Servers", servers)
    .On("Delete", "remove", grid =>
    {
        foreach (Server server in grid.MarkedItems) grid.Remove(server);
    });

UI.FullScreen(table, keys => keys.Mouse());

record Server(string Name, string Region);
```

Rows can come while somebody looks, from every thread. With `Follow()` the table stays at the newest one. Who goes up reads in peace: the last line
counts the new rows, and `End` follows again. The filter and the order stay, and in an order with the latest time first the new rows stand above.

```csharp
var orders = new DataGrid<Order>("Orders", [new(1041, "Ann")]).Follow();
using var shop = new Timer(_ => orders.Add(new Order(1042, "Evan")), null, dueTime: 500, period: 500);

orders.Browse();

record Order(int Number, string Customer);
```

`UI.Pager` does the same as `UI.Browse` for a long text or any other component. `/` searches and `n` goes to the next match:

```csharp
UI.Pager("app.log", File.ReadAllText("app.log"));
```

A tree, JSON and any object open and close with the keys: `→` opens and goes in, `←` closes and goes up, `Enter` and the space bar
switch, `+` opens everything, `-` closes everything and `*` opens all below. What `Depth` and `MaxItems` have left out is read when somebody opens it.

```csharp
UI.Browse(Tree.FromPaths(["src/app.cs", "src/text/words.cs", "README.md"]));
UI.Browse(JsonView.From(File.ReadAllText("order.json")).Depth(2));

var order = new { Id = 1041, Customer = new { Name = "Ann", City = "London" } };
UI.Browse(new ObjectView(order));
```

The same keys work in every window of yours. The program can fold too, and it hears what the user does:

```csharp
var files = Tree.FromPaths(["src/app.cs", "src/text/words.cs", "README.md"])
    .OnChoose(file => UI.Toast(file.Path))
    .OnToggle(folder => UI.Toast($"{folder.Title} is {(folder.IsFolded ? "closed" : "open")}"));
files.Find("src/text")?.Fold();

UI.FullScreen(files);
```

A tree that is made new for every picture, as in `UI.FullScreen(() => Tree.FromPaths(paths))`, keeps what is open: the branches are found again by
their names. Keep it in a variable when it is not in every picture, for example on a page that comes and goes, or when it is made in `Build()` of a part of your own.

In a pipe or a file `UI.Browse` and `UI.Pager` print everything as usual, so `tool > list.txt` works.

## A screen of several parts

```csharp
new Columns(
    new Pane("12 deploys", "0 errors").Title("Today"),
    new Pane("3 jobs wait").Title("Queue"))
    .Print();
```

```text
╭─ Today ────╮  ╭─ Queue ─────╮
│ 12 deploys │  │ 3 jobs wait │
│ 0 errors   │  ╰─────────────╯
╰────────────╯
```

When the window is too narrow, the second pane moves below the first one.

A `Split` divides a screen into areas with names. Fill them now or later:

```csharp
var screen = new Split("title", "main", "keys")
    .Area("title", a => a.Size(1))
    .Area("main", a => a.Columns("menu", "content"))
    .Area("menu", a => a.Size(12))
    .Area("keys", a => a.Size(1));

screen["title"].Show(UI.Markup("<b>Shop</> :rocket:"));
screen["menu"].Show("Orders\nStock\nReturns");
screen["content"].Show(new BarChart().Add("London", 1280).Add("Durham", 940));
screen["keys"].Show(UI.Markup("<muted>q quit</>"));

screen.Width(56).Print();
```

```text
Shop 🚀
────────────┬───────────────────────────────────────────
Orders      │ London █████████████████████████████ 1,280
Stock       │ Durham █████████████████████▎ 940
Returns     │
────────────┴───────────────────────────────────────────
q quit
```

`UI.FullScreen(() => screen)` shows it in the whole window until you press `q`. The terminal is restored afterwards, also after an error or Ctrl+C. For rows and columns without lines there is `Grid`.

Lists, fields, tables and long texts work in it, and Tab goes from one to the next. Say a key once: it works, it stands in the last line, `?` shows all keys and Ctrl+P finds them by name. When letters are keys of your program, `/` begins to filter a list.

```csharp
var window = Split.Columns("menu", "log").Area("menu", a => a.Size(16));
window["menu"].Show(new Select<string>("Show").Items(["Orders", "Stock"]).OnAnswer(page => UI.Toast(page)));
window["log"].Show(UI.Line(File.ReadAllText("app.log")).Scroll());

UI.FullScreen(window, keys => keys.On("r", "reload", () => UI.Toast("Loaded")));
```

One word more and the parts take clicks: a row of a list, a tab, the head of a column, a check mark, a branch of a tree, the names of the
keys in the last line. Two clicks are Enter. `OnClick` makes a button of everything:

```csharp
int orders = 1420;

UI.FullScreen(
    () => new Stack(
        new Select<string>("Show").Items(["Orders", "Stock"]).OnAnswer(page => UI.Toast(page)),
        new Pane($"{orders:N0} orders, click for one more").OnClick(() => orders++)),
    keys => keys.Mouse());
```

In a grid `OnClick` gets the row, and one click is enough: `new DataGrid<Server>(servers).OnClick(server => Show(server))`. `OnAnswer` does the
same for Enter and for two quick clicks, so it works without a mouse too. Say with a word what happens, and it stands in the last line:
`.OnAnswer(Restart, "restart")` shows "Enter restart".

The right button opens a menu at the pointer. `OnMenu` fills it, for a list, a tree or a table anew for every row:

```csharp
var servers = new Select<string>("Servers").Items(["api-1", "api-2", "db-1"])
    .OnMenu((menu, server) => menu
        .Add("Restart", () => UI.Toast($"{server} begins anew"))
        .Add("Copy the name", "Ctrl+C", () => UI.Copy(server))
        .Line()
        .Add("Remove", "Del", () => UI.Toast($"{server} is gone"), Tone.Error));

UI.FullScreen(() => servers, keys => keys.Mouse());
```

Every other component has a menu too: `new Pane("Orders").OnMenu(menu => menu.Add("Export", Export))`. When components lie in each other, the
menu of the inner one opens. Shift+F10 opens it at the cursor, also without a mouse and in a terminal that keeps the right button for a menu of its
own. With async work, as in `.Add("Restart", async () => await Restart(server))`, the window goes on meanwhile.

With `Movable` the user moves the lines between the areas of a `Split`: with the mouse, or with Tab to the line and then the arrows. Two clicks or
Enter bring your sizes back. `Sizes` has what the user has made of them, for the next time:

```csharp
using System.Text.Json;

string file = "sizes.json";
var sizes = File.Exists(file) ? JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(file)) : null;

var window = Split.Columns("files", "text").Area("files", a => a.Size(20).Min(8)).Movable(sizes);
window["files"].Show(new Select<string>("Files").Items(["notes.md", "todo.md"]));
window["text"].Show(UI.Line("Call Ann on Monday").Scroll());

UI.FullScreen(window, keys => keys.Mouse());
File.WriteAllText(file, JsonSerializer.Serialize(window.Sizes));
```

`Hint` says what something is for. It comes when the pointer rests there for half a second, and F1 shows the one of the active part above all
keys:

```csharp
UI.FullScreen(
    () => new Columns(
        new Pane("Load").OnClick(() => UI.Toast("Loaded")).Hint("Reads the file again"),
        new Pane("Save").OnClick(() => UI.Toast("Saved")).Hint("Writes all changes into the file")),
    keys => keys.Mouse());
```

In a text that is typed the pointer does what it does everywhere: pull it over some letters to mark them, two clicks take a word and three
the line, Shift and a click takes everything up to there. A long text scrolls while the pointer rests below it. In a table the pointer marks whole
rows in the same way.

The mouse is off until you ask for it, because the terminal then marks all other text only while the user holds Shift, or Option in some
terminals. [In the browser](#in-the-browser) it marks such a text without these keys. The wheel scrolls in both cases.

For a board with live data, change the parts beside the window, on every thread: a chart, a table, a log, a grid, a progress bar, the tasks of a
`Progress`, steps, or what an area shows. The picture follows by itself, and a thousand changes at once are one picture. A chart is as high as its
area. In a grid the order and the filter stay, and `Id` says what a row is known by, so the cursor goes with its row when the values are new:

```csharp
var load = new LineChart().Last(60).Unit("%").Limit(80, "limit");
var jobs = new DataGrid<Job>("Jobs", Job.All()).Id(job => job.Name).SortByDescending("Waiting");
var log = new LogView();
var board = new Split("load", "jobs", "log").Area("log", a => a.Size(5));
board["load"].Show(load);
board["jobs"].Show(jobs);
board["log"].Show(log);

using var clock = new Timer(_ =>
{
    load.Add("CPU", 40 + Random.Shared.Next(50));
    jobs.Replace(Job.All());
    log.Add(LogKind.Info, $"Read at {DateTime.Now:HH:mm:ss}");
}, null, dueTime: 0, period: 500);

UI.FullScreen(board, keys => keys.On("c", "clear", () => log.Clear()));

public sealed record Job(string Name, int Waiting)
{
    public static Job[] All() => [.. "mail pictures backup".Split(' ').Select(name => new Job(name, Random.Shared.Next(20)))];
}
```

With `await` the window goes on while your code waits. What moves in a live picture moves here too: a spinner, a bar without an end, a clock and the
light of a skeleton.

```csharp
await UI.FullScreen(async screen =>
{
    screen.Show(new Skeleton(3).InPane("Orders"));
    await Task.Delay(300); // your work
    screen.Show(new Pane("1,420 orders").Title("Orders"));
    await screen.ReadKeyAsync();
});
```

Work that shows itself can stand in the window too, alone or beside other parts: `screen.Show(steps.InPane("Deploy")); await steps.RunAsync();` runs
a `TaskList` there. And `await UI.Pager(lines)` shows lines while they come.

Another program can have the terminal for a while, for example an editor. The window goes away, the other program gets every key and Ctrl+C, and then everything is there as before:

```csharp
using System.Diagnostics;

UI.FullScreen(() => new Pane(File.ReadAllText("notes.txt")).Title("notes.txt"), keys => keys.On("e", "edit", () =>
{
    using (UI.Pause()) Process.Start("vi", "notes.txt").WaitForExit();
}));
```

In the pause your program can print and ask on the normal screen. What other threads print meanwhile comes after it. `UI.Pause()` works beside a progress or a status too, and the text of a `TextArea` opens in the editor of the user with Ctrl+O, without a line of code.

## On top of the screen

Dialogs, short messages and a list of all commands lie on the picture and give it back. Every other question, for example `UI.Ask` in a key of your window, stands in its last rows. The same calls work without a full screen: then a dialog is a normal question and a message is one line.

```csharp
string text = "Ctrl+P shows all commands";
var commands = new Palette()
    .Add("Save", "s", () => UI.Toast("Saved"))
    .Add("Clear", "c", () => { if (UI.Dialog("Clear the text?", "It cannot be restored.")) text = ""; });

UI.FullScreen(() => new Pane(text).Title("notes.md"), key => commands.Run(key) || key.Key != ConsoleKey.Q);
```

`new Overlay(below).Show(box)` puts any component on another one, `Section` and `Accordion` open and close their content, and `UI.Guide` asks everything for a setup on one line:

```csharp
UI.Guide("Create a project", g =>
{
    string name = g.Ask("Name");
    string kind = g.Select("Kind", ["Web", "Console", "Library"]);
    g.Status("Creating files", _ => Directory.CreateDirectory(name));
    g.End($"The {kind} project is ready");
});
```

```text
╭ Create a project
│
├ ✓ Name          shop
├ ✓ Kind          Console
│ ✓ Creating files  4 ms
│
╰ The Console project is ready
```

## Pictures and QR codes

```csharp
new QrCode("https://example.com").Quiet(1).Print();
```

```text
█▀▀▀▀▀▀▀█▀▀▀██▀▀▀██▀▀▀▀▀▀▀█
█ █▀▀▀█ █  █▄██▄  █ █▀▀▀█ █
█ █   █ █ ▀▄▄ ▀  ██ █   █ █
█ ▀▀▀▀▀ █▀▄ █▀▄ ▄▀█ ▀▀▀▀▀ █
██▀▀█▀█▀▀▄ █  ▄ ▀ █▀█▀▀▀▀▀█
█  ▀▀█ ▀▄ ███▄▀████▄▀▀█▀▀ █
██▄█▄▀ ▀▀▄▀▄▀ ██▄  ▀██▀█ ▀█
█▀█ ▀▄▄▀█▄▀█ ▀▀▀█ ▄ ▀█▄▀▀ █
█▀▄▀▄ ▀▀█▀  █▀▀█  ▀▀▀ ▀█▄██
█▀▀▀▀▀▀▀█  ▀█  █  █▀█  █  █
█ █▀▀▀█ █▀█ ▄▄▀ █ ▀▀▀  ██ █
█ █   █ █▀▀▄▀██▄▄▀██▄ ▄▄█▀█
█ ▀▀▀▀▀ █▄▄▄▄█  ▀ ▀ ▀▄▄█ ▀█
▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀▀
```

`Picture.Load("logo.png").Print()` shows a PNG, JPEG, GIF or BMP file (a GIF moves in `UI.Live`). `Cut`, `Turn`, `Cover` and `On` show a part, turn it, fill a tile and put a color behind it. `Canvas` draws lines, circles and curves:

```csharp
new Canvas(40, 16)
    .Circle(9, 7, 7, Tone.Success)
    .Line(20, 14, 38, 2)
    .Text(24, 14, "40 × 16 pixels")
    .Print();
```

```text
     ▄▄▀▀▀▀▀▄▄
   ▄▀         ▀▄                    ▄▄▀
  ▄▀           ▀▄                ▄▄▀
  █             █             ▄▄▀
  █             █          ▄▄▀
   █           █        ▄▄▀
    ▀▄▄     ▄▄▀      ▄▄▀
       ▀▀▀▀▀        ▀   40 × 16 pixels
```

## Save what you see

Everything can be saved. The ending of the file says how: `.svg`, `.html`, `.md`, `.txt` or `.ansi`.

```csharp
new Pane("12 deploys", "0 errors").Title("Today").Save("today.svg");

UI.Record(() =>
{
    UI.Heading("Report");
    Console.WriteLine("Also normal output is recorded.");
}).Save("report.html");

UI.Ok("Saved");
```

A film shows how a program moves. It plays by itself in a README like this one, without a script:

```csharp
UI.Film(
    () => UI.Ok($"Hello {UI.Ask("Your name?")}"),
    keys => keys.Type("Ann").Enter()).Save("hello.svg");
```

Keys are typed as a person types them. `keys.Wait(4)` gives the viewer four seconds, and the program works on meanwhile, so a dashboard moves.

`UI.WriteTo(UiOutput.To(writer), () => UI.Table(orders))` writes into a stream or a writer of your own. `UiOutput.Terminal(output, keys)` is a whole terminal at the other end of a connection, also for questions. What the program sets there, for example `UI.Theme` or `UI.Language`, is for that person alone. For a browser there is a shorter way, see [In the browser](#in-the-browser).

## Test your program

`UI.Test` runs a program in a terminal in memory and presses the keys. It works in every test framework:

```csharp
Recording shown = UI.Test(
    () => UI.Say($"Hello {UI.Ask("Your name?")}!"),
    keys => keys.Type("Ann").See("Ann").Enter(),
    width: 40);

Console.WriteLine(shown.Contains("Hello Ann!"));
```

```text
True
```

When a key is missing or left over, the message shows the screen. Your code needs no interface that is handed around: it calls `UI`, and a test
catches that, `Console.WriteLine` and the error stream, also when several tests run at the same time.

No time passes in a test until it waits, so it never depends on the speed of the computer. `keys.Wait(4)` lets four seconds pass at once: clocks go on, short
messages go away, a time limit ends.

```csharp
Recording shown = UI.Test(
    () =>
    {
        var baking = new TimeCounter("Baking");
        UI.FullScreen(() => baking, own => own.On("s", "save", () => UI.Toast("Saved")));
        UI.Print(baking);
    },
    keys => keys.Type("s").See("Saved").Wait(5).See("5.0 s").Type("q"));

Console.WriteLine(shown);
```

```text
▸ Baking  5.0 s
```

A [command line](#a-program-with-commands) has a shorter test, `app.Test("add")`. It gives back the exit code, the output and the errors, and it
asks nobody, as in a script. Where a test wants to answer, `UI.Test` has the keys:

```csharp
var app = UI.App("shop", "Manages a small shop")
    .Command("add", "Adds an item", c => c
        .Argument<string>("name", "Name of the item").Ask()
        .Do(name => UI.Ok($"1 x {name}")));

UiAppResult result = app.Test("add");
Console.WriteLine($"Exit code {result.ExitCode}: {result.Errors}");
Console.WriteLine(UI.Test(() => app.Run(["add"]), keys => keys.Type("Apple").Enter()));
```

```text
Exit code 2: ✗ <name> is missing.
Help: shop add --help
✓ Name of the item  Apple
✓ 1 x Apple
```

## A program with commands

Arguments and options reach your code with their types. Help, "Did you mean", exit codes and Tab
completion for zsh, bash, fish and PowerShell come with it; `shop --completion zsh` prints the script for a shell.

```csharp
using Consolette;

return UI.App("shop", "Manages a small shop")
    .Command("add", "Adds an item", c => c
        .Argument<string>("name", "Name of the item")
        .Option("count|n", "How many", 1).Range(1, 100)
        .Do((name, count) => UI.Ok($"{count} x {name}")))
    .Command("list", "Shows all items", c => c
        .Do(() => UI.Table(["Item", "Count"], [["Apple", 3], ["Pear", 12]])))
    .Run(args);
```

```text
shop  Manages a small shop

Usage
  shop <command>

Commands
  add   Adds an item
  list  Shows all items

More about a command: shop add --help
```

A number that `.Do(…)` gives back is the exit code, and without one it is 0: `.Do(() => orders.Count == 0 ? 1 : 0)`.

With `.Ask()` behind an argument or option, a person who forgets it is asked: a list for fixed words, yes or no
for a flag, else a line of text with the same rules. In a pipe and on a build server it stays an error.

`.Shell("shop> ")` before `.Run(args)` gives the program its own shell: without arguments it asks for one command after
the other, with suggestions, colors, `help` and a history that stays.

### Data for other programs

`.Json()` gives every command the option `--json`. Tables, lists, trees and objects then come out as JSON, with all their rows, and a
number stays a number. Titles, messages and charts go to the error stream, so a script or an AI agent reads nothing but the data:

```csharp
var app = UI.App("shop", "Manages a small shop")
    .Json()
    .Command("list", "Shows all items", c => c.Do(() =>
    {
        UI.Heading("In the shop");
        UI.Table(["Item", "In stock"], [["Apple", 3], ["Pear", 12]]);
    }));
app.Run(["list", "--json"]);
```

```text
[{"item":"Apple","inStock":3},
 {"item":"Pear","inStock":12}]
```

The names come from the titles of the columns, `.Column("In stock", x => x.Count, c => c.Name("count"))` gives another one. A command that
has more to say to a program than to a person asks for it: `if (UI.WantsJson) UI.Json(order);`. In a terminal the data has colors.

`shop --help --json` describes the program itself: every command with its arguments and options, what each of them can be, the examples and
the exit codes. `shop add --help --json` describes one command. The words for a value are those of JSON Schema, such as `type`, `enum`,
`minimum` and `default`.

### Tools for AI agents

`.Mcp()` gives the program the command `mcp`, and every other command becomes a tool that an AI agent can use. It sees what a command takes,
calls it and reads its output:

```csharp
var app = UI.App("shop", "Manages a small shop")
    .Json()
    .Mcp()
    .Command("list", "Shows all items", c => c.ReadOnly().Do(() => UI.Table(["Item", "In stock"], [["Apple", 3], ["Pear", 12]])))
    .Command("remove", "Takes an item away", c => c.Argument<string>("name", "Its name").Do(name => UI.Ok($"{name} is gone")));
app.Run(["mcp", "--help"]);
```

`shop mcp` is started by the agent. A person who types it reads what the agent needs in its list of servers, and which tools it then has:

```json
{ "mcpServers": { "shop": { "command": "/usr/local/bin/shop", "args": ["mcp"] } } }
```

Some agents have a command for that, such as `claude mcp add shop -- shop mcp`.

- **`ReadOnly()` promises that a command changes nothing,** with all commands below it. An agent may then use it without asking you every
  time. `shop mcp --read-only` offers no other commands.
- **A tool does the same as the command does for a person,** because the program is started anew for every call. With `.Json()` the agent
  gets the data too.
- **Nobody is asked anything.** A question ends the command with an error that names the options which can answer it, so give every question
  one, such as `.Flag("yes", "Does not ask")`. `ssh` and `sudo` find no terminal either.
- **A call that the agent takes back** gets Ctrl+C. Windows knows no Ctrl+C for such a program, so there it ends at once.
- **A secret stays yours.** An option with `.AskSecret()` and `.FromEnvironment("SHOP_TOKEN")` is no part of the tool as soon as the list of
  servers has the variable: `"env": { "SHOP_TOKEN": "…" }`.
- **The output belongs to the agent,** so write nothing with `Console.WriteLine` before `Run(args)`.

It speaks the Model Context Protocol, the version of July 2026 and the ones before it.

## In the browser

One line shows a program as a page in the browser. Everybody who opens the page gets a run of their own, and the program does not change for it:

```csharp
await UI.Serve(() => Shop.Run());

static class Shop
{
    public static void Run()
    {
        string name = UI.Ask("Your name?");
        string fruit = UI.Select("What do you want?", ["Apple", "Pear", "Plum"]);
        UI.Ok($"One {fruit} for {name}");
    }
}
```

Start it and open the address that it shows, for example `http://127.0.0.1:8080`. Keys, clicks, the wheel, menus, hints, marking, copying, pasting and links work as in a terminal, and the picture always fits the window. Ctrl+C in the terminal ends it. Nothing else is needed: no web server, no package and no file beside the program.

The mouse marks every text, as on a website. In a table it marks whole rows, and with Shift the text there. The right button opens a menu of your program where there is one, everywhere else and with Shift the one of the browser. On a phone a finger that stays on something is the right button, and below the text there are the keys that a phone does not have.

Only this computer can open the page. This lets phones and other computers in too, and the other settings can stay as they are:

```csharp
await UI.Serve(() => UI.Ok($"Hello {UI.Ask("Your name?")}"), server => server
    .Network()                               // everybody who has the whole address, which the terminal shows with a QR code
    .Title("Shop")                           // the name in the tab
    .Port(9000)                              // without it 8080, or the next one that is free
    .MaxPeople(20)                           // 100 at the same time
    .MaxIdle(TimeSpan.FromMinutes(10)));     // one hour without a key, then the program of this person ends
```

- **A secret key is a part of the address** when other computers can come in. It is new at every start, and without it nobody gets further. What people type is not encrypted, so use it only in a network that you trust. For the internet put a server with https in front of it, which hands on the name of the host and web sockets: `Network("127.0.0.1")` listens only on this computer and still wants the key.
- **Everybody has a terminal of their own:** the size, light or dark, `UI.Theme`, `UI.Culture`, `UI.Language = "auto"`, `UI.Copy` and `UI.Notify` are those of the person and not those of the server. A button switches to simple text for a screen reader, as with `UI.Plain`.
- **It is one process for all of them.** Static fields and files belong to everybody, so two people can change them at the same time. What everybody needs, load before `UI.Serve`: a program that loads it can be ended in the middle, because its person goes. `Environment.Exit` ends the server for all: use `return`. `Console.WriteLine` writes to the page, but `Console.ReadLine` and `Console.ReadKey` read at the server: use `UI.Ask`.
- **A lost connection is not the end.** A phone that comes out of a pocket within ten minutes finds the program as it was.
- **Who closes the page ends their program.** The next question or the next text does it. A program that only works has half a minute to finish, then its next `Thread.Sleep` or other wait ends it. Work after an `await`, in a timer or in a thread of its own has to ask a token: `UI.Serve(token => Shop.RunAsync(token))`.
- **An error ends only the program of this person.** The page says that there was one, and the terminal of the server shows it.
- **It is small and fast.** A key and its new picture take a few milliseconds. 100 people who read or think need about 95 MB of memory and a fifth of one processor core.

## Through SSH

A program needs nothing for SSH. The full window, keys, the mouse, another size of the window, questions and the exit code work as on this computer:

```sh
ssh -t example.com shop            # -t gives the program a terminal, so it can ask and use the whole window
ssh example.com shop list --json   # without a terminal it writes its data and ends
```

A server can also give people the program and nothing else. They need only `ssh`, and `ssh shop@example.com` opens the window at once. For that the server has a user, here `shop`, with the key of every person in the file `.ssh/authorized_keys` of its home folder, and these lines at the end of `/etc/ssh/sshd_config`:

```sshconfig
Match User shop
    ForceCommand sh -c 'set -f; unset VISUAL EDITOR; exec /usr/local/bin/shop $SSH_ORIGINAL_COMMAND'
    DisableForwarding yes
    PasswordAuthentication no
    KbdInteractiveAuthentication no
    ClientAliveInterval 30
    SetEnv COLORTERM=truecolor
```

`sudo sshd -t` says whether the file is right. Then the server has to read it again, on many systems with `sudo systemctl reload ssh`.

- **Words reach the program:** `ssh shop@example.com list --json` writes the data here, and the exit code comes back. They are cut at every blank, also inside of quotes, and nothing else happens to them: `;`, `*` and `$(…)` are only letters.
- **Nobody gets a shell, files or a way into your network.** But everybody can use every command and option of the program, with the rights of this user. So it must have none that opens a file or starts a program that the visitor names, and it must not start `less`, `vi` or anything else with a shell inside. That is why `unset` takes away the editor that Ctrl+O opens in a `TextArea`.
- **Everybody has a run of their own, but all of them are one user of the server.** Files belong to everybody, and so do the old answers that `History("…")` keeps.
- **Who closes the window ends the program.** A connection that is lost ends it after a minute and a half, or after some minutes when the program writes all the time.
- **SSH does not say how many colors a terminal has.** The last line says it for all of them. Without it there are 256.

## Small programs

A native program is one file that starts at once and needs no .NET. It carries only the parts of the library that it uses:

```sh
dotnet publish -c Release -r osx-arm64 -p:PublishAot=true
```

| Program | File | Memory |
|---|---|---|
| `Console.WriteLine`, without the library | 1.1 MB | 5.3 MB |
| `UI.Ok("Saved")` | 1.7 MB | 6.0 MB |
| a spinner | 2.1 MB | 6.5 MB |
| a table | 2.4 MB | 6.6 MB |
| a table, with the setting below | 1.8 MB | 6.2 MB |

Measured on a Mac. The largest part of a table is the way it reads your own types. A program that does not need that can leave it out
in its project file:

```xml
<ItemGroup>
  <RuntimeHostConfigurationOption Include="Consolette.Reflection" Value="false" Trim="true" />
</ItemGroup>
```

Then `[Display]` and `[Description]` of an enum are not read, so `ExtraLarge` is always "Extra large". Everything else stays the same,
also `Table.From` with your own classes.

## In your shell

`cui` brings the same tables, charts and questions to zsh, bash, fish and PowerShell. It is one small
program that starts in a few milliseconds:

```sh
df -h | cui table --style Rounded
git ls-files | cui tree --title "My project"
branch=$(git branch --format='%(refname:short)' | cui select --title Branch)
version=$(cui ask "Version" --match '^[0-9.]+$' --hint "Write it like 1.2")
cui confirm "Deploy to production?" && ui_run "Deploy" ./deploy.sh
cui examples
```

All commands, Tab completion and the functions for each shell: [In your shell](SHELLS.md).

## Another theme

![The same small chart in six themes: Mocha, TokyoNight, Gruvbox, Daybreak, Nord and Dracula](images/themes.svg)

```csharp
using (ThemeManager.Use(UiThemes.Ember))
{
    UI.Heading("Release notes");
    UI.Muted("Version 2.0 is out.");
}
```

```text
Release notes
Version 2.0 is out.
```

There are 34 themes for dark and light terminals, among them well-known palettes such as Dracula, Nord and Catppuccin. `ThemeManager.Current = UiThemes.Paper;` sets one for the whole program. Without a word from you the library asks the terminal for its background and takes Aurora in a dark window or Daybreak in a light one. `UiThemes.Mocha.Auto()` does the same with another pair. On a build server or in an old console with only 16 colors every theme is made of those, so an error is red there too.

## Make your own

A component of your own is one class with one method. It stands everywhere, follows the theme and has `Print()` and `ToText()`:

```csharp
new Columns(new ServerCard("api-1", 72), new ServerCard("db-1", 12)).Print();

public sealed class ServerCard(string name, double cpu) : UiPart
{
    protected override UiComponent Build() => new Pane(new Gauge("CPU", cpu).Width(20)).Title(name);
}
```

```text
╭─ api-1 ──────────────╮  ╭─ db-1 ───────────────╮
│ CPU ▰▰▰▰▰▰▰▰▰▱▱▱  72 │  │ CPU ▰▱▱▱▱▱▱▱▱▱▱▱  12 │
╰──────────────────────╯  ╰──────────────────────╯
```

[Make your own](EXTENDING.md) shows drawings, questions, themes from one color or a file, spinners, languages for code and your own `UI.X(...)` methods.

## Your own words and other languages

The texts of the library itself, such as "Enter choose" or "Please type a number", are English. Change one of them, or bring another language:

```csharp
UI.Words["move"] = "go";                                                       // another word, in every language
UI.Words.Add("es", new() { ["and {0} more rows"] = "y {0} {0|fila|filas} más" });
UI.Language = "es";                                                            // or "auto" for the language of the user
Table.From(new[] { "Manzana", "Pera", "Ciruela" }).Column("Fruta", name => name).MaxRows(1).Print();
```

```text
Fruta
───────
Manzana
 y 2 filas más
```

The English text is the key, and a text without a translation stays English. `{0|fila|filas}` is the word for the number `{0}`. Your own texts, exceptions and log files never change. [WORDS.md](WORDS.md) has all texts of the library.

## What the terminal can do

```csharp
UI.Highlight("GET https://shop.example.com/cart took 23.5 ms from 10.0.0.7");  // numbers, addresses, paths and dates get a color
UI.Copy("7F3A-22-KLM");                                                        // into the clipboard, also through SSH
UI.Notify("Backup", "1,204 files are safe");                                   // on the desktop, when nobody looks at the window
UI.Terminal.Print();                                                           // what was found: colors, background, pictures and more
```

A `Picture` and a `Canvas` have real pixels in terminals that can draw them (kitty, Ghostty, WezTerm, foot, iTerm2 and others) and colored blocks everywhere else. In a full window too: they stay sharp while the page scrolls and below a dialog. While a picture changes it has blocks, and its pixels come as soon as it rests. A printed photo with real pixels is at most as high as the window. A terminal can refuse the clipboard and nobody hears of it, so show the text too. `UI.Copy` and `UI.Notify` return false when it is known that they do not work. Nothing of this happens in a pipe, in a file or on a build server.

### What the tab says

A person with ten tabs does not want to look into each of them. So the tab says what your program does, and you write nothing for it: it works, with the percent and the name of the task. It waits for an answer. It is done, or something went wrong.

```csharp
UI.Progress("Backup", 3, task =>
{
    task.Advance();                                  // it works, 33%
    if (!UI.Confirm("Delete the old ones?")) return; // it waits for an answer
    task.Advance(2);
});                                                  // it is done
```

After an error it says why: the step that failed, the last `UI.Error` or the message of the exception. iTerm2 and Rex show all of it. Windows Terminal, Ghostty, WezTerm, VS Code and ConEmu show the progress. In a script the end of one program says nothing, because the next step follows. `UI.TabProgress = false` switches it off.

The title is yours. When the program ends, the old one comes back, also after Ctrl+C and after an error:

```csharp
UI.Progress("Backup", 100, task =>
{
    for (int i = 0; i < 100; i++)
    {
        task.Advance();
        UI.WindowTitle = $"Backup {task.Progress:0}%";
    }
});
```

### When nobody looks

Who has to wait looks at another window. One line calls them back:

```csharp
UI.NotifyAfter = TimeSpan.FromSeconds(30);
UI.Status("Backup", () => Thread.Sleep(40_000));
if (UI.Confirm("Delete the old ones?")) UI.Ok("Deleted");
```

When somebody has waited longer than that, and now the program is done, goes wrong or asks something, a message comes on the desktop: "Delete the old ones?" or "✓ Backup · 1:32 min". The time counts from the last key. In the middle of the work you call with `UI.Notify("The server runs")`. Who looks at the window gets no message.

It works in kitty, Ghostty, WezTerm, iTerm2, foot, Rex, Warp and urxvt. Windows Terminal can do it from version 1.26, and the user has to allow it: `"compatibility.allowOSC777": true`. The user can also want it from every program: `CONSOLETTE_NOTIFY=30`.

### What the user decides

The user decides with variables, for every program:

| Variable | What it does |
|---|---|
| `NO_COLOR=1`, `FORCE_COLOR=1`, `2` or `3` | no colors, or 16, 256 or all colors, also in a pipe |
| `CONSOLETTE_PLAIN=1` | for screen readers: words instead of signs, lists instead of charts, no movement, questions line by line. In a window the keys work as always: `> London` is the place where you are, after a key only what is new is said, and Ctrl+L says all of it again. `UI.Plain = true` does it in the code. An AI agent that runs the program in a terminal gets it by itself, `0` switches it off |
| `CONSOLETTE_BACKGROUND=light` or `dark` | the background, when the terminal does not say it |
| `CONSOLETTE_PICTURES=blocks`, `kitty` or `sixel` | how pictures are drawn |
| `CONSOLETTE_NOTIFY=30` | a message on the desktop, when somebody has waited longer than these seconds and the program is done, goes wrong or asks something. `0` never |
| `CONSOLETTE_ASK=0` | never asks the terminal. A number is the longest time to wait in milliseconds, normally 100 |
