namespace Consolette;

/// <summary>The named values around a message and in it.</summary>
internal sealed class ScopeValues
{
    /// <summary>The name under which .NET keeps the text with its holes.</summary>
    public const string Template = "{OriginalFormat}";

    // The web server of .NET opens these scopes around every line. They say something to a program that collects the logs of many
    // servers, but on a screen they would be longer than the text.
    private static readonly string[] Technical = ["SpanId", "TraceId", "ParentId", "ConnectionId", "RequestId", "RequestPath", "TransportConnectionId"];

    /// <summary>What everybody sees.</summary>
    public List<(string Name, object? Value)> Values { get; } = [];

    /// <summary>What only programs see.</summary>
    public List<(string Name, object? Value)> Data { get; } = [];

    /// <summary>Adds the values of a scope. One that is only a text comes as "scope".</summary>
    public void Add(object? scope)
    {
        if (scope is IEnumerable<KeyValuePair<string, object?>> named)
        {
            foreach ((string name, object? value) in named)
            {
                if (name != Template) (Technical.AsSpan().Contains(name) ? Data : Values).Add((name, value));
            }
        }
        else if (scope?.ToString() is { Length: > 0 } text) Values.Add(("scope", text));
    }

    /// <summary>Adds the values of the message itself.</summary>
    public void AddMessage(IReadOnlyList<KeyValuePair<string, object?>> message)
    {
        foreach ((string name, object? value) in message)
        {
            if (name != Template) Data.Add((name, value));
        }
    }
}
