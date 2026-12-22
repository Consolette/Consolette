namespace Consolette;

/// <summary>One line of a log.</summary>
internal sealed record LogEntry(
    DateTimeOffset Time, LogKind Kind, string Category, StyledLine Text, (string Name, object? Value)[] Values, Exception? Error)
{
    /// <summary>More values, that only a line for programs has.</summary>
    public (string Name, object? Value)[] Data { get; init; } = [];
}
