namespace Consolette.TryOut;

/// <summary>
/// The tries, one after the other. What the program can see itself it does not ask. <paramref name="wait"/> gets seconds.
/// </summary>
internal sealed class Tries(Action<double> wait)
{
    private const string Pasted = "Ann lives in Leeds";
    private const int Rooms = 40;

    private readonly Report _report = new();

    /// <summary>Writes the result into the file. False without a terminal, because then there is nothing to try.</summary>
    public bool Run(string file)
    {
        if (!UI.Terminal.IsInteractive)
        {
            UI.Error("This program needs a real window. Start it there, without a pipe.");
            return false;
        }

        (string Name, Func<string> Work)[] all =
        [
            ("Signs and colors", Signs), ("Movement", Movement), ("Typing", () => Twice(Typing)), ("Paste", () => Twice(Paste)), ("Lists", () => Twice(Lists)),
            ("Clicks and the wheel", Clicks), ("Mark with the mouse", Mark), ("Size of the window", Size), ("Back in the terminal", Back),
        ];

        new Banner("Consolette").Style(BannerStyles.Depth with { Gradient = true }).Play();
        UI.Print($"{all.Length} short tries, about three minutes. Do what the text says. Esc jumps over a try.");
        for (int i = 0; i < all.Length; i++)
        {
            Console.WriteLine();
            UI.Rule($"{i + 1} of {all.Length}  {all[i].Name}");
            Try(all[i].Name, all[i].Work);
        }

        Finish(file);
        return true;
    }

    // ---------- the tries: each gives a note back ----------

    private string Signs()
    {
        new Table("Town", "Load", "State").Row("Leeds", 41.5, UI.Line().Success("✓ ready")).Row("Zürich", 78.4, UI.Line().Warning("▲ busy")).Row("東京", 99.1, UI.Line().Error("✗ full"))
            .Style(TableStyles.Rounded).Print();
        new BarChart().Add("Leeds", 41.5).Add("Durham", 12).Add("London", 78.4).Print();
        new Tree("shop").Add("src", b => b.Leaf("app.cs").Leaf("data.cs")).Leaf("README.md").Print();
        Console.WriteLine();
        return Asked("Are all lines closed, all signs drawn and all colors there?");
    }

    private string Movement()
    {
        UI.Progress(p =>
        {
            ProgressTask copy = p.Add("Copy the files", 100), build = p.Add("Build", 100), test = p.Add("Test", 100);
            for (int i = 0; i < 100; i++)
            {
                wait(0.04);
                copy.Advance(1);
                if (i % 2 == 1) build.Advance(2);
                if (i % 10 == 9) test.Advance(10);
            }
        });
        return Asked("Did the bars move without flicker, and was the cursor hidden?");
    }

    private static string Typing()
    {
        UI.Print("1. Type the word and the number: Leeds 42");
        UI.Print("2. Press ← two times, so that the cursor stands before 42");
        UI.Print("3. Type 1. Now the line says Leeds 142. Press Enter");
        string text = UI.Ask("Your line");
        return text == "Leeds 142" ? "" : throw new BadException($"the program got \"{text}\"");
    }

    private static string Paste()
    {
        if (!UI.Copy(Pasted)) throw new OperationCanceledException("this terminal cannot be asked to copy");
        string text = UI.Ask($"Your clipboard has \"{Pasted}\" now. Paste it here and press Enter");
        return text == Pasted ? "" : throw new BadException($"the program got \"{text}\"");
    }

    private static string Lists()
    {
        string town = UI.Select("Go to Durham with ↑ ↓ and press Enter", ["Leeds", "London", "Durham", "Bolton"]);
        if (town != "Durham") throw new BadException($"the program got {town}");
        IReadOnlyList<string> two = new MultiSelect<string>("Choose Leeds and Bolton with the space bar").Items("Leeds", "London", "Durham", "Bolton").Ask();
        return two is ["Leeds", "Bolton"] ? "" : throw new BadException($"the program got {string.Join(", ", two)}");
    }

    private static string Clicks()
    {
        string[] corners = ["top left", "top right", "bottom left", "bottom right"];
        var clicked = new HashSet<string>();
        string? room = null;
        Select<string> rooms = new Select<string>($"Turn the wheel down and click twice on Room {Rooms}")
            .Items([.. Enumerable.Range(1, Rooms).Select(i => $"Room {i}")]).OnAnswer(r => room = r);
        Split window = Split.Rows("top", "list", "bottom", "keys").Area("top", a => a.Size(3).Columns(corners[0], corners[1]))
            .Area("bottom", a => a.Size(3).Columns(corners[2], corners[3])).Area("keys", a => a.Size(1));

        UI.FullScreen(screen =>
        {
            screen.Mouse();
            while (clicked.Count < corners.Length || room != $"Room {Rooms}")
            {
                screen.Show(Draw);
                ConsoleKeyInfo key = screen.ReadKey();
                if (key.Key == ConsoleKey.Escape) break;
                screen.Use(key);
            }
        });

        UiComponent Draw()
        {
            foreach (string corner in corners)
                window.Show(corner, new Pane(clicked.Contains(corner) ? UI.Line().Success("✓ " + corner) : UI.Line("Click here: " + corner)).Expand().OnClick(() => clicked.Add(corner)));
            return window.Show("list", rooms).Show("keys", UI.Line().Muted("Click on all four corners too.   Esc jumps over"));
        }

        string note = $"{clicked.Count} of {corners.Length} corners, {room ?? "no room"}";
        if (clicked.Count == corners.Length && room == $"Room {Rooms}") return note;
        throw clicked.Count == 0 && room is null ? new OperationCanceledException(note) : new BadException(note);
    }

    private static string Mark()
    {
        TextBox from = new TextBox("Text").StartWith(Pasted), to = new TextBox("Copy");
        bool wants = UI.FullScreen(() => new Stack(from, to, UI.Line(), UI.Line("Pull the mouse over the word Leeds and press Ctrl+C."),
            UI.Line("Then click behind the word Copy and press Ctrl+V."), UI.Line().Muted("Enter goes on, Esc jumps over")), keys =>
        {
            keys.Mouse().ShowKeys(false).On("Esc", "jump over", keys.Close);
            to.OnAnswer(_ => keys.Close());
        });
        if (to.Text.Length == 0) throw new OperationCanceledException("nothing was copied");
        return wants && to.Text.Trim() == "Leeds" ? "" : throw new BadException($"the program got \"{to.Text}\"");
    }

    private static string Size()
    {
        var sizes = new SizeWatch();
        UI.FullScreen(screen =>
        {
            screen.Show(() =>
            {
                sizes.See(screen.Width, screen.Height);
                return new Pane(new Stack(
                    new Banner($"{screen.Width} × {screen.Height}"),
                    UI.Line(sizes.WasSmaller ? "✓ " : "  ").Text("Make the window smaller"),
                    UI.Line(sizes.WasLarger ? "✓ " : "  ").Text("Make it larger than at the beginning"),
                    UI.Line().Muted("Then press Enter. Esc jumps over"))).Title("The frame has to touch all four sides").Expand();
            });
            while (screen.ReadKey().Key is not (ConsoleKey.Enter or ConsoleKey.Escape)) { }
        });
        if (!sizes.WasSmaller && !sizes.WasLarger) throw new OperationCanceledException("the size stayed the same");
        Asked("Did the frame follow the window and touch all four sides?");
        return sizes.ToString();
    }

    private static string Back() => Asked("Scroll up a little. Is everything from before still there, without pieces of the full screens?");

    // ---------- around them ----------

    /// <summary>Asks the person. A "no" becomes a bad result with the words of the person.</summary>
    private static string Asked(string question)
    {
        if (UI.Select(question, ["Yes", "No, something is wrong"]) == "Yes") return "";
        throw new BadException(UI.Ask("What did you see?"));
    }

    /// <summary>Who misread the text may do it once more. What came out first stands in the note.</summary>
    private static string Twice(Func<string> work)
    {
        try
        {
            return work();
        }
        catch (BadException first)
        {
            UI.Warn($"Not yet, {first.Message}. Please do it once more. Esc goes on");
            try
            {
                work();
            }
            catch (OperationCanceledException)
            {
                throw new BadException(first.Message);
            }

            return $"the second time, first {first.Message}";
        }
    }

    private void Try(string name, Func<string> work)
    {
        try
        {
            string note = work();
            _report.Add(name, Outcome.Good, note);
            UI.Ok(name);
        }
        catch (BadException bad)
        {
            _report.Add(name, Outcome.Bad, bad.Message);
            UI.Warn($"Written down: {bad.Message}");
        }
        catch (OperationCanceledException skipped)
        {
            _report.Add(name, Outcome.Skipped, skipped.Message);
            UI.Muted("Jumped over");
        }
        catch (Exception error)
        {
            _report.Add(name, Outcome.Bad, error.ToString());
            UI.Error(error.Message);
        }
    }

    private void Finish(string file)
    {
        Console.WriteLine();
        UI.Rule("The result");
        _report.ToTable().Print();
        string text = _report.ToText(UI.Terminal.ToText(80));
        file = Saved(text, file);
        Console.WriteLine();
        UI.Ok($"{_report.Good} of {_report.Count} are good. Please send this file: {Path.GetFullPath(file)}");
        if (UI.Copy(text)) UI.Muted("The text is in your clipboard too.");
        UI.WaitForKey("Press a key to close"); // after a double click the window goes away with the program
    }

    /// <summary>Three minutes of work must not be lost because the folder cannot be written.</summary>
    private static string Saved(string text, string file)
    {
        try
        {
            file = Free(file);
            File.WriteAllText(file, text);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            file = Free(Path.Combine(Path.GetTempPath(), Path.GetFileName(file)));
            File.WriteAllText(file, text);
        }

        return file;
    }

    /// <summary>The result of an earlier run stays. The next one is in <c>consolette-try-2.txt</c>.</summary>
    private static string Free(string file)
    {
        string free = file;
        for (int i = 2; File.Exists(free); i++)
            free = Path.Combine(Path.GetDirectoryName(file) ?? "", $"{Path.GetFileNameWithoutExtension(file)}-{i}{Path.GetExtension(file)}");
        return free;
    }

    private sealed class BadException(string message) : Exception(message);
}
