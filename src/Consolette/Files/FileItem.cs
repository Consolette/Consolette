namespace Consolette;

/// <summary>
/// A file or a folder for a <see cref="FilePicker"/> that does not look at the disk:
/// <c>new FilePicker("Restore what?").From(new FileItem("photos/cat.png", 48_200), new FileItem("notes.txt"))</c>.
/// </summary>
/// <param name="Name">The name. In a list for <c>From</c> it is a whole path with "/", and a path that ends with "/" is a folder.</param>
/// <param name="Size">The size in bytes, when it is known.</param>
/// <param name="Changed">The time of the last change, when it is known.</param>
public sealed record FileItem(string Name, long? Size = null, DateTime? Changed = null)
{
    /// <summary>True for a folder.</summary>
    public bool IsFolder { get; init; }

    /// <summary>True for a file that is shown only with <c>ShowHidden()</c>, or when the user types a point first.</summary>
    public bool IsHidden { get; init; }

    /// <summary>The place a link leads to, or null.</summary>
    public string? LinkTo { get; init; }

    /// <summary>Why it cannot be opened or chosen, for example "no permission". It is shown but the cursor jumps over it.</summary>
    public string? Closed { get; init; }
}
