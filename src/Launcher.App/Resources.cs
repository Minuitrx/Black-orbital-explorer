namespace BlackOrbital.App;

/// <summary>Fichiers intégrés à l'exécutable : polices et shaders. Lus sur place, sans copie.</summary>
internal static unsafe class Resources
{
    public static ReadOnlySpan<byte> Get(string name)
    {
        var stream = typeof(Resources).Assembly.GetManifestResourceStream(name) as UnmanagedMemoryStream
            ?? throw new InvalidOperationException($"Ressource absente de l'exécutable : {name}");
        return new(stream.PositionPointer, (int)stream.Length);
    }
}
