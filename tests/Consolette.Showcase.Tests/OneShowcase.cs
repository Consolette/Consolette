using Xunit;

namespace Consolette.Showcase.Tests;

/// <summary>
/// The tests that open the showcase as a user does. Its pages stay as the user left them, so two of these tests at the same time would change
/// the page of each other. Classes with this name run one after the other.
/// </summary>
[CollectionDefinition(Name)]
public sealed class OneShowcase
{
    public const string Name = "one showcase";
}
