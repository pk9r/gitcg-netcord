using System.Reflection;
using System.Text.Json;
using GitcgEngine.Serialization;

namespace GitcgEngine.Cards;

public static class CardMetadataLoader
{
    public static RoleMetadataPack LoadEmbeddedRoles(string gameVersion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameVersion);
        var json = ReadEmbeddedJson(gameVersion, "roles.json");
        return JsonSerializer.Deserialize<RoleMetadataPack>(json, EngineJsonDefaults.Options)
            ?? throw new InvalidOperationException($"Failed to deserialize roles metadata for version '{gameVersion}'.");
    }

    public static ActionMetadataPack LoadEmbeddedActions(string gameVersion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameVersion);
        var json = ReadEmbeddedJson(gameVersion, "actions.json");
        return JsonSerializer.Deserialize<ActionMetadataPack>(json, EngineJsonDefaults.Options)
            ?? throw new InvalidOperationException($"Failed to deserialize actions metadata for version '{gameVersion}'.");
    }

    private static string ReadEmbeddedJson(string gameVersion, string fileName)
    {
        var assembly = typeof(CardMetadataLoader).Assembly;
        var suffix = $".Cards.Data.{gameVersion}.{fileName}";
        var resourceName = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            ?? throw new FileNotFoundException($"Embedded card metadata resource matching '*{suffix}' was not found.");

        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Unable to open embedded resource '{resourceName}'.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
