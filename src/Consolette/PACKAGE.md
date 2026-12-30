# Consolette

Console programs that are nice to look at, in C#. Tables, charts, progress, questions and whole screens take one line of code each.

![A film of a release in the terminal: a place is chosen from a list, services are checked, three bars run at the same time, then a chart and a number](https://raw.githubusercontent.com/Consolette/Consolette/main/docs/images/demo.svg)

```bash
dotnet add package Consolette
```

```csharp
using Consolette;

new Table("Name", "Load").Row("api", 41).Row("worker", 12).Print();

UI.Ok("12 files copied");

string name = new TextBox("Your name").Ask();
```

- **No sizes.** You give the data. Widths, colors and line breaks come by themselves and follow the window.
- **Works everywhere.** The same code prints plain text in a pipe, in a file and on a build server.
- **Small and fast.** No dependencies, ready for trimming and Native AOT.

It needs .NET 10.

[See every component in your browser](https://consolette.github.io/Consolette/) · [Guide](https://github.com/Consolette/Consolette/blob/main/docs/GUIDE.md) · [One line for every task](https://github.com/Consolette/Consolette/blob/main/docs/FEATURES.md) · [Questions and bugs](https://github.com/Consolette/Consolette/issues)
