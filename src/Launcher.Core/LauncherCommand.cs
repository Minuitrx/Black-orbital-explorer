namespace BlackOrbital.Core;

/// <summary>Une commande, donc une planète. <paramref name="Key"/> est le raccourci tapé, comme « dev ».</summary>
public sealed record LauncherCommand(
    string Id,
    string Key,
    string Name,
    string Description = "",
    string Color = "#3D9BFF",
    string Glow = "#4A22E0");
