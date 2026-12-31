using Consolette.Rendering;

namespace Consolette;

public static partial class UI
{
    /// <summary>
    /// True while a command runs with <c>--json</c>, for a program that has more to say to other programs than to a person:
    /// <c>if (UI.WantsJson) UI.Json(order);</c>
    /// </summary>
    public static bool WantsJson => Streams.Value.Data is not null;

    /// <summary>Runs a command whose data is wanted as JSON.</summary>
    internal static Task WithData(UiOutput errors, Func<Task> work)
    {
        errors = Reached(errors)!;
        // A program that writes everything to the error stream wants its data in a pipe too. Over a connection both streams are the same terminal.
        var output = new DataOutput(ReferenceEquals(Output, errors) && errors is not RemoteTerminal ? Reached(UiOutput.Console)! : Output, errors);
        return Started(() => (Redirected.Value, Streams.Value) = (output, Streams.Value with { Data = output }), work, static () => { });
    }
}
