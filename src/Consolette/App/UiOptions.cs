namespace Consolette;

/// <summary>
/// Options that belong together and become one value: <c>c.Option("host", …, "localhost").Option("port", …, 80).As((host, port) => new Server(host, port))</c>.
/// Give it to <c>Group</c> of every command that needs them.
/// </summary>
public sealed class UiOptions<T>
{
    internal UiOptions(Func<CommandValues, T> make) => Make = make;

    internal Func<CommandValues, T> Make { get; }
}
