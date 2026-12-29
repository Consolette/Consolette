using System.Collections.Concurrent;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Consolette;

/// <summary>
/// How a value of an enum is called for people, everywhere the same: <c>[Display(Name = "…")]</c>, else <c>[Description("…")]</c>,
/// else its name as words. <c>UI.Values.For&lt;T&gt;().Show(…)</c> wins over all of them.
/// </summary>
internal static class EnumNames
{
    private static readonly ConcurrentDictionary<Enum, string> Known = new();

    public static string Of(Enum value) => Known.GetOrAdd(value, static one =>
        // Flags come as "Read, Write".
        string.Join(", ", Array.ConvertAll(one.ToString().Split(", "), name => Given(one.GetType(), name) ?? Words(name))));

    /// <summary><c>ExtraLarge</c> becomes <c>Extra large</c>, and short names such as <c>USB</c> stay.</summary>
    public static string Words(string name)
    {
        var text = new System.Text.StringBuilder(name.Length + 4);
        for (int i = 0; i < name.Length; i++)
        {
            bool isWord = i + 1 < name.Length && char.IsLower(name[i + 1]);
            bool starts = i > 0 && char.IsUpper(name[i]) && (char.IsLower(name[i - 1]) || isWord);
            if (starts && text[^1] != ' ') text.Append(' ');
            text.Append(starts && isWord ? char.ToLowerInvariant(name[i]) : name[i] == '_' ? ' ' : name[i]);
        }

        return text.ToString();
    }

    /// <summary>The name that the program has written above the value, or null.</summary>
    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Without the field, for example after trimming, the value has the words of its name.")]
    private static string? Given(Type type, string name)
    {
        if (!Features.Reflection) return null;
        if (type.GetField(name, BindingFlags.Public | BindingFlags.Static) is not { } field) return null;
        return field.GetCustomAttribute<DisplayAttribute>()?.GetName() ?? field.GetCustomAttribute<DescriptionAttribute>()?.Description;
    }
}
