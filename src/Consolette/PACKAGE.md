# Consolette

Beautiful and fast output for programs in the terminal: tables, charts, trees, questions, progress, live screens and whole
command lines. One line gives a good picture, and everything can stand in everything.

```csharp
using Consolette;

new Table("Name", "Load").Row("api", 41).Row("worker", 12).Print();

UI.Ok("12 files copied");

string name = new TextBox("Your name").Ask();
```

- Every component has many looks and takes the colors of a theme.
- Your own types go in directly, with a function that says how they are shown.
- Works in every window from 1 column on, in a pipe, in a file and with a screen reader.
- Ready for trimming and native programs, without other packages.

It needs .NET 10. The documentation, a list of everything it can do and many examples are at
[github.com/fihorvat/Consolette](https://github.com/fihorvat/Consolette).
