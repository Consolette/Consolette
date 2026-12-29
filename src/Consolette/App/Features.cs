using System.Diagnostics.CodeAnalysis;

namespace Consolette;

/// <summary>Parts that a program can leave out in its project file. The compiler then removes their code.</summary>
internal static class Features
{
    /// <summary>
    /// Reads <c>[Display]</c> and <c>[Description]</c> of enums, and dictionaries that are made in the program. Without it an enum has the
    /// words of its name, and a native program with a table is about 0.5 MB smaller.
    /// </summary>
    [FeatureSwitchDefinition("Consolette.Reflection")]
    public static bool Reflection => !AppContext.TryGetSwitch("Consolette.Reflection", out bool isOn) || isOn;
}
