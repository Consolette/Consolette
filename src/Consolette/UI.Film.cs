using Consolette.Rendering;

namespace Consolette;

// The output of a program while it moves.
public static partial class UI
{
    /// <summary>
    /// Runs a program or a part of it in a terminal in memory and films it: <c>UI.Film(() => UI.Progress("Copying", 40, Copy)).Save("demo.svg")</c>.
    /// The file plays by itself, for example in a README. Keys are typed in it like a person types them:
    /// <c>UI.Film(() => Program.Run(), keys => keys.Type("Ann").Enter())</c>. The work takes the time it takes, nothing is shown.
    /// </summary>
    public static Film Film(Action program, Action<UiKeys>? keys = null, int width = 80, int height = 24)
    {
        ArgumentNullException.ThrowIfNull(program);
        (FilmCamera camera, MemoryOutput output, UiKeys pressed) = Set(keys, width, height);
        using (FilmCamera.Watch(output)) RunIn(output, pressed, program);
        return Finished(camera, output, pressed);
    }

    /// <summary>Films a program with "await": <c>(await UI.Film(() => Program.RunAsync())).Save("demo.svg")</c>.</summary>
    public static async Task<Film> Film(Func<Task> program, Action<UiKeys>? keys = null, int width = 80, int height = 24)
    {
        ArgumentNullException.ThrowIfNull(program);
        (FilmCamera camera, MemoryOutput output, UiKeys pressed) = Set(keys, width, height);
        using (FilmCamera.Watch(output)) await RunIn(output, pressed, program).ConfigureAwait(false);
        return Finished(camera, output, pressed);
    }

    private static (FilmCamera Camera, MemoryOutput Output, UiKeys Keys) Set(Action<UiKeys>? keys, int width, int height)
    {
        var camera = new FilmCamera();
        var output = new MemoryOutput(width, height, interactive: true, camera);
        var pressed = new UiKeys(output, Redirected.Value);
        keys?.Invoke(pressed);
        return (camera, output, pressed);
    }

    private static Film Finished(FilmCamera camera, MemoryOutput output, UiKeys pressed)
    {
        pressed.End();
        return camera.Develop(output);
    }
}
