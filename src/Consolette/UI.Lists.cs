using System.Runtime.CompilerServices;

namespace Consolette;

// More ways to ask with a list.
public static partial class UI
{
    /// <summary>Lets the user choose one item, and starts on one of them: <c>UI.Select("Branch", branches, "main")</c>. In a pipe an empty line takes it.</summary>
    [OverloadResolutionPriority(-1)]
    public static T Select<T>(StyledLine question, IEnumerable<T> items, T start, Func<T, StyledLine>? name = null, CancellationToken cancellationToken = default) =>
        Filled(new Select<T>(question), items, name).Default(start).Ask(cancellationToken);

    /// <summary>Lets the user choose one of the values of an enum, and starts on one of them: <c>UI.Select("Day", DayOfWeek.Friday)</c>.</summary>
    public static TEnum Select<TEnum>(StyledLine question, TEnum start) where TEnum : struct, Enum => new Select<TEnum>(question).Default(start).Ask();

    /// <summary>Lets the user choose some of the values of an enum: <c>var days = UI.SelectMany&lt;DayOfWeek&gt;("Days");</c>.</summary>
    public static IReadOnlyList<TEnum> SelectMany<TEnum>(StyledLine question) where TEnum : struct, Enum => new MultiSelect<TEnum>(question).Ask();

    /// <summary>
    /// Lets the user bring items into an order: <c>UI.Arrange("Most important first", ["speed", "looks", "size"])</c>. Space takes an item and the
    /// arrows move it. The answer has all items in their new order.
    /// </summary>
    public static IReadOnlyList<T> Arrange<T>(StyledLine question, IEnumerable<T> items, Func<T, StyledLine>? name = null, CancellationToken cancellationToken = default) =>
        Filled(new Arrange<T>(question), items, name).Ask(cancellationToken);

    /// <summary>Lets the user bring items into an order without blocking the thread.</summary>
    public static Task<IReadOnlyList<T>> ArrangeAsync<T>(StyledLine question, IEnumerable<T> items, Func<T, StyledLine>? name = null, CancellationToken cancellationToken = default) =>
        Filled(new Arrange<T>(question), items, name).AskAsync(cancellationToken);
}
