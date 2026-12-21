namespace Consolette.Tests;

public class ExceptionViewTests
{
    private sealed class Traced(string message, string trace, Exception? cause = null) : Exception(message, cause)
    {
        public override string StackTrace => trace;
    }

    private static readonly Traced Error = new("It did not work.", """
           at Shop.Cart.Pay(String name, List`1 items) in /nowhere/shop/src/Cart.cs:line 42
           at System.Threading.Tasks.Task.Execute()
           at System.Threading.ThreadPoolWorkQueue.Dispatch()
           at Shop.Program.<Main>$(String[] args) in /nowhere/shop/src/Program.cs:line 7
        """, new Traced("The bank is closed.", "   at Shop.Bank.Send()"));

    [Fact]
    public void Message_first_then_own_lines_then_the_cause() => Shown.Is("""
        ✗ It did not work.
          Traced

          Cart.Pay(string name, List items)  src/Cart.cs:42
          … 2 more
          Program.Main(string[] args)        src/Program.cs:7
          │
          ╰─ ✗ The bank is closed.
               Traced

               Bank.Send()
        """, new ExceptionView(Error));

    [Fact]
    public void In_a_narrow_window_the_file_stands_below() => Shown.Is("""
        ✗ It did not work.
          Traced

          Cart.Pay(…)
            src/Cart.cs:42
          … 2 more
          Program.Main(string[] args)
            src/Program.cs:7
          │
          ╰─ ✗ The bank is closed.
               Traced

               Bank.Send()
        """, new ExceptionView(Error), 32);

    [Fact]
    public void Full_shows_everything()
    {
        string shown = Shown.Text(new ExceptionView(Error).Full(), 120);
        Assert.Contains("System.Threading.Tasks.Task.Execute()", shown);
        Assert.Contains("/nowhere/shop/src/Cart.cs:42", shown);
        Assert.Contains("Shop.Cart.Pay(", shown);
        Assert.DoesNotContain("more", shown);
    }

    [Theory]
    [InlineData("   at Shop.A..ctor(Int32 x)", "new A(int x)")]
    [InlineData("   at Shop.A.<>c__DisplayClass3_0.<Run>b__0(Int32 x)", "A.Run lambda(int x)")]
    [InlineData("   at Shop.A.<Run>g__Local|5_0(String s)", "A.Local(string s)")]
    [InlineData("   at Shop.A.<LoadAsync>d__4.MoveNext()", "A.LoadAsync()")]
    [InlineData("   at Shop.List`1.Add[TKey](TKey key)", "List.Add<TKey>(TKey key)")]
    [InlineData("   bei Shop.A.B() in C:\\src\\A.cs:Zeile 5", "A.B()  src\\A.cs:5")] // .NET in another language
    [InlineData("   just some words", "just some words")]
    // A program without a Main method: names in names.
    [InlineData("   at Program.<Main>$(String[] args)", "Program.Main(string[] args)")]
    [InlineData("   at Program.<>c.<<Main>$>b__0_2()", "Program.Main lambda()")]
    [InlineData("   at Program.<<Main>$>g__Later|0_1(Int32 x)", "Program.Later(int x)")]
    [InlineData("   at Program.<>c.<<<Main>$>b__0_4>d.MoveNext()", "Program.Main lambda()")]
    [InlineData("   at Program.<<<Main>$>g__Later|0_2>d.MoveNext()", "Program.Later()")]
    public void Names_are_the_ones_of_the_source(string line, string expected) => Assert.Contains(expected, Shown.Text(new ExceptionView(new Traced("x", line)), 100));

    private static string Lines(params string[] methods) => string.Join('\n', methods.Select(m => $"   at {m}"));

    private static string Again(int times, params string[] methods) => string.Join('\n', Enumerable.Repeat(Lines(methods), times));

    [Fact]
    public void Lines_that_repeat_are_shown_once()
    {
        var error = new Traced("Too deep.", Lines("Shop.Tree.Check()") + "\n" + Again(200, "Shop.Tree.Walk(Node node)", "Shop.Tree.Visit(Node node)") + "\n" + Lines("Shop.Program.Main()"));
        Shown.Is("""
            ✗ Too deep.
              Traced

              Tree.Check()
              Tree.Walk(Node node)
              Tree.Visit(Node node)
              … these 2 lines 199 more times
              Program.Main()
            """, new ExceptionView(error));
        Assert.Contains("these 2 lines 199 more times", Shown.Text(new ExceptionView(error).Full()));
        Assert.Contains("○ Program.Main()\n│\n○ Tree.Visit(Node node)\n│\n○ Tree.Walk(Node node)\n│\n┊ … these 2 lines 199 more times\n│\n○ Tree.Check()", Shown.Text(new ExceptionView(error).Style(ExceptionStyles.Steps)));
        Assert.DoesNotContain("times", Shown.Text(new ExceptionView(new Traced("x", Again(2, "Shop.Tree.Walk()"))))); // two are easy to read
        Assert.Contains("… this line 2 more times", Shown.Text(new ExceptionView(new Traced("x", Again(3, "Shop.Tree.Walk()")))));
    }

    [Fact]
    public void Repeated_lines_of_NET_are_counted()
    {
        string round = Again(5, "Shop.Tree.Walk()", "System.Collections.Generic.List`1.ForEach(Action`1 action)");
        Assert.Contains("Tree.Walk()\n  … this line and 1 of .NET 4 more times", Shown.Text(new ExceptionView(new Traced("x", round))));
        string hidden = Lines("Shop.A.B()") + "\n" + Again(500, "System.Text.Json.Read()", "System.Text.Json.Next()") + "\n" + Lines("Shop.A.C()");
        Assert.Contains("A.B()\n  … 1,000 more\n  A.C()", Shown.Text(new ExceptionView(new Traced("x", hidden))));
    }

    [Fact]
    public void A_long_way_shows_its_start_and_its_end()
    {
        string trace = Lines([.. Enumerable.Range(1, 300).Select(i => $"Shop.Step{i}.Go()")]);
        string shown = Shown.Text(new ExceptionView(new Traced("x", trace)));
        Assert.Contains("Step30.Go()\n  … 260 more\n  Step291.Go()", shown);
        Assert.EndsWith("Step300.Go()", shown);
        Assert.Contains("Step200.Go()", Shown.Text(new ExceptionView(new Traced("x", trace)).Full()));
    }

    [Fact]
    public void A_very_deep_recursion_is_fast()
    {
        string trace = Again(100_000, "Shop.Tree.Walk(Node node) in /nowhere/Tree.cs:line 5", "Shop.Tree.Visit(Node node) in /nowhere/Tree.cs:line 9");
        Speed.AssertFast(300, () => Assert.Contains("99,999 more times", Shown.Text(new ExceptionView(new Traced("x", trace)))));
    }

    [Fact]
    public void Hide_folds_your_own_choice()
    {
        var error = new Traced("x", Lines("Shop.Cart.Pay()", "Dapper.SqlMapper.Query()", "Dapper.Reader`1.Read()", "DapperTools.Open()", "Shop.Program.Main()"));
        Shown.Is("""
            ✗ x
              Traced

              Cart.Pay()
              … 2 more
              DapperTools.Open()
              Program.Main()
            """, new ExceptionView(error).Hide("Dapper."));
        Assert.DoesNotContain("Reader", Shown.Text(new ExceptionView(error).Hide("Dapper.Reader")));
        Assert.Contains("SqlMapper", Shown.Text(new ExceptionView(error).Hide("Dapper.Reader")));
        Assert.Contains("┊ … 2 hidden", Shown.Text(new ExceptionView(error).Hide("Dapper").Style(ExceptionStyles.Steps)));
        Assert.Contains("SqlMapper", Shown.Text(new ExceptionView(error).Hide("Dapper").Full()));
    }

    [Fact]
    public void Lines_that_nobody_wrote_are_left_out()
    {
        var error = new Traced("x", Lines("Program.<>c.<<Main>$>b__0_0()", "Consolette.UI.Progress(String label)", "Consolette.CommandRunner.RunAsync()", "Program.<Main>$(String[] args)", "Program.<Main>(String[] args)"));
        Shown.Is("""
            ✗ x
              Traced

              Program.Main lambda()
              … 1 more
              Program.Main(string[] args)
            """, new ExceptionView(error));
    }

    [Fact]
    public void Every_error_of_many_is_a_branch() => Shown.Is("""
        ✗ One or more errors occurred.
          AggregateException
          │
          ├─ ✗ a
          │    TimeoutException
          │
          ╰─ ✗ b
               IOException
        """, new ExceptionView(new AggregateException(new TimeoutException("a"), new IOException("b"))));

    [Fact]
    public void A_real_error_shows_the_place_where_it_happened()
    {
        Exception? caught = null;
        try
        {
            throw new InvalidOperationException("now");
        }
        catch (InvalidOperationException error)
        {
            caught = error;
        }

        string shown = Shown.Text(new ExceptionView(caught!), 160);
        Assert.Contains("ExceptionViewTests.A_real_error_shows_the_place_where_it_happened()", shown);
    }

    [Fact]
    public void Code_shows_the_lines_of_the_file_when_it_is_there()
    {
        string file = Path.Combine(Path.GetTempPath(), $"consolette-{Guid.NewGuid():N}.cs");
        File.WriteAllText(file, "one();\ntwo();\nthree();\nfour();\nfive();");
        try
        {
            var error = new Traced("x", $"   at Shop.A.B() in {file}:line 3");
            string shown = Shown.Text(new ExceptionView(error).Code(1), 120);
            Assert.Contains("  2 │ two();\n  ▌ 3 │ three();\n    4 │ four();", shown);
            Assert.DoesNotContain("one()", shown);
        }
        finally
        {
            File.Delete(file);
        }

        Assert.DoesNotContain("│", Shown.Text(new ExceptionView(new Traced("x", "   at Shop.A.B() in /nowhere/x.cs:line 3")).Code()));
    }

    [Fact]
    public void A_file_can_be_opened_with_a_click()
    {
        if (OperatingSystem.IsWindows()) return;
        Assert.Contains("file:///nowhere/shop/src/Cart.cs", new ExceptionView(Error).ToAnsi(100));
    }

    [Fact]
    public void UI_Error_takes_a_text_or_an_error()
    {
        Assert.Contains("It did not work.", UI.Capture(() => UI.Error(Error)));
        Assert.Contains("Only a text", UI.Capture(() => UI.Error("Only a text")));
    }

    [Fact]
    public void Every_look_is_different() => Shown.Presets<ExceptionStyle>(typeof(ExceptionStyles), style => new ExceptionView(Error).Style(style));
}
