using System.Runtime.CompilerServices;

namespace Consolette;

// The questions. Every method asks at once and returns the answer. "new TextBox(...)", "new Select<T>(...)" and the
// others have more settings and are asked with Ask().
public static partial class UI
{
    /// <summary>What is the same for all questions: where the answers come from and how the questions look.</summary>
    public static PromptSettings Prompts => Visitor.Now is { } person ? person.PromptsOf(AllPrompts) : AllPrompts;

    private static readonly PromptSettings AllPrompts = new();

    /// <summary>
    /// How values of your own types are shown and read, everywhere: <c>UI.Values.For&lt;Money&gt;().Show(m => …).Read(text => …)</c>.
    /// It also changes known types: <c>UI.Values.For&lt;DateOnly&gt;().Show(d => d.ToString("dd.MM.yyyy"))</c>.
    /// </summary>
    public static ValueKinds Values { get; } = new();

    /// <summary>
    /// Asks for a text and returns it: <c>string name = UI.Ask("Name");</c>. Without a default the answer can be empty.
    /// Esc and Ctrl+C throw <see cref="OperationCanceledException"/>. Throws <see cref="InvalidOperationException"/>
    /// when nobody can answer: the input is a pipe without more lines and there is no default.
    /// </summary>
    [OverloadResolutionPriority(1)] // a text with a default is still a plain text question
    public static string Ask(StyledLine question, string? defaultValue = null, StyledLine? placeholder = null, Func<string, string?>? validate = null,
        CancellationToken cancellationToken = default) => Question(question, defaultValue, placeholder, validate).Ask(cancellationToken);

    /// <summary>Asks for a text without blocking the thread.</summary>
    [OverloadResolutionPriority(1)]
    public static Task<string> AskAsync(StyledLine question, string? defaultValue = null, StyledLine? placeholder = null, Func<string, string?>? validate = null,
        CancellationToken cancellationToken = default) => Question(question, defaultValue, placeholder, validate).AskAsync(cancellationToken);

    /// <summary>
    /// Asks for a number, a date, a time, a GUID or any other type that can be read from a text:
    /// <c>int port = UI.Ask&lt;int&gt;("Port");</c>. A text that does not fit gets a friendly message. The check returns a message or null:
    /// <c>UI.Ask&lt;int&gt;("Port", validate: p => p > 0 ? null : "The port must be more than 0")</c>.
    /// </summary>
    public static T Ask<T>(StyledLine question, Func<T, string?>? validate = null, CancellationToken cancellationToken = default) where T : IParsable<T> =>
        Checked(new TextBox<T>(question), validate).Ask(cancellationToken);

    /// <summary>Asks for a value: <c>UI.Ask("Port", 8080)</c>. Enter takes the default.</summary>
    public static T Ask<T>(StyledLine question, T defaultValue, Func<T, string?>? validate = null, CancellationToken cancellationToken = default)
        where T : IParsable<T> => Checked(new TextBox<T>(question).Default(defaultValue), validate).Ask(cancellationToken);

    /// <summary>Asks for a value without blocking the thread.</summary>
    public static Task<T> AskAsync<T>(StyledLine question, Func<T, string?>? validate = null, CancellationToken cancellationToken = default) where T : IParsable<T> =>
        Checked(new TextBox<T>(question), validate).AskAsync(cancellationToken);

    /// <summary>Asks for a value without blocking the thread. Enter takes the default.</summary>
    public static Task<T> AskAsync<T>(StyledLine question, T defaultValue, Func<T, string?>? validate = null, CancellationToken cancellationToken = default)
        where T : IParsable<T> => Checked(new TextBox<T>(question).Default(defaultValue), validate).AskAsync(cancellationToken);

    /// <summary>
    /// Asks for a value of your own type. An enum, or a type with <c>UI.Values.For&lt;T&gt;().OneOf(…)</c>, becomes a list; any
    /// other type is read with <paramref name="read"/> or with <c>UI.Values.For&lt;T&gt;().Read(…)</c>.
    /// </summary>
    [OverloadResolutionPriority(-1)] // types that can read themselves use the methods above
    public static T Ask<T>(StyledLine question, Func<string, T>? read = null, Func<T, StyledLine>? show = null, CancellationToken cancellationToken = default) =>
        read is null && List<T>(question, show) is { } list ? list.Ask(cancellationToken) : Own(question, read, show).Ask(cancellationToken);

    /// <summary>Asks for a value of your own type. Enter takes the default.</summary>
    [OverloadResolutionPriority(-1)]
    public static T Ask<T>(StyledLine question, T defaultValue, Func<string, T>? read = null, Func<T, StyledLine>? show = null,
        CancellationToken cancellationToken = default) =>
        read is null && List(question, show) is { } list
            ? list.StartAt(defaultValue).Ask(cancellationToken)
            : Own(question, read, show).Default(defaultValue).Ask(cancellationToken);

    /// <summary>Asks for a value of your own type without blocking the thread.</summary>
    [OverloadResolutionPriority(-1)]
    public static Task<T> AskAsync<T>(StyledLine question, Func<string, T>? read = null, Func<T, StyledLine>? show = null, CancellationToken cancellationToken = default) =>
        read is null && List<T>(question, show) is { } list ? list.AskAsync(cancellationToken) : Own(question, read, show).AskAsync(cancellationToken);

    /// <summary>Asks for a value of your own type without blocking the thread. Enter takes the default.</summary>
    [OverloadResolutionPriority(-1)]
    public static Task<T> AskAsync<T>(StyledLine question, T defaultValue, Func<string, T>? read = null, Func<T, StyledLine>? show = null,
        CancellationToken cancellationToken = default) =>
        read is null && List(question, show) is { } list
            ? list.StartAt(defaultValue).AskAsync(cancellationToken)
            : Own(question, read, show).Default(defaultValue).AskAsync(cancellationToken);

    /// <summary>A list, when all values of the type are known.</summary>
    private static Select<T>? List<T>(StyledLine question, Func<T, StyledLine>? show)
    {
        if (Answers.AllOf<T>() is not { Length: > 0 }) return null;
        var list = new Select<T>(question); // it finds the values itself
        return show is null ? list : list.Show(show);
    }

    private static ValueBox<T> Own<T>(StyledLine question, Func<string, T>? read, Func<T, StyledLine>? show)
    {
        var box = new ValueBox<T>(question);
        if (read is not null) box.Read(read);
        if (show is not null) box.Show(show);
        return box;
    }

    /// <summary>Asks for a password. It is never shown.</summary>
    public static string AskPassword(StyledLine? question = null, Func<string, string?>? validate = null, CancellationToken cancellationToken = default) =>
        Checked(new PasswordBox(question ?? Said("Password")), validate).Ask(cancellationToken);

    /// <summary>Asks for a password without blocking the thread.</summary>
    public static Task<string> AskPasswordAsync(StyledLine? question = null, Func<string, string?>? validate = null, CancellationToken cancellationToken = default) =>
        Checked(new PasswordBox(question ?? Said("Password")), validate).AskAsync(cancellationToken);

    /// <summary>Lets the user choose one item: <c>UI.Select("Server", servers, x => x.Name)</c>. Typing filters the list.</summary>
    public static T Select<T>(StyledLine question, IEnumerable<T> items, Func<T, StyledLine>? name = null, CancellationToken cancellationToken = default) =>
        Filled(new Select<T>(question), items, name).Ask(cancellationToken);

    /// <summary>Lets the user choose one of the values of an enum: <c>var level = UI.Select&lt;LogLevel&gt;("Level");</c>.</summary>
    public static TEnum Select<TEnum>(StyledLine question, CancellationToken cancellationToken = default) where TEnum : struct, Enum =>
        new Select<TEnum>(question).Ask(cancellationToken);

    /// <summary>Lets the user choose one item without blocking the thread.</summary>
    public static Task<T> SelectAsync<T>(StyledLine question, IEnumerable<T> items, Func<T, StyledLine>? name = null, CancellationToken cancellationToken = default) =>
        Filled(new Select<T>(question), items, name).AskAsync(cancellationToken);

    /// <summary>Lets the user choose some items with Space: <c>UI.SelectMany("Toppings", ["ham", "corn"])</c>.</summary>
    public static IReadOnlyList<T> SelectMany<T>(StyledLine question, IEnumerable<T> items, Func<T, StyledLine>? name = null, CancellationToken cancellationToken = default) =>
        Filled(new MultiSelect<T>(question), items, name).Ask(cancellationToken);

    /// <summary>Lets the user choose some items without blocking the thread.</summary>
    public static Task<IReadOnlyList<T>> SelectManyAsync<T>(StyledLine question, IEnumerable<T> items, Func<T, StyledLine>? name = null,
        CancellationToken cancellationToken = default) => Filled(new MultiSelect<T>(question), items, name).AskAsync(cancellationToken);

    /// <summary>Lets the user find one of many items: <c>UI.Search("City", cities, x => x.Name)</c>.</summary>
    public static T Search<T>(StyledLine question, IEnumerable<T> items, Func<T, StyledLine>? name = null, CancellationToken cancellationToken = default) =>
        Filled(new SearchBox<T>(question), items, name).Ask(cancellationToken);

    /// <summary>Lets the user find one of many items without blocking the thread.</summary>
    public static Task<T> SearchAsync<T>(StyledLine question, IEnumerable<T> items, Func<T, StyledLine>? name = null, CancellationToken cancellationToken = default) =>
        Filled(new SearchBox<T>(question), items, name).AskAsync(cancellationToken);

    /// <summary>
    /// Asks a yes/no question: <c>if (UI.Confirm("Deploy now?")) ...</c>. Enter takes the default, or no when there is none.
    /// </summary>
    public static bool Confirm(StyledLine question, bool? defaultToYes = null, CancellationToken cancellationToken = default) =>
        YesNo(question, defaultToYes).Ask(cancellationToken);

    /// <summary>Asks a yes/no question without blocking the thread.</summary>
    public static Task<bool> ConfirmAsync(StyledLine question, bool? defaultToYes = null, CancellationToken cancellationToken = default) =>
        YesNo(question, defaultToYes).AskAsync(cancellationToken);

    private static TextBox Question(StyledLine question, string? defaultValue, StyledLine? placeholder, Func<string, string?>? validate)
    {
        TextBox box = new TextBox(question).Placeholder(placeholder ?? string.Empty);
        if (defaultValue is not null) box.Default(defaultValue);
        return Checked(box, validate);
    }

    private static Confirm YesNo(StyledLine question, bool? defaultToYes) =>
        defaultToYes is { } yes ? new Confirm(question).Default(yes) : new Confirm(question);

    private static TPrompt Checked<TPrompt, T>(Prompt<TPrompt, T> prompt, Func<T, string?>? validate) where TPrompt : Prompt<TPrompt, T> =>
        validate is null ? (TPrompt)prompt : prompt.Validate(validate);

    private static TList Filled<TList, T, TResult>(ListPrompt<TList, T, TResult> list, IEnumerable<T> items, Func<T, StyledLine>? name)
        where TList : ListPrompt<TList, T, TResult> => name is null ? list.Items(items) : list.Items(items, name);
}
