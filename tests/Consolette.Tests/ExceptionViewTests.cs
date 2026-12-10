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
    public void Names_are_the_ones_of_the_source(string line, string expected) => Assert.Contains(expected, Shown.Text(new ExceptionView(new Traced("x", line)), 100));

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
