using System.Text.Json;
using System.Text.Json.Serialization;

namespace BlackOrbital.Core;

public sealed record UsageEntry(double Weight, DateTimeOffset UpdatedAt);

/// <summary>Mémorise la fréquence d'usage. Le poids est divisé par deux toutes les deux semaines.</summary>
public sealed class UsageTracker(TimeProvider clock)
{
    private static readonly TimeSpan HalfLife = TimeSpan.FromDays(14);
    private const double Forgotten = 0.05; // un seul lancement, vieux de deux mois
    private readonly Dictionary<string, UsageEntry> _entries = new(StringComparer.Ordinal);

    /// <summary>Vrai tant que rien n'a été lancé.</summary>
    public bool IsEmpty => _entries.Count == 0;

    public void Record(string id) => _entries[id] = new UsageEntry(WeightOf(id) + 1, clock.GetUtcNow());

    public double WeightOf(string id)
    {
        if (!_entries.TryGetValue(id, out var entry)) return 0;
        var age = clock.GetUtcNow() - entry.UpdatedAt;
        return age <= TimeSpan.Zero ? entry.Weight : entry.Weight * Math.Pow(0.5, age / HalfLife);
    }

    /// <summary>Taille de la planète, entre 0,29 (jamais utilisée) et 0,43 (très utilisée). Au-delà, deux voisines se toucheraient.</summary>
    public double PlanetSize(string id) => 0.29 + 0.14 * (1 - Math.Exp(-WeightOf(id) / 8));

    public string ToJson() => JsonSerializer.Serialize(_entries, UsageJson.Default.DictionaryStringUsageEntry);

    /// <summary>Un fichier absent ou abîmé donne un historique vide : le lanceur doit toujours s'ouvrir.</summary>
    public static UsageTracker FromJson(string? json, TimeProvider clock)
    {
        var tracker = new UsageTracker(clock);
        if (string.IsNullOrWhiteSpace(json)) return tracker;
        try
        {
            var saved = JsonSerializer.Deserialize(json, UsageJson.Default.DictionaryStringUsageEntry);
            foreach (var (id, entry) in saved ?? [])
            {
                if (entry is not null && double.IsFinite(entry.Weight) && entry.Weight > 0) tracker._entries[id] = entry;
            }
            // Un fichier ouvert une fois l'an dernier n'a pas à rester noté.
            foreach (var id in tracker._entries.Keys.Where(id => tracker.WeightOf(id) < Forgotten).ToList()) tracker._entries.Remove(id);
        }
        catch (JsonException)
        {
            tracker._entries.Clear();
        }
        return tracker;
    }
}

[JsonSerializable(typeof(Dictionary<string, UsageEntry>))]
internal sealed partial class UsageJson : JsonSerializerContext;
