using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Consolette;

// Forms for your own classes and records.
public static partial class UI
{
    /// <summary>
    /// Asks for every property of a class or a record on one screen and returns the new object: <c>User user = UI.Fill&lt;User&gt;("New user");</c>.
    /// The type of a property chooses the question, its name is the label, and <c>[Required]</c>, <c>[Range]</c>, <c>[Display]</c> and
    /// the other checks of .NET are used, also <c>[Compare]</c> and <c>IValidatableObject</c>. The flags of an enum are chosen one by one.
    /// A list of texts, numbers or enum values is one line with commas between them: <c>red, dark blue</c>. A value that has a comma itself
    /// stands in quotes: <c>"Paris, France", Rome</c>.
    /// Not asked, and left as it is, is a property whose type nobody can type: an object, a list of objects, a dictionary, bytes. Neither is one
    /// that cannot be set or has <c>[Display(AutoGenerateField = false)]</c>. <c>UI.Values.For&lt;T&gt;().Read(…)</c> makes a type known.
    /// With <see cref="Form{T}"/> you choose the fields yourself.
    /// </summary>
    public static T Fill<[DynamicallyAccessedMembers(ObjectMaker<object>.Members)] T>(StyledLine title, CancellationToken cancellationToken = default)
        where T : notnull => new Form<T>(title).Ask(cancellationToken);

    /// <summary>
    /// Shows the values of an object in a form, so that they can be changed: <c>UI.Fill("Settings", settings)</c>. The same object is returned with
    /// the new values; a record, which never changes, comes back as a new one. After Esc nothing has changed.
    /// Lists of simple values have commas between them. A property that nobody can type, such as a list of objects, is not shown and stays as it is.
    /// </summary>
    public static T Fill<[DynamicallyAccessedMembers(ObjectMaker<object>.Members)] T>(StyledLine title, T item, CancellationToken cancellationToken = default)
        where T : notnull => new Form<T>(title, item).Ask(cancellationToken);

    /// <summary>Asks for every property of a class or a record without blocking the thread.</summary>
    public static Task<T> FillAsync<[DynamicallyAccessedMembers(ObjectMaker<object>.Members)] T>(StyledLine title, CancellationToken cancellationToken = default)
        where T : notnull => new Form<T>(title).AskAsync(cancellationToken);

    /// <summary>Shows the values of an object in a form without blocking the thread.</summary>
    public static Task<T> FillAsync<[DynamicallyAccessedMembers(ObjectMaker<object>.Members)] T>(StyledLine title, T item, CancellationToken cancellationToken = default)
        where T : notnull => new Form<T>(title, item).AskAsync(cancellationToken);

    /// <summary>
    /// Asks before something that cannot be undone: <c>if (UI.Confirm("Delete the database?", mustType: "prod")) …</c>. Only the typed text
    /// says yes, Enter alone says no.
    /// </summary>
    [OverloadResolutionPriority(-1)] // null still means "no default"
    public static bool Confirm(StyledLine question, string mustType, CancellationToken cancellationToken = default) =>
        new Confirm(question).MustType(mustType).Ask(cancellationToken);

    /// <summary>Asks before something that cannot be undone, without blocking the thread. Only the typed text says yes.</summary>
    [OverloadResolutionPriority(-1)]
    public static Task<bool> ConfirmAsync(StyledLine question, string mustType, CancellationToken cancellationToken = default) =>
        new Confirm(question).MustType(mustType).AskAsync(cancellationToken);

    /// <summary>
    /// Waits for any key: <c>UI.WaitForKey();</c>. Returns true when one was pressed. In a pipe, in a scheduled job and on a build server nobody
    /// can press one, so the program goes on at once and the answer is false.
    /// </summary>
    public static bool WaitForKey(StyledLine? text = null, CancellationToken cancellationToken = default) => WaitForKey(text ?? AnyKey, null, cancellationToken);

    /// <summary>
    /// Waits for any key, but not longer than this time: <c>if (UI.WaitForKey("Restarting, a key stops it", TimeSpan.FromSeconds(10))) return;</c>.
    /// A bar shows the time that is left. Returns true when a key was pressed, false when the time is over.
    /// </summary>
    public static bool WaitForKey(StyledLine text, TimeSpan time, CancellationToken cancellationToken = default) => WaitForKey(text, (TimeSpan?)time, cancellationToken);

    /// <summary>Waits for any key without blocking the thread.</summary>
    public static Task<bool> WaitForKeyAsync(StyledLine? text = null, CancellationToken cancellationToken = default) =>
        Task.Run(() => WaitForKey(text ?? AnyKey, null, cancellationToken), cancellationToken);

    /// <summary>Waits for any key, but not longer than this time, without blocking the thread.</summary>
    public static Task<bool> WaitForKeyAsync(StyledLine text, TimeSpan time, CancellationToken cancellationToken = default) =>
        Task.Run(() => WaitForKey(text, (TimeSpan?)time, cancellationToken), cancellationToken);

    private static string AnyKey => Said("Press any key to go on");

    private static bool WaitForKey(StyledLine text, TimeSpan? time, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(text);
        cancellationToken.ThrowIfCancellationRequested();
        if (time <= TimeSpan.Zero || !KeyWait.IsPossible) return false;
        var wait = new KeyWait(text, time);
        return KeyWait.NeedsPlainLine ? wait.WaitInWords(cancellationToken) : wait.Ask(cancellationToken);
    }
}
