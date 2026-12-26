// Every text of the library that a person reads goes through Said("…"). So it can be written without the name of the class.
global using static Consolette.Wording;

using System.Runtime.CompilerServices;

namespace Consolette;

/// <summary>
/// Says the texts of the library in the language of <see cref="UI.Language"/>. The English text is the key:
/// <c>Said("move")</c> and <c>Said($"Please type {least} or more")</c>. A text without a translation stays English.
/// </summary>
internal static class Wording
{
    /// <summary>A fixed text.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static string Said(string text) => Phrases.Now is { } words ? words.Find(text) ?? text : text;

    /// <summary>A text with values. In English it is written directly, else {0}, {1} … stand for the values in the key.</summary>
    public static string Said(SaidText text) => text.ToText();

    /// <summary>
    /// The names of keys and what they do. This is the one place where they get their language, so a list of keys is written
    /// in plain English: <c>("Enter", "choose")</c>.
    /// </summary>
    public static (string Key, string Text)[] SaidKeys((string Key, string Text)[] keys)
    {
        if (Phrases.Now is not { } words) return keys;
        var said = new (string, string)[keys.Length];
        for (int i = 0; i < keys.Length; i++) said[i] = (words.KeyName(keys[i].Key), words.Find(keys[i].Text) ?? keys[i].Text);
        return said;
    }
}
