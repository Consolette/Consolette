# Consolette

[![Build](https://github.com/fihorvat/Consolette/actions/workflows/build.yml/badge.svg?branch=main)](https://github.com/fihorvat/Consolette/actions/workflows/build.yml)

Console programs that are nice to look at, in C#. Tables, charts, progress, questions and whole screens take one line of code each.

![A film of a release in the terminal: a place is chosen from a list, services are checked, three bars run at the same time, then a chart and a number](docs/images/demo.svg)

- **No sizes.** You give the data. Widths, colors and line breaks come by themselves and follow the window.
- **Works everywhere.** The same code prints plain text in a pipe, in a file and on a build server.
- **Small and fast.** No dependencies, ready for trimming and Native AOT.

[See every component in your browser](https://fihorvat.github.io/Consolette/) · [Guide](docs/GUIDE.md) · [One line for every task](docs/FEATURES.md)

## Start

.NET 10 is needed. There is no NuGet package yet, so add the project from this repository:

```bash
git clone https://github.com/fihorvat/Consolette
dotnet add reference Consolette/src/Consolette/Consolette.csproj
```

```csharp
using Consolette;

var servers = new[]
{
    new { Name = "api-1", Region = "London", Cpu = 41.5 },
    new { Name = "worker-1", Region = "Durham", Cpu = 12.0 },
    new { Name = "db-1", Region = "Bolton", Cpu = 78.4 },
};

UI.Table(servers);
```

```text
Name      Region   Cpu
──────────────────────
api-1     London  41.5
worker-1  Durham  12.0
db-1      Bolton  78.4
```

## Tables and charts

![Three tables: rounded with stripes, one with a simple head, and one in groups with totals](docs/images/tables.svg)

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

Lists filter, sort and scroll with `UI.Browse(orders)`. Charts take your data in the same way, for example `BarChart.From(months, m => m.Name, m => m.Sales).Print()`. More: [tables](docs/GUIDE.md#a-table-with-your-own-columns), [charts](docs/GUIDE.md#a-chart), [a lot of data](docs/GUIDE.md#a-lot-of-data).

## Questions

![A list to choose from, a slider, switches, stars and a calendar](docs/images/questions.svg)

One line asks and gives the answer back. Every list filters while the user types.

```csharp
string name = UI.Ask("Project name");
int port = UI.Ask("Port", 8080);
bool docker = UI.Confirm("Use Docker?", defaultToYes: true);
string region = UI.Select("Region", ["London", "Durham", "Leeds"]);
DateOnly day = UI.PickDate("Delivery");
```

A form asks several things at once, also straight into a class of your own. More: [questions](docs/GUIDE.md#questions).

## Progress

![Four steps, seven bars with their state and a log](docs/images/work.svg)

```csharp
string[] files = ["a.jpg", "b.jpg", "c.jpg"];

foreach (string file in UI.Track("Copying", files))
    Thread.Sleep(300); // copy the file

int tables = UI.Status("Reading the database", () => 12); // a spinner, then one line with the time
```

Several bars, downloads and steps that depend on each other: [progress](docs/GUIDE.md#progress), [steps](docs/GUIDE.md#steps).

## Whole screens

![A server monitor in the terminal: four numbers with small charts, a line chart with a limit, a table with bars, a log and a bar chart](docs/images/screen.svg)

A `Split` divides the window into areas with names. Any component stands in any other.

```csharp
var window = Split.Columns("menu", "text").Area("menu", a => a.Size(16));
window["menu"].Show(new Select<string>("Show").Items(["Orders", "Stock"]).OnAnswer(page => UI.Toast(page)));
window["text"].Show(new Pane("12 deploys", "0 errors").Title("Today"));

UI.FullScreen(window, keys => keys.On("r", "reload", () => UI.Toast("Loaded")));
```

Live data, dialogs and a list of all commands: [screens](docs/GUIDE.md#a-screen-of-several-parts), [on top of the screen](docs/GUIDE.md#on-top-of-the-screen).

## Themes

![The same small chart in six themes: Mocha, TokyoNight, Gruvbox, Daybreak, Nord and Dracula](docs/images/themes.svg)

There are 34 themes for dark and light terminals. `UI.Theme = UiThemes.Ember;` sets one for the whole program. Without it the library asks the terminal for its background and chooses a fitting one. Every component has several styles, and [you can make your own](docs/EXTENDING.md) themes and components.

## In your shell

`cui` brings the same components to zsh, bash, fish and PowerShell:

```sh
df -h | cui table --style Rounded
branch=$(git branch --format='%(refname:short)' | cui select --title Branch)
cui confirm "Deploy to production?" && ./deploy.sh
```

How to install it, and all commands: [In your shell](docs/SHELLS.md).

## Try it

The showcase has every component with its code. Change the looks, the numbers and the data while it runs:

```bash
dotnet run --project samples/Consolette.Showcase -c Release
```

## Speed

From building a component to the finished text with colors:

| | Time | Memory |
|---|---|---|
| Table, 1,000 rows and 6 columns | 0.7 ms | 3.1 MB |
| Bar chart, 100 bars | 0.08 ms | 0.4 MB |
| Tree, 930 branches | 0.3 ms | 2.1 MB |
| Table in panes in columns | 8 µs | 52 KB |
| One new frame of a full screen, 200 × 50 | 26 µs | 9 KB |

A small program shows its first table after 22 ms. Published with Native AOT the whole command `cui` starts, draws a table and ends in 5 ms.

You pay only for what you use. A native program on macOS that prints one line is 1.7 MB large and needs 6 MB of memory, 0.7 MB more than the same program without the library: [Small programs](docs/GUIDE.md#small-programs).

Medians on one Mac on 29 December 2026, your numbers will differ. Measure yourself: `dotnet run --project benchmarks/Consolette.Benchmarks -c Release -- quick`.

## Documentation

| | |
|---|---|
| [Guide](docs/GUIDE.md) | everything with examples: messages, tables, charts, questions, screens, logs, tests, commands |
| [One line for every task](docs/FEATURES.md) | what works, and what does not work yet |
| [Make your own](docs/EXTENDING.md) | components, questions, themes, spinners |
| [In your shell](docs/SHELLS.md) | the command `cui` |
| [The words of the library](docs/WORDS.md) | another language |
| [Changelog](CHANGELOG.md) | what is new in every version |
| [Contributing](CONTRIBUTING.md) | how to report something or to add it |

Python and Go are planned, not available yet.

## License

[MIT](LICENSE). Some themes use the colors of other open source themes: [THIRD-PARTY.md](THIRD-PARTY.md).
