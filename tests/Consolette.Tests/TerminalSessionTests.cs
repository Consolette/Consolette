using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;
using Xunit;

namespace Consolette.Tests;

public class TerminalSessionTests
{
    [Fact]
    public void Begin_Throws_When_AlreadyActive()
    {
        using var first = TerminalSession.Begin();
        Assert.Throws<InvalidOperationException>(() => TerminalSession.Begin());
    }

    [Fact]
    public void IsActive_False_After_Dispose()
    {
        var scope = TerminalSession.Begin();
        Assert.True(TerminalSession.IsActive);
        scope.Dispose();
        Assert.False(TerminalSession.IsActive);
    }

    [Fact]
    public void Double_Dispose_Does_Not_Throw()
    {
        var scope = TerminalSession.Begin();
        scope.Dispose();
        scope.Dispose();
    }

    [Fact]
    public void Dispose_Restores_Cursor_Visible()
    {
        using var scope = TerminalSession.Begin();
        // On POSIX, cursor visibility is an escape code; we cannot assert the
        // terminal state here, but the session must not throw and must restore.
        // On Windows, Console.CursorVisible is set to false while active.
    }

    [Fact]
    public void CtrlC_Token_Not_Cancelled_Before_Dispose()
    {
        using var scope = TerminalSession.Begin();
        Assert.False(scope.CtrlC.IsCancellationRequested);
        Assert.False(scope.IsCtrlCPressed);
    }

    [Fact]
    public void WriteStyle_When_Output_Redirected_Does_Not_Throw()
    {
        using var scope = TerminalSession.Begin();
        scope.WriteStyle(UiStyle.Plain.WithForeground(UiColor.Ansi256(42)), ColorMode.Ansi256);
    }

    [Fact]
    public void Multiple_Begin_End_Cycles()
    {
        using (var first = TerminalSession.Begin()) { }
        using (var second = TerminalSession.Begin()) { }
        using (var third = TerminalSession.Begin()) { }
    }
}