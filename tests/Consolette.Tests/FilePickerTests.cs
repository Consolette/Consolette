using System.Diagnostics;
using Xunit;

namespace Consolette.Tests;

/// <summary>The questions for files and folders, with a list of files and with real folders.</summary>
public sealed class FilePickerTests
{
    private static readonly DateTime Day = new(2026, 12, 3, 10, 5, 0);

    private static readonly FileItem[] Photos =
    [
        new("photos/2025/snow.jpg", 2_400_000, Day), new("photos/2026/beach.jpg", 3_100_000, Day.AddDays(4)),
        new("photos/img10.png", 48_200, Day), new("photos/img2.png", 48_200, Day.AddDays(1)), new("photos/cat.png", 840_000, Day.AddDays(9)),
        new("photos/.thumbs/a.png", 12), new("photos/notes.txt", 820, Day.AddDays(-90)),
    ];

    private static FilePicker Picker(string question = "Which?") => new FilePicker(question).From(Photos);

    private static FilePicker Keys(string text, params ConsoleKey[] then) => new FilePicker("Which?", PromptTests.Keys(text, then)).From(Photos);

    private static string Answer(FilePicker picker)
    {
        string answer = "";
        PromptTests.Recorded(() => answer = picker.Ask());
        return answer;
    }

    // ---------- the picture ----------

    [Fact]
    public void Folders_come_first_and_numbers_are_in_the_order_of_people() => Shown.Is("""
        ? Which?
          /photos/
        ❯ 2025/
          2026/
          cat.png     840 kB  2026-12-12
          img2.png   48.2 kB  2026-12-04
          img10.png  48.2 kB  2026-12-03
          notes.txt    820 B  2026-09-04
          Enter open   ← up   Esc cancel   type to filter
        """, Picker());

    [Fact]
    public void A_narrow_window_leaves_the_date_out_and_then_the_size()
    {
        string[] rows = Shown.Text(Picker(), 24).Split('\n');
        Assert.Contains("  cat.png     840 kB", rows);
        Assert.Contains("  cat.png", Shown.Text(Picker(), 14).Split('\n'));
    }

    [Fact]
    public void Every_look_is_different_and_fits_everywhere()
    {
        Shown.Presets<SelectStyle>(typeof(SelectStyles), style => Picker().Style(style));
        foreach (SelectStyle style in SelectStyles.All)
        {
            foreach (int width in new[] { 200, 64, 40, 24, 12, 6, 2, 1 })
            {
                FilePicker picker = new FilePicker("Which?").From([.. Photos, new("photos/日本語のとても長い名前のファイル 👩‍💻.txt", 5, Day)]).Style(style).Preview();
                Assert.All(picker.ToText(width).Split('\n'), row => Assert.True(CharacterWidth.Width(row.TrimEnd()) <= width, $"{width}: \"{row}\""));
            }
        }
    }

    [Fact]
    public void Folders_without_permission_are_shown_and_cannot_be_opened()
    {
        FilePicker picker = new FilePicker("Which?").From(new FileItem("a/") { Closed = "no permission" }, new FileItem("b.txt"));
        Shown.Is("""
            ? Which?
              /
              a/     (no permission)
            ❯ b.txt
              Enter choose   Esc cancel   type to filter
            """, picker);
        Assert.Contains("❯ b.txt", Shown.Text(picker.Press(ConsoleKey.UpArrow)));
    }

    [Fact]
    public void An_empty_folder_and_a_filter_without_files_say_so()
    {
        Assert.Contains("This folder is empty", Shown.Text(new FilePicker("Which?").From("a/", "b/c").Type("a/")));
        Assert.Contains("No *.gif in this folder", Shown.Text(new FilePicker("Which?").From("b.png").Only("*.gif")));
        Assert.Contains("Nothing matches \"zzz\"", Shown.Text(Picker().Type("zzz")));
    }

    [Fact]
    public void Accents_that_are_characters_of_their_own_stay_in_a_marked_name()
    {
        const string Name = "re\u0301sume\u0301.txt"; // the way macOS often writes "résumé"
        Assert.Contains(Name, new FilePicker("Which?").From(Name, "other.txt").Type("r\u00e9s").ToText(60));
    }

    // ---------- the way through the folders ----------

    [Fact]
    public void Enter_and_right_open_and_left_and_Backspace_go_up_to_the_same_place()
    {
        FilePicker picker = Picker().Press(ConsoleKey.DownArrow).Press(ConsoleKey.Enter);
        Assert.Equal("/photos/2026", picker.Folder);
        picker.Press(ConsoleKey.LeftArrow);
        Assert.Contains("❯ 2026/", Shown.Text(picker));
        picker.Press(ConsoleKey.RightArrow).Press(ConsoleKey.Backspace).Press(ConsoleKey.LeftArrow);
        Assert.Equal("/", picker.Folder);
        Assert.Equal("/", picker.Press(ConsoleKey.LeftArrow).Folder);
        Assert.Contains("❯ 2026/", Shown.Text(picker.Press(ConsoleKey.Enter)));
    }

    [Fact]
    public void Typing_filters_and_the_answer_is_the_whole_path()
    {
        Assert.Equal("photos/img10.png", Answer(Keys("img", ConsoleKey.DownArrow, ConsoleKey.Enter)));
        Assert.Equal("photos/2025/snow.jpg", Answer(Keys("2025/sn", ConsoleKey.Enter)));
        Assert.Equal("photos/2026/beach.jpg", Answer(Keys("/photos/2025/../2026/", ConsoleKey.Enter)));
        Assert.Equal("photos/notes.txt", Answer(Keys("2025/..", ConsoleKey.Enter, ConsoleKey.End, ConsoleKey.Enter)));
    }

    [Fact]
    public void A_typed_folder_that_does_not_exist_is_a_note_and_nothing_moves()
    {
        FilePicker picker = Picker().Type("nowhere/");
        Assert.Equal("/photos", picker.Folder);
        Assert.Contains("! nowhere: there is no such folder", Shown.Text(picker));
    }

    [Fact]
    public void Hidden_files_come_with_ShowHidden_or_with_a_typed_point()
    {
        Assert.DoesNotContain(".thumbs", Shown.Text(Picker()));
        Assert.Contains(".thumbs/", Shown.Text(Picker().ShowHidden()));
        FilePicker picker = Picker().Type(".th");
        Assert.Contains("❯ .thumbs/", Shown.Text(picker));
        for (int i = 0; i < 3; i++) picker.Press(ConsoleKey.Backspace);
        Assert.DoesNotContain(".thumbs", Shown.Text(picker));
    }

    [Fact]
    public void Only_hides_other_files_and_keeps_folders()
    {
        string text = Shown.Text(Picker().Only("*.PNG", ".txt"));
        Assert.Contains("cat.png", text);
        Assert.Contains("notes.txt", text);
        Assert.DoesNotContain("notes.txt", Shown.Text(Picker().Only("*.png")));
        Assert.Contains("2025/", text);
    }

    [Fact]
    public void The_newest_files_first()
    {
        string text = Shown.Text(Picker().NewestFirst());
        Assert.True(text.IndexOf("cat.png", StringComparison.Ordinal) < text.IndexOf("img2.png", StringComparison.Ordinal));
        Assert.True(text.IndexOf("img2.png", StringComparison.Ordinal) < text.IndexOf("img10.png", StringComparison.Ordinal));
    }

    [Fact]
    public void A_folder_is_chosen_with_Enter_and_opened_with_the_arrow()
    {
        Assert.Equal("/photos", Answer(Keys("", ConsoleKey.Enter).Folders()));
        Assert.Equal("/photos/2026", Answer(Keys("", ConsoleKey.DownArrow, ConsoleKey.DownArrow, ConsoleKey.Enter).Folders()));
        Assert.Equal("/photos/2026", Answer(Keys("", ConsoleKey.DownArrow, ConsoleKey.DownArrow, ConsoleKey.RightArrow, ConsoleKey.Enter).Folders()));
        Assert.DoesNotContain("cat.png", Shown.Text(Picker().Folders()));
        Assert.Contains("cat.png", Shown.Text(Picker().FilesAndFolders()));
    }

    // ---------- many ----------

    [Fact]
    public void Space_chooses_files_from_more_than_one_folder()
    {
        var keys = PromptTests.Keys("cat ", ConsoleKey.LeftArrow);
        keys.SendText("photos/2025/ ");
        keys.SendEnter();
        IReadOnlyList<string> files = [];
        string log = PromptTests.Recorded(() => files = new MultiFilePicker("Which?", keys).From(Photos).Ask());
        Assert.Equal(["photos/cat.png", "photos/2025/snow.jpg"], files);
        Assert.Equal("✓ Which?  cat.png, snow.jpg\n", log);
    }

    [Fact]
    public void Without_a_choice_Enter_takes_the_current_file_and_Ctrl_D_ends_on_a_folder()
    {
        PromptTests.Recorded(() =>
        {
            Assert.Equal(["photos/notes.txt"], new MultiFilePicker("Which?", PromptTests.Keys("", ConsoleKey.End, ConsoleKey.Enter)).From(Photos).Ask());
            var keys = PromptTests.Keys("", ConsoleKey.End);
            keys.SendText(" ");
            keys.SendKey(ConsoleKey.Home);
            keys.SendKey(ConsoleKey.D, '\x04', ConsoleModifiers.Control);
            Assert.Equal(["photos/notes.txt"], new MultiFilePicker("Which?", keys).From(Photos).Ask());
        });
    }

    [Fact]
    public void Ctrl_A_chooses_all_files_and_again_none()
    {
        MultiFilePicker picker = Picker().Many().Press(ConsoleKey.A, ConsoleModifiers.Control);
        Assert.Contains("4 chosen", Shown.Text(picker, 90));
        Assert.DoesNotContain("chosen", Shown.Text(picker.Press(ConsoleKey.A, ConsoleModifiers.Control), 90));
    }

    [Fact]
    public void Many_keeps_what_was_set_before()
    {
        FilePicker one = Picker("Attach what?").Help("At most 2").Only("*.png").Validate(path => path.Contains("cat", StringComparison.Ordinal) ? "No cats" : null);
        MultiFilePicker many = one.Many().Press(ConsoleKey.A, ConsoleModifiers.Control).Press(ConsoleKey.D, ConsoleModifiers.Control);
        string text = Shown.Text(many, 90);
        Assert.Contains("? Attach what?", text);
        Assert.Contains("At most 2", text);
        Assert.Contains("✗ No cats", text);
        Assert.DoesNotContain("notes.txt", text);
    }

    // ---------- without a terminal ----------

    [Fact]
    public void A_pipe_gives_paths()
    {
        string log = PipeTests.With("cat.png\n2025/snow.jpg, img2.png\n2026\n", () =>
        {
            Assert.Equal("photos/cat.png", Picker().Ask());
            Assert.Equal(["photos/2025/snow.jpg", "photos/img2.png"], Picker().Many().Ask());
            Assert.Equal("/photos/2026", Picker().Folders().Ask());
        });
        Assert.Equal("✓ Which?  photos/cat.png\n✓ Which?  snow.jpg, img2.png\n✓ Which?  /photos/2026\n", log);
    }

    [Theory]
    [InlineData("dog.png", "There is no file \"dog.png\".")]
    [InlineData("2025", "\"2025\" is a folder, not a file.")]
    [InlineData("notes.txt", "Only *.png can be chosen.")]
    public void A_wrong_path_in_a_pipe_says_what_is_wrong(string line, string problem)
    {
        Exception? error = null;
        PipeTests.With(line + "\n", () => error = Assert.Throws<InvalidOperationException>(() => Picker().Only("*.png").Ask()));
        Assert.Contains(problem, error!.Message);
    }

    [Fact]
    public void The_default_is_where_the_cursor_stands()
    {
        Assert.Contains("❯ img2.png", Shown.Text(Picker().Default("img2.png")));
        PipeTests.With("\n", () => Assert.Equal("photos/img2.png", Picker().Default("img2.png").Ask()));
    }

    [Fact]
    public void In_a_form_Enter_opens_a_folder_and_takes_a_file()
    {
        PromptTests.Recorded(() =>
        {
            FormAnswers answers = new Form("Send", PromptTests.Keys("", ConsoleKey.Enter, ConsoleKey.Enter, ConsoleKey.Enter)).Question("file", Picker()).Ask();
            Assert.Equal("photos/2025/snow.jpg", answers.Get<string>("file"));
        });
        Assert.Contains("(choose) ▼", Shown.Text(new Form("Send").Question("file", Picker())));
    }

    [Fact]
    public void UI_Test_goes_through_the_folders()
    {
        string answer = "";
        Recording shown = UI.Test(() => answer = Picker().Ask(), keys => keys.See("❯ 2025/").Down().Enter().See("/photos/2026/").See("❯ beach.jpg").Enter());
        Assert.Equal("photos/2026/beach.jpg", answer);
        Assert.Equal("✓ Which?  photos/2026/beach.jpg", shown.Text.TrimEnd());
    }

    // ---------- other sources ----------

    [Fact]
    public void Paths_of_Windows_with_drives_work_on_every_system()
    {
        FilePicker Windows() => new FilePicker("Which?").From(@"C:\Users\ann\cv.docx", @"C:\Windows\notepad.exe", @"D:\photos\a.png");
        Shown.Is("""
            ? Which?
              Drives
            ❯ C:\
              D:\
              Enter open   Esc cancel   type to filter
            """, Windows());
        Assert.Equal(@"C:\", Windows().Press(ConsoleKey.Enter).Folder);
        Assert.Equal(@"C:\Users\ann", Windows().Type(@"c:\users\..\").Type(@"Users/ann/").Folder);
        Assert.Contains("❯ C:\\", Shown.Text(Windows().Type(@"C:\").Press(ConsoleKey.LeftArrow)));
        Assert.Equal(@"D:\photos", Windows().Type(@"C:\").Type(@"d:\photos\").Folder);
    }

    [Fact]
    public void A_function_can_give_the_files_of_every_folder()
    {
        int asked = 0;
        FilePicker picker = new FilePicker("Which?").From(folder =>
        {
            asked++;
            return folder switch
            {
                "/" => [new FileItem("logs") { IsFolder = true }, new FileItem("readme.md", 20)],
                "/logs" => [new FileItem("api.log", 2_000, Day)],
                _ => null,
            };
        });
        Assert.Contains("❯ logs/", Shown.Text(picker));
        Assert.Contains("❯ api.log     2 kB  2026-12-03", Shown.Text(picker.Press(ConsoleKey.Enter)));
        Shown.Is("✓ Which?  /logs/api.log", picker.Press(ConsoleKey.Enter));
        Assert.True(asked < 6, $"asked {asked} times");
    }

    [Fact]
    public void A_very_large_folder_stays_fast()
    {
        FilePicker picker = new FilePicker("Which?").From(Enumerable.Range(0, 50_000).Select(i => new FileItem($"file{i}.txt", i, Day)));
        var time = Stopwatch.StartNew();
        picker.ToText(80);
        picker.Type("99").ToText(80);
        picker.Press(ConsoleKey.DownArrow).ToText(80);
        Assert.True(time.Elapsed < TimeSpan.FromSeconds(5), $"{time.Elapsed}");
        Assert.Contains("❯ file199.txt", Shown.Text(picker));
    }

    // ---------- real folders ----------

    [Fact]
    public void The_real_disk_with_links_closed_folders_and_typed_paths()
    {
        string root = Directory.CreateTempSubdirectory("picker-").FullName;
        try
        {
            string deep = Directory.CreateDirectory(Path.Combine(root, "open", "deep")).FullName;
            File.WriteAllText(Path.Combine(deep, "a.txt"), "hello\nworld\n");
            File.WriteAllText(Path.Combine(root, "b.md"), "# Title\n");
            FilePicker picker = new FilePicker("Which?").StartIn(root);
            Assert.Equal(root, picker.Folder);
            Assert.Equal(deep, picker.Type("open/deep/").Folder);
            Assert.Contains("❯ a.txt     12 B", Shown.Text(picker, 200));
            Assert.Contains("world", Shown.Text(new FilePicker("Which?").StartIn(Path.Combine(deep, "a.txt")).Preview(), 200));
            Assert.Equal(Path.Combine(deep, "a.txt"), Answer(new FilePicker("Which?", PromptTests.Keys("open/deep/", ConsoleKey.Enter)).StartIn(root)));

            // A folder that is gone: the next one above it, with a note.
            FilePicker gone = new FilePicker("Which?").StartIn(Path.Combine(root, "x", "y"));
            Assert.Contains("! y: there is no such folder", Shown.Text(gone, 200));
            Assert.Equal(root, gone.Folder);
            Assert.Equal(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), new FilePicker("Which?").StartIn("~").Folder);

            if (OperatingSystem.IsWindows()) return; // links and permissions are different there
            Directory.CreateSymbolicLink(Path.Combine(deep, "round"), "../..");
            File.CreateSymbolicLink(Path.Combine(root, "broken"), "nowhere");
            Assert.Equal(root, new FilePicker("Which?").StartIn(deep).Type("round").Press(ConsoleKey.Enter).Folder);
            FilePicker broken = new FilePicker("Which?").StartIn(root).Type("broken");
            Assert.Contains("→ nowhere", Shown.Text(broken, 200));
            Assert.Contains("is a link that leads nowhere", Shown.Text(broken.Press(ConsoleKey.Enter), 200));

            string closed = Directory.CreateDirectory(Path.Combine(root, "closed")).FullName;
            File.SetUnixFileMode(closed, UnixFileMode.None);
            try
            {
                if (Environment.UserName == "root") return; // nothing is closed for root
                Assert.Contains("closed/  (no permission)", Shown.Text(new FilePicker("Which?").StartIn(root), 200));
                Assert.Contains("! closed: no permission", Shown.Text(new FilePicker("Which?").StartIn(root).Type("closed/"), 200));
            }
            finally
            {
                File.SetUnixFileMode(closed, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // ---------- the default ----------

    private static IReadOnlyList<string> Enter(MultiFilePicker picker)
    {
        IReadOnlyList<string> answer = [];
        UI.Test(() => answer = picker.Ask(), keys => keys.Enter());
        return answer;
    }

    private static string Enter(FilePicker picker)
    {
        string answer = "";
        UI.Test(() => answer = picker.Ask(), keys => keys.Enter());
        return answer;
    }

    [Fact]
    public void Enter_gives_all_files_of_the_default()
    {
        MultiFilePicker Three() => new MultiFilePicker("Which?").From("a", "b", "c");
        Assert.Equal(["b", "c"], Enter(Three().Default(["b", "c"])));
        Assert.Equal(["c", "a"], Enter(Three().Default(["c", "a"])));
        Assert.Contains("2 chosen", Shown.Text(Three().Default(["b", "c"]), 90));
        Assert.Equal(["photos/2025/snow.jpg", "photos/cat.png"], Enter(Picker().Many().Default(["2025/snow.jpg", "cat.png"])));

        // The user can take one away, and a picker can be used again.
        MultiFilePicker picker = Three().Default(["b", "c"]);
        UI.Test(() => Assert.Equal(["c"], picker.Ask()), keys => keys.Space().Enter());
        Assert.Equal(["b", "c"], Enter(picker));
    }

    [Fact]
    public void An_empty_default_means_no_files()
    {
        MultiFilePicker None() => new MultiFilePicker("Which?").From("a", "b/c").Default([]);
        Assert.Empty(Enter(None()));
        PipeTests.With("\n", () => Assert.Empty(None().Ask()));
        UI.Test(() => Assert.Empty(new Form("Send").Question("files", None()).Text("to", "To").Ask().Get<IReadOnlyList<string>>("files")),
            keys => keys.Press(ConsoleKey.Tab).Type("Ann").Enter().Enter());
        // It is only for a user who presses nothing else.
        UI.Test(() => Assert.Equal(["a"], None().Ask()), keys => keys.Down().Enter());
        UI.Test(() => Assert.Equal(["b/c"], None().Ask()), keys => keys.Right().Enter());
    }

    [Fact]
    public void A_default_that_is_gone_is_told_and_the_others_stay()
    {
        MultiFilePicker picker = new MultiFilePicker("Which?").From("a", "b", "c").Default(["c", "x"]);
        Assert.Contains("There is no file \"x\"", Shown.Text(picker, 90));
        Assert.Equal(["c"], Enter(picker));
        Assert.Contains("! x: there is no such file", Shown.Text(new FilePicker("Which?").From("a", "b").Default("x"), 90));
    }

    [Fact]
    public void A_default_in_another_folder_works_in_a_pipe_too() => PipeTests.With("\n\n", () =>
    {
        Assert.Equal("photos/2025/snow.jpg", Picker().Default("2025/snow.jpg").Ask());
        Assert.Equal(["photos/2025/snow.jpg", "photos/cat.png"], Picker().Many().Default(["2025/snow.jpg", "cat.png"]).Ask());
    });

    [Fact]
    public void The_start_and_the_default_can_come_in_any_order()
    {
        FilePicker Files() => new FilePicker("Which?").From("d/a.txt", "d/b.txt", "d/c.txt", "e.txt");
        Assert.Equal("d/b.txt", Enter(Files().StartIn("d").Default("b.txt")));
        Assert.Equal("d/b.txt", Enter(Files().Default("b.txt").StartIn("d")));
        Assert.Equal("d/b.txt", Enter(Files().Default("/d/b.txt").StartIn("d")));
        Assert.Equal("d/b.txt", Enter(Files().Default("b.txt").StartIn("d/a.txt")));
        Assert.Equal("d/a.txt", Enter(Files().StartIn("d/a.txt")));
    }

    /// <summary>A disk that does not see a difference between "a" and "A", like the ones of macOS and Windows.</summary>
    private sealed class SoftDisk(params string[] names) : FileSource
    {
        public override PathRules Rules => PathRules.Unix;
        public override string Start => "/Docs";

        public override List<FileItem>? Read(string folder, out string problem)
        {
            problem = "no";
            return folder == "/" ? [new FileItem("Docs") { IsFolder = true }, new FileItem("Aaa") { IsFolder = true }]
                : Same(folder, "/Docs") ? [.. names.Select(name => new FileItem(name))] : null;
        }

        public override FileItem? Find(string path) => Same(path, "/") || Same(path, "/Docs") ? new FileItem(path) { IsFolder = true }
            : names.Any(name => Same(path, "/Docs/" + name)) ? new FileItem(Rules.NameOf(path)) : null;

        private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("README.md", "/Docs/README.md")]
    [InlineData("readme.md", "/Docs/README.md")]
    [InlineData("b.txt", "/Docs/b.txt")]
    [InlineData("B.txt", "/Docs/B.txt")]
    public void The_name_is_found_the_way_the_disk_finds_it(string name, string expected)
    {
        var browser = new FileBrowser { Files = new SoftDisk("a.txt", "B.txt", "b.txt", "README.md"), StartAt = name };
        Assert.True(browser.TryOne(out string path, out _));
        Assert.Equal(expected, path);

        browser = new FileBrowser { Files = new SoftDisk("a.txt", "B.txt", "b.txt", "README.md"), Many = true, StartWith = [name, "a.txt"] };
        Assert.True(browser.TryMany(out IReadOnlyList<string> paths, out _));
        Assert.Equal([expected, "/Docs/a.txt"], paths);
    }

    [Fact]
    public void On_the_way_up_the_cursor_finds_a_folder_that_was_typed_with_other_letters()
    {
        var browser = new FileBrowser { Files = new SoftDisk("a.txt"), StartIn = "/docs" };
        browser.Key(new ConsoleKeyInfo('\0', ConsoleKey.LeftArrow, false, false, false), out _);
        Assert.Contains("❯ Docs/", new Pane(Shown.Text(browser)).ToText(60));
    }

    [Fact]
    public void A_name_with_other_capital_letters_on_the_real_disk()
    {
        string root = Directory.CreateTempSubdirectory("picker-").FullName;
        try
        {
            foreach (string name in new[] { "a.txt", "b.txt", "c.txt" }) File.WriteAllText(Path.Combine(root, name), name);
            if (!File.Exists(Path.Combine(root, "C.TXT"))) return; // this disk sees the difference
            Assert.Equal(Path.Combine(root, "c.txt"), Enter(new FilePicker("Which?").Default(Path.Combine(root, "C.TXT"))));
            Assert.Equal(Path.Combine(root, "c.txt"), Enter(new FilePicker("Which?").StartIn(Path.Combine(root, "C.TXT"))));
            Assert.Equal([Path.Combine(root, "c.txt"), Path.Combine(root, "b.txt")], Enter(new MultiFilePicker("Which?").StartIn(root).Default(["C.TXT", "b.txt"])));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void A_broken_picture_beside_the_list_is_no_problem()
    {
        string root = Directory.CreateTempSubdirectory("picker-").FullName;
        try
        {
            File.WriteAllBytes(Path.Combine(root, "broken.bmp"), PictureTests.BmpWithHeader(int.MaxValue));
            Assert.Contains("BMP", Shown.Text(new FilePicker("Which?").StartIn(root).Preview(), 90));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
