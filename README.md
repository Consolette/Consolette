# README

Consolette is a fast, beautiful console UI library for C# with native bindings for C, Python, and Go.

## Quick Start

```csharp
using Consolette;

// A table with headers and rows
var table = new Table("Service", "Status")
    .AddRow(["api", "✓ running"])
    .AddRow(["worker", "✗ stopped"]);
UI.Print(table);

// A progress bar
var bar = new ProgressBar().WithLabel("Deploying").WithMax(100);
bar.Progress = 64;
UI.Print(bar);

// A chart
var chart = new BarChart()
    .Add("api", 82)
    .Add("worker", 45);
UI.Print(chart);
```

## Examples

### Titled pane

```csharp
UI.Print(new Pane { Title = "Logs" }
    .WithContent("request completed
200 GET /health"));
```

### Table with styling

```csharp
var table = new Table(["Service", "Region", "CPU"])
    .AddRows([
        ["api-1", "London", "41.5"],
        ["worker-1", "Durham", "12.0"]
    ]);
UI.Print(table.WithStyle(TableStyles.Rounded));
```

### Bar chart

```csharp
var chart = new BarChart()
    .Add("api", 82)
    .Add("worker", 45)
    .Add("cache", 67);
UI.Print(chart.WithStyle(BarChartStyles.ByValue));
```

### Progress bar

```csharp
var bar = new ProgressBar()
    .Style(ProgressBarStyles.Bold)
    .WithLabel("Deploying")
    .WithMax(100);
bar.Progress = 64;
UI.Print(bar);
```

### Tree

```csharp
var tree = new Tree();
tree.Add("src").Add("Button.cs");
tree.Add("docs").Add("README.md");
UI.Print(tree.Style(TreeStyles.Rounded));
```

## Features

- **Tables** — headers, alignment, fixed and automatic widths, wrapping
- **Trees** — hierarchical data with expand/collapse support
- **Charts** — bar charts and share-of-total charts
- **Input controls** — text boxes, password, numbers, selects, multi-selects, confirmations
- **Progress** — progress bars, spinners, status indicators
- **Live updates** — smooth animations, frame diffing, updates from any thread
- **Full-screen apps** — panes, tabs, forms, Tab navigation
- **Themes** — multiple built-in themes, one-line theme switching
- **Color modes** — full color, 256 colors, 16 colors, no color (NO_COLOR)
- **ASCII fallback** — works on terminals without Unicode support

## Installation

Add a reference to the Consolette library:

```bash
dotnet add reference path/to/src/Consolette/Consolette.csproj
```

Or copy the source files into your project. The library has **zero runtime dependencies** and works with trimming and Native AOT.

## Showcase

Run the showcase application to see everything Consolette can do:

```bash
dotnet run --project samples/Consolette.Showcase
```

List all pages:

```bash
dotnet run --project samples/Consolette.Showcase -- --list
```

View a specific page:

```bash
dotnet run --project samples/Consolette.Showcase -- --page table
```

View all pages in sequence:

```bash
dotnet run --project samples/Consolette.Showcase -- --all
```

## Examples

### Table with headers

```csharp
var table = new Table()
    .AddColumn("Name")
    .AddColumn("Score");

table.AddRow("Alice", "95");
table.AddRow("Bob", "87");

Console.WriteLine(table);
```

### Progress bar

```csharp
var progress = new ProgressBar()
    .WithLabel("Downloading")
    .WithMax(100)
    .WithShowPercentage(true);

progress.Progress = 50;
progress.Render(ScreenBuffer.Create(80, 24), 0, 0, 60);
```

### Input with validation

```csharp
var reader = new ConsoleInputReader();
var textBox = new TextBox(reader)
    .WithLabel("Project name")
    .WithPlaceholder("my-project")
    .WithValidator(text => 
        string.IsNullOrWhiteSpace(text) 
            ? (false, "Name is required") 
            : (true, ""));

textBox.Render(buffer, 0, 0, 40);
```

### Theme switching

```csharp
ThemeManager.Current = UiThemes.Ember;
// or
ThemeManager.Use(UiThemes.Lagoon);
```

## Design Philosophy

Consolette is designed to be:

- **Fast** — efficient frame diffing, minimal allocations, no flicker
- **Beautiful** — original visual language, thoughtful color choices, smooth animations
- **Simple** — intuitive API, one-liner examples, easy to discover
- **Portable** — works on all platforms, graceful fallbacks, no special fonts required

## Requirements

- .NET 10.0 or later
- A terminal with ANSI escape code support (or fallback to ASCII mode)

## Performance

Consolette is optimized for performance:

- **Live updates**: frame diffing writes only changed cells
- **No flicker**: all rendering goes through ScreenBuffer and FrameDiff


## Native Bindings

Consolette can be used from C, Python, and Go via Native AOT shared libraries.

### C

```c
#include "consolette.h"

Consolette_Init();
// ... use the library ...
Consolette_Shutdown();
```

### Python

```python
import consolette

consolette.init()
# ... use the library ...
consolette.shutdown()
```

### Go

```go
import "github.com/fihorvat/consolette-go"

consolette.Init()
defer consolette.Shutdown()
// ... use the library ...
```

Build the shared library:

```bash
dotnet publish src/Consolette -c Release -r <runtime> -p:PublishAot=true
```

## Documentation

- `docs/design.md` — visual design guide and principles
- `docs/screenshots/` — screenshots of the showcase and examples

## Testing

Run the test suite:

```bash
dotnet test Consolette.slnx -c Release
```

Run benchmarks:

```bash
dotnet run -c Release --project benchmarks/Consolette.Benchmarks
```

## Contributing


## License

TBD (not yet licensed for public release)

## Acknowledgments
