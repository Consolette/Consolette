namespace Consolette.Cli;

/// <summary>The commands that show something and end.</summary>
internal static class ShowCommands
{
    private static readonly Option Title = new("title", "A title", "TEXT", 't');

    private static readonly string[] Tones = ["accent", "success", "warning", "error", "info", "muted"];

    public static Command[] All { get; } =
    [
        new("Data", "table", "Show JSON, CSV or the output of a command as a table", "cui table [ROW...] [options]", Table)
        {
            Options =
            [
                Title, Styles.Option<TableStyle>(typeof(TableStyles)), .. Source.DataOptions,
                new("numbered", "A number before every row"),
                new("total", "Sums below the columns with numbers"),
                new("no-header", "The data has no names of columns in the first line"),
                new("expand", "As wide as the window"),
            ],
            Examples =
            [
                ("Any JSON", "curl -s https://api.github.com/users/dotnet/repos | cui table -c name,language,stargazers_count:Stars --sort -stargazers_count -n 5"),
                ("The output of another command", "df -h | cui table --style Rounded"),
                ("Directly, the first word has the names", "cui table Name,Load api,41 worker,12"),
            ],
        },
        new("Data", "list", "Show names and values below each other", "cui list [NAME=VALUE...] [options]", KeyValues)
        {
            Options = [Title, Styles.Option<KeyValueListStyle>(typeof(KeyValueListStyles)), .. Source.DataOptions],
            Examples = [("Facts about a server", "cui list Host=api-1 Region=London Load=41%")],
        },
        new("Data", "tree", "Show paths or JSON as a tree", "cui tree [PATH...] [options]", Tree)
        {
            Options = [Title, Styles.Option<TreeStyle>(typeof(TreeStyles)), Source.File],
            Examples = [("The files of a project", "git ls-files | cui tree --title \"My project\""), ("JSON", "cui tree --file package.json")],
        },
        new("Charts", "chart", "Compare numbers with bars", "cui chart [NAME=NUMBER...] [options]", Chart)
        {
            Options =
            [
                Title, new("style", "How it looks", "NAME", 's', () => Styles.Names<BarChartStyle>(typeof(BarChartStyles)).Union(Styles.Names<ColumnChartStyle>(typeof(ColumnChartStyles)))),
                new("standing", "Standing bars"),
                new("share", "Parts of a whole, in percent"),
                .. Source.DataOptions,
            ],
            Examples =
            [
                ("From words", "cui chart api=41 worker=12 db=77"),
                ("The largest folders", "du -sk * | sort -rn | head -8 | cui chart --title \"Size in KB\""),
            ],
        },
        new("Charts", "spark", "A very small chart in one line", "cui spark [NUMBER...] [options]", Spark)
        {
            Options = [new("label", "A text before it", "TEXT", 'l'), new("numbers", "Also show the lowest, highest and last number"), Styles.Option<SparklineStyle>(typeof(SparklineStyles)), Source.File],
            Examples = [("Numbers", "cui spark 3 7 4 9 12 8 --label Requests --numbers")],
        },
        new("Charts", "card", "One important number", "cui card NAME VALUE [options]", Card)
        {
            Options = [new("change", "How it changed, in percent", "NUMBER"), new("trend", "Numbers for a small line", "1,2,3"), new("note", "A small text below", "TEXT"), Styles.Option<StatCardStyle>(typeof(StatCardStyles))],
            Examples = [("With a change", "cui card Visitors 12400 --change 8.2 --trend 3,5,4,8,9")],
        },
        new("Text", "say", "Print text with colors: \"<green>ok</>\"", "cui say TEXT", args => Print(UI.Markup(Source.TextOf(args, "a text"))))
        {
            Options = [Source.File],
            Examples = [("Colors by meaning or by name", "cui say \"Deploy <bold success>finished</> in <accent>12 s</>\"")],
        },
        Line("ok", "Say that something worked", UI.Ok),
        Line("warn", "Say that something needs attention", UI.Warn),
        Line("error", "Say that something failed (on the error stream)", UI.Error, error: true),
        new("Text", "note", "A message that must not be overlooked", "cui note TEXT [options]", Note)
        {
            Options = [Title, new("kind", "What it is about", "KIND", 'k', () => ["info", "tip", "success", "warning", "error"]), Styles.Option<CalloutStyle>(typeof(CalloutStyles)), Source.File],
            Examples = [("A warning", "cui note --kind warning \"The certificate ends in 5 days.\"")],
        },
        new("Text", "rule", "A line across the window, with a title", "cui rule [TITLE] [options]",
            args => Print(new Rule(args.Text).Style(args.Style<RuleStyle>(typeof(RuleStyles)) ?? RuleStyles.Line)))
        {
            Options = [Styles.Option<RuleStyle>(typeof(RuleStyles))],
            Examples = [("Between two parts of a script", "cui rule Tests --style Heavy")],
        },
        new("Text", "badge", "Short facts as small labels", "cui badge TEXT... [options]", Badges)
        {
            Options = [new("tone", "The color", "TONE", Choices: () => Tones), Styles.Option<BadgeStyle>(typeof(BadgeStyles))],
            Examples = [("Labels", "cui badge build=passing coverage=93% --tone success")],
        },
        new("Layout", "pane", "A frame around text or the output of a command", "cui pane [TEXT] [options]", Pane)
        {
            Options =
            [
                Title, new("footer", "A text in the lower border", "TEXT"), new("tone", "The color of the border", "TONE", Choices: () => Tones),
                new("expand", "As wide as the window"), Styles.Option<PaneStyle>(typeof(PaneStyles)), Source.File,
            ],
            Examples = [("Around a command, colors stay", "git log --oneline --color=always -5 | cui pane --title \"Last commits\"")],
        },
        new("Layout", "columns", "Several texts beside each other", "cui columns TEXT... [options]",
            args => Print(new Columns([.. args.Words.Select(UiComponent (word) => UI.Ansi(word))]).Style(args.Style<ColumnsStyle>(typeof(ColumnsStyles)) ?? ColumnsStyles.Plain)))
        {
            Options = [Styles.Option<ColumnsStyle>(typeof(ColumnsStyles))],
            Examples = [("Two pictures", "cui columns \"$(cui chart a=1 b=2 --color always)\" \"$(cui pane Hello)\"")],
        },
    ];

    private static Command Line(string name, string summary, Action<string> show, bool error = false) =>
        new("Text", name, summary, $"cui {name} TEXT", args =>
        {
            string text = Source.TextOf(args, "a text").TrimEnd('\n');
            if (error) UI.Output = Program.ErrorOutput(args);
            show(text);
            return Exit.Ok;
        })
        {
            Examples = [("In a script", name == "error" ? "cp a b || cui error \"The copy failed\"" : $"cui {name} \"12 files copied\"")],
        };

    internal static int Print(UiComponent component)
    {
        if (Program.Width is { } width) component = new Place(component).Width(width);
        UI.Print(component);
        return Exit.Ok;
    }

    private static int Table(Arguments args)
    {
        // "Name,Load" "api,41": every word is a row.
        Data data = Source.DataOf(args, words => Data.Parse(string.Join('\n', words), args.Get("from") is null or "auto" ? "csv" : args.Get("from")!));
        bool header = !args.Has("no-header");
        if (!header) data = data.WithoutHeader();
        Table table = new Table([.. data.Headers]).ShowHeader(header);
        for (int c = 0; c < data.Headers.Count; c++)
            if (data.IsNumeric(c)) table.Column(data.Headers[c], column => column.Right());
        table.Rows(data.Rows.Select(row => row.Select(object? (cell) => cell).ToArray()));
        if (args.Has("total"))
        {
            table.Footer([.. Enumerable.Range(0, data.Headers.Count).Select(object? (c) =>
                data.IsNumeric(c) ? data.Sum(c) : c == 0 ? "Total" : "")]);
        }

        if (args.Get("title") is { } title) table.Title(UI.Markup(title));
        if (args.Style<TableStyle>(typeof(TableStyles)) is { } style) table.Style(style);
        return Print(table.Numbered(args.Has("numbered")).Expand(args.Has("expand")));
    }

    private static int KeyValues(Arguments args)
    {
        Data data = Source.DataOf(args, Pairs);
        var list = new KeyValueList();
        // One row with many columns, or many rows with a name and a value.
        if (data.Rows.Count == 1 && data.Headers.Count > 2) foreach (var (name, i) in data.Headers.Select((n, i) => (n, i))) list.Add(name, data.Rows[0][i]);
        else foreach (string?[] row in data.Rows) list.Add(row[0] ?? "", string.Join("  ", row.Skip(1)));
        if (args.Get("title") is { } title) list.Title(UI.Markup(title));
        if (args.Style<KeyValueListStyle>(typeof(KeyValueListStyles)) is { } style) list.Style(style);
        return Print(list);
    }

    // "api=41" "db=77", also "api:41" and "api 41".
    private static Data Pairs(List<string> words) => Data.Of(["Name", "Value"], words.Select(word =>
    {
        int at = word.LastIndexOf('=');
        if (at < 0) at = word.LastIndexOf(':');
        return at < 0 ? throw new UsageException($"\"{word}\" needs a name and a value: name=value") : new string?[] { word[..at].Trim(), word[(at + 1)..].Trim() };
    }));

    /// <summary>Names and numbers: the first column with numbers and the first one with texts.</summary>
    private static List<(string Name, double Value)> Values(Arguments args)
    {
        Data data = Source.DataOf(args, Pairs);
        if (data.Headers.Count == 1)
        {
            // Lines like "api 41", "41 api" (uniq -c, du) or only numbers.
            return [.. data.Rows.Select((row, i) =>
            {
                string line = row[0]!.Trim();
                string[] parts = line.Split((char[])[' ', '\t', '='], 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (parts.Length == 1) return ($"{i + 1}", Need(line));
                if (Data.TryNumber(parts[0], out double first)) return (parts[1], first);
                int at = line.LastIndexOfAny([' ', '\t', '=']);
                return (line[..at].Trim(), Need(line[(at + 1)..]));
            })];
        }

        // Data without names of columns, for example the output of "du": the first line is data too.
        if (data.Headers.Any(h => Data.TryNumber(h, out _))) data = data.WithoutHeader();
        int[] numeric = [.. Enumerable.Range(0, data.Headers.Count).Where(data.IsNumeric)];
        if (numeric.Length == 0) throw new UsageException($"There is no column with numbers.\nColumns: {string.Join(", ", data.Headers)}");
        int name = Enumerable.Range(0, data.Headers.Count).Except(numeric).DefaultIfEmpty(-1).First();
        int value = args.Has("columns") && numeric.Length > 1 && name < 0 ? numeric[1] : numeric[0];
        if (name < 0 && numeric.Length > 1) name = numeric.First(c => c != value);
        return [.. data.Rows.Select((row, i) => (name < 0 ? $"{i + 1}" : row.ElementAtOrDefault(name) ?? "", Data.ToNumber(row.ElementAtOrDefault(value))))];
    }

    private static double Need(string text) =>
        Data.TryNumber(text.Trim().TrimEnd('%'), out double number) ? number : throw new UsageException($"\"{text}\" is not a number.");

    private static int Chart(Arguments args)
    {
        List<(string Name, double Value)> values = Values(args);
        string? style = args.Get("style");
        if (args.Has("share")) return Print(With(ShareChart.From(values, v => v.Name, v => v.Value)));
        if (args.Has("standing"))
        {
            ColumnChart standing = ColumnChart.From(values, v => v.Name, v => v.Value);
            if (style is not null)
                standing.Style(args.Style<ColumnChartStyle>(typeof(ColumnChartStyles)) ?? throw new UsageException($"Standing bars have no style \"{style}\"."));
            return Print(With(standing));
        }

        BarChart bars = BarChart.From(values, v => v.Name, v => v.Value);
        if (style is not null)
            bars.Style(args.Style<BarChartStyle>(typeof(BarChartStyles)) ?? throw new UsageException($"Only standing bars have the style \"{style}\": add --standing."));
        return Print(With(bars));

        TChart With<TChart>(TChart chart) where TChart : UiBlock<TChart> => args.Get("title") is { } title ? chart.Title(UI.Markup(title)) : chart;
    }

    private static int Spark(Arguments args)
    {
        string text = Source.TextOf(args, "numbers");
        double[] values = [.. text.Split([' ', ',', ';', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries).Select(Need)];
        Sparkline line = new Sparkline(values).ShowNumbers(args.Has("numbers"));
        if (args.Get("label") is { } label) line.Label(label);
        if (args.Style<SparklineStyle>(typeof(SparklineStyles)) is { } style) line.Style(style);
        return Print(line);
    }

    private static int Card(Arguments args)
    {
        if (args.Words.Count < 2) throw new UsageException("A card needs a name and a value: cui card Visitors 12400");
        string value = string.Join(' ', args.Words.Skip(1));
        StatCard card = Data.TryNumber(value, out double number) ? new StatCard(args.Words[0], number) : new StatCard(args.Words[0], value);
        if (args.Number("change") is { } change) card.Change(change);
        if (args.Get("trend") is { } trend) card.Trend([.. trend.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Need)]);
        if (args.Get("note") is { } note) card.Note(note);
        if (args.Style<StatCardStyle>(typeof(StatCardStyles)) is { } style) card.Style(style);
        return Print(card);
    }

    private static int Note(Arguments args)
    {
        string text = Source.TextOf(args, "a text").TrimEnd('\n');
        Callout note = args.Get("kind") switch
        {
            "tip" => Callout.Tip(), "success" => Callout.Success(), "warning" => Callout.Warning(), "error" => Callout.Error(), _ => Callout.Info(),
        };
        note.Add(text.Contains('\x1b') ? UI.Ansi(text) : UI.Markup(text));
        if (args.Get("title") is { } title) note.Title(UI.Markup(title));
        if (args.Style<CalloutStyle>(typeof(CalloutStyles)) is { } style) note.Style(style);
        return Print(note);
    }

    private static int Badges(Arguments args)
    {
        if (args.Words.Count == 0) throw new UsageException("Give one or more labels: cui badge build=passing");
        Tone tone = ToneOf(args) ?? Tone.Accent;
        var badge = new Badge();
        foreach (string word in args.Words)
        {
            string[] parts = word.Split('=', 2);
            if (parts.Length == 2) badge.Add(parts[0], parts[1], tone);
            else badge.Add(word, tone);
        }

        return Print(args.Style<BadgeStyle>(typeof(BadgeStyles)) is { } style ? badge.Style(style) : badge);
    }

    private static int Pane(Arguments args)
    {
        string text = Source.TextOf(args, "a text").TrimEnd('\n');
        var pane = new Pane(text.Contains('\x1b') || args.Words.Count == 0 ? UI.Ansi(text) : UI.Markup(text));
        if (args.Get("title") is { } title) pane.Title(UI.Markup(title));
        if (args.Get("footer") is { } footer) pane.Footer(UI.Markup(footer));
        if (args.Style<PaneStyle>(typeof(PaneStyles)) is { } style) pane.Style(style);
        if (ToneOf(args) is { } tone) pane.Border(tone);
        return Print(pane.Expand(args.Has("expand")));
    }

    private static Tone? ToneOf(Arguments args) => args.Get("tone") is { } name ? Enum.Parse<Tone>(name, ignoreCase: true) : null;

    private static int Tree(Arguments args)
    {
        string text = Source.TextOf(args, "paths").ReplaceLineEndings("\n");
        if (args.Words.Count > 0) text = string.Join('\n', args.Words);
        Tree tree = text.TrimStart() is ['{' or '[', ..] ? JsonTree(text) : PathTree(text);
        if (args.Get("title") is { } title) tree.Title(UI.Markup(title));
        return Print(args.Style<TreeStyle>(typeof(TreeStyles)) is { } style ? tree.Style(style) : tree);
    }

    private static Tree PathTree(string text)
    {
        string[] paths = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return Consolette.Tree.FromPaths(paths);
    }

    private static Tree JsonTree(string text)
    {
        System.Text.Json.JsonDocument document;
        try
        {
            document = System.Text.Json.JsonDocument.Parse(text, new() { AllowTrailingCommas = true, CommentHandling = System.Text.Json.JsonCommentHandling.Skip });
        }
        catch (System.Text.Json.JsonException e)
        {
            throw new UsageException($"This is not correct JSON (line {(e.LineNumber ?? 0) + 1}).");
        }

        using (document)
        {
            var tree = new Tree();
            Fill(name => tree.Add(name), document.RootElement);
            return tree;
        }

        static void Fill(Func<string, TreeNode> add, System.Text.Json.JsonElement value)
        {
            if (value.ValueKind == System.Text.Json.JsonValueKind.Object)
                foreach (System.Text.Json.JsonProperty property in value.EnumerateObject()) One(property.Name, property.Value);
            else if (value.ValueKind == System.Text.Json.JsonValueKind.Array)
                foreach (var (item, i) in value.EnumerateArray().Select((item, i) => (item, i))) One($"[{i}]", item);
            else add(value.ToString());

            void One(string name, System.Text.Json.JsonElement item)
            {
                if (item.ValueKind is System.Text.Json.JsonValueKind.Object or System.Text.Json.JsonValueKind.Array) {
                    TreeNode node = add(name);
                    Fill(child => node.Add(child), item);
                }
                else add($"{name}: {(item.ValueKind == System.Text.Json.JsonValueKind.Null ? "–" : item.ToString())}");
            }
        }
    }
}
