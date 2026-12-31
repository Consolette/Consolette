namespace Consolette;

public static partial class UI
{
    /// <summary>
    /// Writes lines with a time and a level: <c>UI.Log.Info("Server started", ("port", 5000))</c>. The look and the
    /// lowest level that is set here are for the whole program.
    /// </summary>
    public static UiLog Log => Visitor.Now is { } person ? person.LogOf(AllLog) : AllLog;

    private static readonly UiLog AllLog = new();
}
