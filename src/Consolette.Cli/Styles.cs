using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Consolette.Cli;

/// <summary>The ready-made looks of the library by name, for <c>--style</c>.</summary>
internal static class Styles
{
    /// <summary>Every look of a kind: <c>Of&lt;TableStyle&gt;(typeof(TableStyles))</c>.</summary>
    public static IEnumerable<KeyValuePair<string, TStyle?>> Of<TStyle>([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] Type presets)
        where TStyle : class =>
        presets.GetProperties(BindingFlags.Public | BindingFlags.Static).Where(p => p.PropertyType == typeof(TStyle))
            .Select(p => KeyValuePair.Create(p.Name, (TStyle?)p.GetValue(null)));
}
