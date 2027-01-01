# How to add a component

This page is for the library itself. For a component in your own program one method is enough, see [Make your own](EXTENDING.md).

Read these files first, they are short and show everything: `src/Consolette/Components/Callout.cs` and `CalloutStyle.cs` (a component and its styles), `src/Consolette/Components/UiBlock.cs` (the base), `src/Consolette/Components/RowKit.cs` (tools for rows), `samples/Consolette.Showcase/Catalog/MessageExamples.cs` (examples), `tests/Consolette.Tests/SmallComponentTests.cs` (tests).

## The way it is used

- One line gives a good picture: `new Gauge("Disk", 72).Print();`. Everything else is optional and chained: `.Title("…").Style(GaugeStyles.Arc)`. Methods have the name of the thing, never `With…` or `Set…`.
- Data goes in directly: `From(items, x => x.Name, x => x.Value)`. Nobody writes a loop to fill a component.
- Nobody types a width, a height or a buffer size. The component takes the window it gets, from 1 to 200 columns, and becomes simpler when it is narrow. `Width(n)` is only a limit.
- Everything can stand in everything: a component that holds content takes `UiComponent`, and a text is one too.
- One thing has one name everywhere (`NameTests` checks some of them):

  | What | Name |
  | --- | --- |
  | A preset or the color and effects of a text | `Style(…)` |
  | A color by its meaning | `Tone(…)` |
  | One row, the end is "…" / is cut off | `Shorten()` / `Cut()` |
  | The most rows, items, width | `MaxRows(n)`, `MaxItems(n)`, `MaxWidth(n)` |
  | The smallest and the largest value | `Min(x)`, `Max(x)`, `Range(from, to)` |
  | Shows or hides a part | the name of the part: `Legend(false)`, `Percent()` |
  | How a value is written | `Show(x => …)`, for numbers `Format("N2")` |
  | A function that is called later | `On…(…)` |
  | A message / a color that says the same | `Ok`, `Warn`, `Error`, `Info` / `Success`, `Warning`, `Error`, `Info` |

- A text that is shown is a `StyledLine`, never a `string`: a parameter (`Title(StyledLine title)`), a list (`params StyledLine[] names` and beside it `IEnumerable<string>`) and a function (`Func<T, StyledLine> name`). So a plain string is shown as it is, and in `$"…"` tags and formats work, everywhere the same. Keep it and draw `text.Row(theme, style)`, or take `text.Plain()` when the component has colors of its own. A place for any value (`object?`) gets a second method with `StyledLine?` that passes on `text?.AsValue`. `BareStringTests` names every public method that takes a bare string; a name, a path or code stays a string and stands there with its reason.
- A component with levels that open and close gets its keys, its place and its scrolling from `LevelList`, as `Tree`, `JsonView` and `ObjectView` do. It only says which nodes there are and draws one line.
- C# makes a plain string of `ok ? $"{size:bytes}" : "none"`, so the format is lost. Write `UI.Line($"…")` in a condition.
- The order of parameters: the question or the title, then the items, then functions, then options. A list and single values both work: `params IEnumerable<UiComponent> parts`.
- `Say` writes a line, `Write` stays in the line, `Line` and `Markup` only make a text (`[Pure]`, so rule CA1806 says when it is thrown away).
- User types are in the namespace `Consolette`. Write a doc comment of one short sentence for everything public, in simple English.

## The parts

1. `src/Consolette/<Folder>/X.cs`: `public sealed class X : UiBlock<X>`. Give rows from `Layout(int width, UiTheme theme)`. A row is a list of colored texts (`Row`), never wider than `width`. The base draws the title, limits the width and maps to ASCII.
2. In `XStyle.cs`: `public sealed record XStyle` with `init` properties and `public static class XStyles` with ready-made looks and `All`. At least 6 looks that are really different at first sight, not only another character. One is `Ascii` (only ASCII characters).
3. Colors come only from the theme (`Tone.Accent.Style(theme)`, `theme.MutedStyle`, `theme.SeriesColor(i)`) or from the user. Use the colors: a picture in one color is boring. Never write a fixed color.
4. Examples: a class `XExamples` in `samples/Consolette.Showcase/Catalog/`, at least 5 real examples and `Presets.Examples<XStyle>(…)`. The code that users see is read from the lambda, so write it the way a user would. Then one line in `Catalog.cs`.
   An example that moves is a film, and each of its pictures has its time. `.Moves(…)` is for a component that moves by itself, `Movie.Example` records work with a clock of its own, `Movie.Played` gets keys, and `Step.Work`, `Step.Keys` and `Step.Round` are for pictures that you build yourself. A picture after a key stays 1.4 seconds, so people can read it. The terminal and the website use the same times.
5. One line in `samples/Consolette.Showcase/Catalog/Reference/OptionPlaces.cs`: the page and the classes that are described there. The website then lists all of their options by itself, with the comments and the values that count when somebody writes nothing. A test fails when a public class or a call of `UI` has no page.
6. Tests in `tests/Consolette.Tests/XTests.cs`: compare the whole text with `Shown.Is("""…""", component)`, also in a narrow window, with no data, with one item, with extreme values, with long words and with wide characters (語, 👩‍💻). `Shown.Presets<XStyle>(typeof(XStyles), style => …)` checks the looks.

`CatalogSweepTests` then checks by itself: no two looks are the same, the ASCII look is ASCII, every example fits 1 to 200 columns, the measured size is the drawn size. `tests/docs/check_code.py` compiles and runs the code of every example and compares it with the picture.

Every public member has a `/// <summary>`: one or two short sentences, and an example when it helps. Editors show it while somebody types, the website and the pages for an AI show it too, and the library does not build without it. `check_code.py` compiles these examples. A name that they do not explain, such as `tasks`, stands in `tests/docs/stand_ins.cs`.

## Plain mode

With `UI.Plain` (or `CONSOLETTE_PLAIN=1`, for screen readers) nothing is drawn: the base takes the rows of a component, removes lines and blocks and writes words instead of signs (`PlainRows`). A text or a table needs nothing else. A component that says something only with a drawing, such as a chart, says it in words: override `PlainLayout` in `src/Consolette/Plain/`, for example "api-1: 93". Look at it with `CONSOLETTE_PLAIN=1 dotnet run ...`. `PlainSweepTests` draws the whole catalog this way.

A window says all of itself once, and after a key only the rows that are new. So a component that works in a window tells where its user is and what a key has changed:

- `PlainRows.Add(rows, text, isHere, theme)` puts "> " before the item with the cursor. A long text stays one text for whoever listens.
- A list shows the page from `PlainRows.PageOf`, with `MoreAbove` and `MoreBelow`.
- A question that is a drawing says its value with `Told`, and `ChangesWith` names the keys that change it.
- `Heard.Is("""…""", component)` is the test: the whole talk, with `[Down]` for a key and below it what is said then.

## Data for other programs

A command with `--json` writes data and no pictures. A component that shows records, such as a table, a list or a tree, says so in `src/Consolette/Data/`: `HasData` is true and `WriteData` writes them, all of them and with their own types. A component that holds others names them in `Nested`, so the data in it is found; `NestedTests` finds the ones that forget it. A picture of one value, such as a `Badge` in a cell, only needs `WriteData`. Everything else is for people and needs nothing. A native program without `.Json()` carries nothing of this.

## Changes while it is shown

A call that changes what a chart, a table or another part with live data shows ends with `return Redrawn();` and not with `return this;`. Then every window that shows the part draws it again, also when a timer has changed it. The base holds the `Gate` of a component while it makes the rows, and `Add` holds it while it writes. A component that can have parts of the program inside has no `Gate`: such a part could wait for a lock that the program holds. It makes a new list for every change and draws a copy of itself, as `Steps` does. `ChangeTests` has one line for each of them.

## Speed

A component draws in well under a millisecond. Measure a text once, avoid regular expressions and LINQ over single characters in code that runs for every row, no reflection except the documented `From<T>` of tables.
