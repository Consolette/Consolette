using System.Reflection;

namespace Consolette;

/// <summary>Basic information about the Consolette library.</summary>
public static class LibraryInfo
{
    /// <summary>The library version, for example "1.2.0". It is the one of the package.</summary>
    public static string Version => typeof(LibraryInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

    /// <summary>The library name.</summary>
    public static string Name => "Consolette";
}
