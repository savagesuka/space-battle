using System.Text.Json;

namespace SpaceBattle.Server.Infrastructure.Persistence;

public class GameStateStore
{
    private const int CurrentVersion = 1;

    public void Save(string path, IEnumerable<GameSnapshot> games)
    {
        var document = new GameStateDocument
        {
            Version = CurrentVersion,
            Games = games.ToArray(),
        };

        File.WriteAllText(path, JsonSerializer.Serialize(document));
    }

    public IReadOnlyList<GameSnapshot> Load(string path)
    {
        if (!File.Exists(path))
        {
            return Array.Empty<GameSnapshot>();
        }

        var json = File.ReadAllText(path);
        var root = JsonSerializer.Deserialize<JsonElement>(json);

        return root.ValueKind switch
        {
            JsonValueKind.Array => MigrateFromUnversioned(root),
            JsonValueKind.Object => ParseVersioned(root),
            JsonValueKind.Null => new List<GameSnapshot>(),
            _ => throw new InvalidOperationException($"Unknown game state format: unexpected {root.ValueKind} root."),
        };
    }

    private static List<GameSnapshot> MigrateFromUnversioned(JsonElement root)
    {
        return JsonSerializer.Deserialize<List<GameSnapshot>>(root.GetRawText())!;
    }

    private static List<GameSnapshot> ParseVersioned(JsonElement root)
    {
        if (!root.TryGetProperty("Version", out var versionElement))
        {
            throw new InvalidOperationException("Unknown game state format: 'Version' property is missing.");
        }

        var version = versionElement.GetInt32();

        if (version != CurrentVersion)
        {
            throw new InvalidOperationException(
                $"Game state version {version} is not supported: this build supports version {CurrentVersion}.");
        }

        root.TryGetProperty("Games", out var gamesElement);

        if (gamesElement.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException(
                "Unknown game state format: 'Games' must be an array of game snapshots.");
        }

        return JsonSerializer.Deserialize<List<GameSnapshot>>(gamesElement.GetRawText())!;
    }

    private sealed class GameStateDocument
    {
        public int Version { get; set; }

        public GameSnapshot[] Games { get; set; } = Array.Empty<GameSnapshot>();
    }
}
