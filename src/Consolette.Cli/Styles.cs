using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Consolette.Cli;

/// <summary>The ready-made looks of the library by name, for <c>--style</c>.</summary>
internal static class Styles
{
    public static Option Option<TStyle>([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] Type presets) =>
        new("style", "How it looks", "NAME", 's', () => Names<TStyle>(presets));

    public static IEnumerable<string> Names<TStyle>([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] Type presets) =>
        presets.GetProperties(BindingFlags.Public | BindingFlags.Static).Where(p => p.PropertyType == typeof(TStyle)).Select(p => p.Name);

    /// <summary>The look that <c>--style</c> names, or null.</summary>
    public static TStyle? Style<TStyle>(this Arguments args, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] Type presets)
        where TStyle : class =>
        args.Get("style") is { } name ? (TStyle?)presets.GetProperty(name, BindingFlags.Public | BindingFlags.Static)?.GetValue(null) : null;
}
