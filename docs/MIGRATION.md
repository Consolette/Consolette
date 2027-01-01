# From one version to the next

What you have to change when a new version breaks something, the newest version first. A version that is not in this list breaks nothing: take it and go on.

What is new stands in the [list of changes](../CHANGELOG.md). Something broke that is not here? That is a bug, please [open an issue](https://github.com/Consolette/Consolette/issues).

## From 0.1 to 0.2

Two things have changed, and most programs need nothing but the new version. A library of your own that uses Consolette has to be built again with 0.2.

### What prints gives back nothing

`Print()`, `UI.Table`, `UI.List`, `UI.Json`, `UI.Code`, `UI.Markdown`, `UI.Diff`, `UI.Error` and `UI.Hex` gave back how many rows they had written. In a command of one line this number became the exit code, so `shop list && echo done` never came to its second part:

```diff
  app.Command("list", "Shows all items", c => c.Do(() => UI.Table(items)));
- shop list; echo $?    # 7, the rows of the table
+ shop list; echo $?    # 0, all is well
```

**You have to change something** only where your program uses the number. The compiler shows you the place: `Cannot implicitly convert type 'void' to 'int'`. Ask the component itself:

```diff
- int rows = UI.List("Milk", "Bread");
+ var list = new BulletList("Milk", "Bread");
+ list.Print();
+ int rows = list.Measure(UI.Output.Width).Height;
```

```csharp
using Consolette;

var list = new BulletList("Milk", "Bread");
list.Print();
int rows = list.Measure(UI.Output.Width).Height;
UI.Info($"{rows} rows");
```

```text
• Milk
• Bread
i 2 rows
```

A command that has to end with a number of its own gives it back as before: `.Do(() => items.Count == 0 ? 1 : 0)`.

### `cui countdown 1:30` is a minute and a half

It was an hour and a half. Now it is read like the clock in a kitchen, and a number alone means seconds.

| You want         | 0.1              | 0.2                 |
|------------------|------------------|---------------------|
| 90 seconds       | `90s`            | `1:30`, `90`, `90s` |
| an hour and a half | `1:30`, `1h30m` | `1:30:00`, `1h30m` |

**You have to change something** only in a script with a colon in the time. `5m`, `90s` and `1h30m` mean the same in both versions.
