using System.Reflection;

namespace BlackOrbital.App;

/// <summary>Version de cet exécutable, avec le début du commit dont il vient.</summary>
internal static class AppVersion
{
    private const int ShortCommit = 7;

    public static string Label { get; } = Read();

    private static string Read()
    {
        var full = typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "inconnue";
        var parts = full.Split('+', 2);
        return parts.Length == 2 && parts[1].Length >= ShortCommit ? $"{parts[0]} ({parts[1][..ShortCommit]})" : parts[0];
    }
}
