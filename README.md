<h1 align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/images/logo-dark.svg">
    <img alt="Consolette" src="docs/images/logo-light.svg" width="560">
  </picture>
</h1>

<p align="center">
  <b>Console programs that are nice to look at, in C#.</b><br>
  Tables, charts, progress, questions and whole screens take one line of code each.
</p>

<p align="center">
  <a href="https://www.nuget.org/packages/Consolette"><img alt="Version on NuGet" src="https://img.shields.io/nuget/v/Consolette?label=NuGet&color=7c3aed"></a>
  <a href="https://github.com/Consolette/Consolette/actions/workflows/build.yml"><img alt="Build" src="https://github.com/Consolette/Consolette/actions/workflows/build.yml/badge.svg?branch=main"></a>
  <a href="LICENSE"><img alt="MIT license" src="https://img.shields.io/badge/license-MIT-0d9488"></a>
</p>

<p align="center">
  <a href="https://consolette.github.io/Consolette/"><b>Try it in your browser</b></a> ·
  <a href="docs/GUIDE.md">Guide</a> ·
  <a href="docs/FEATURES.md">One line for every task</a> ·
  <a href="docs/SHELLS.md">In your shell</a> ·
  <a href="CHANGELOG.md">What is new</a>
</p>

<div align="center">

![A film of a release in the terminal: a place is chosen from a list, services are checked, three bars run at the same time, then a chart and a number](docs/images/demo.svg)

</div>

- **No sizes.** You give the data. Widths, colors and line breaks come by themselves and follow the window.
- **Works everywhere.** The same code prints plain text in a pipe, in a file and on a build server.
- **Small and fast.** No dependencies, ready for trimming and Native AOT. A table with 1,000 rows takes less than a millisecond.
- **Everything fits together.** 86 components, 34 themes, and any component stands in any other.

## Start

.NET 10 is needed.

```bash
dotnet add package Consolette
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
    .Column("State", o => o.Paid, c => c.Show(o => o.Paid ? "paid" : "open"))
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

![A system monitor in the terminal: the processor as a curve, every core as a row of colors, memory, disks, network and a list of processes](docs/images/screen.svg)

This is one of four [live dashboards](https://consolette.github.io/Consolette/dashboards.html). The others show the history of a Git repository, the traffic of a website and which services answer. Each one is a single file that you can take.

A `Split` divides the window into areas with names. Any component stands in any other.

```csharp
var window = Split.Columns("menu", "text").Area("menu", a => a.Size(16));
window["menu"].Show(new Select<string>("Show")
    .Items(["Orders", "Stock"])
    .OnAnswer(page => UI.Toast(page)));
window["text"].Show(new Pane("12 deploys", "0 errors").Title("Today"));

UI.FullScreen(window, keys => keys.On("r", "reload", () => UI.Toast("Loaded")));
```

With `keys.Mouse()` people can click, too: buttons, rows, tabs and days (from version 0.2). Live data, dialogs and a list of all commands: [screens](docs/GUIDE.md#a-screen-of-several-parts), [on top of the screen](docs/GUIDE.md#on-top-of-the-screen).

## Programs to copy

![A film of a chat in the terminal: somebody types a question, and the answer comes word by word, with a table and code](docs/images/programs/chat.svg)

This chat with an AI model is a single file with fewer than 100 lines. There are five such programs. Take the file you like, start it with one line, for example `dotnet run chat.cs`, and change what you need:

| | |
|---|---|
| [chat.cs](samples/Programs/chat.cs) | talks to an AI model, and the answer comes word by word |
| [dashboard.cs](samples/Programs/dashboard.cs) | shows numbers that move in the whole window: cards, a chart and a table |
| [setup.cs](samples/Programs/setup.cs) | asks for settings page by page and writes them into a JSON file |
| [deploy.cs](samples/Programs/deploy.cs) | puts a program online, and brings the old version back when a step fails |
| [logs.cs](samples/Programs/logs.cs) | reads a log while it grows, and filters while you type |

[A film of every program, and a button to copy it](https://consolette.github.io/Consolette/programs.html). `dashboard.cs` and `logs.cs` need version 0.2.

## Art from text

![Five words in large letters: Ship it leans to the right in flowing colors, Ready has a shadow, 2.0 has depth, Good morning is drawn with thin lines, 98.7 percent in small letters](docs/images/art.svg)

Any text becomes a title, in 13 looks and in the colors of your theme. It takes smaller letters when the window is narrow.

```csharp
new Banner("Ship it").Style(BannerStyles.Slant).Play(); // a light runs over it, then it stays
new Banner("Ready").Style(BannerStyles.Shadow).Gradient(Gradient.Sunset).Print();
```

`Play` and the looks `Slant`, `Depth` and `Thin` come with version 0.2. The logo above is such a banner. More: [large letters and pictures](docs/FEATURES.md#big-letters-and-pictures).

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

The showcase has every component with its code, and the four dashboards: its system monitor shows your own computer. Change the looks, the numbers and the data while it runs:

```bash
dotnet run --project samples/Consolette.Showcase -c Release
```

With `-- --serve` at the end it is a page in the browser, for several people at the same time. One line does that for your program too: `await UI.Serve(() => Shop.Run());`. More: [in the browser](docs/GUIDE.md#in-the-browser). Through SSH every program works as it is, and [a server can give people the program and nothing else](docs/GUIDE.md#through-ssh).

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

## Learn more

| | |
|---|---|
| [Guide](docs/GUIDE.md) | everything with examples: messages, tables, charts, questions, screens, logs, tests, commands |
| [All options](https://consolette.github.io/Consolette/reference.html) | every class with its options and defaults, for an AI also as [Markdown](https://consolette.github.io/Consolette/llms.txt) |
| [One line for every task](docs/FEATURES.md) | what works, and what does not work yet |
| [Make your own](docs/EXTENDING.md) | components, questions, themes, spinners |
| [In your shell](docs/SHELLS.md) | the command `cui` for zsh, bash, fish and PowerShell |
| [The words of the library](docs/WORDS.md) | another language |
| [Changelog](CHANGELOG.md) | what is new in every version, and [what to change in your program](docs/MIGRATION.md) when something breaks |

Python and Go are planned, not available yet.

## Take part

Something is missing, or it looks wrong in your terminal? [Tell us](https://github.com/Consolette/Consolette/issues/new/choose), a picture of the window helps a lot. If you want to change something yourself, [Contributing](CONTRIBUTING.md) shows the way from the first build to a new component.

If Consolette is useful for you, a star helps others to find it.

## License

[MIT](LICENSE). Some themes use the colors of other open source themes: [THIRD-PARTY.md](THIRD-PARTY.md).
