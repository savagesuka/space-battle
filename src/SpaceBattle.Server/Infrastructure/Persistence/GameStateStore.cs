using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpaceBattle.Server.Infrastructure.Persistence;

public class GameStateStore
{
    private const int CurrentVersion = 3;

    private static readonly JsonSerializerOptions SaveOptions = new()
    {
        Converters = { new UndefinedSafeJsonElementConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public void Save(string path, IEnumerable<GameSnapshot> games)
    {
        var document = new GameStateDocument
        {
            Version = CurrentVersion,
            Games = games.ToArray(),
        };

        File.WriteAllText(path, JsonSerializer.Serialize(document, SaveOptions));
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
        return JsonSerializer.Deserialize<List<GameSnapshot>>(root.GetRawText(), SaveOptions)!;
    }

    private static List<GameSnapshot> ParseVersioned(JsonElement root)
    {
        if (!root.TryGetProperty("Version", out var versionElement))
        {
            throw new InvalidOperationException("Unknown game state format: 'Version' property is missing.");
        }

        var version = versionElement.GetInt32();

        if (version is not (1 or 2 or 3))
        {
            throw new InvalidOperationException(
                $"Game state version {version} is not supported: this build supports versions 1, 2 and 3.");
        }

        root.TryGetProperty("Games", out var gamesElement);

        if (gamesElement.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException(
                "Unknown game state format: 'Games' must be an array of game snapshots.");
        }

        return JsonSerializer.Deserialize<List<GameSnapshot>>(gamesElement.GetRawText(), SaveOptions)!;
    }

    private sealed class GameStateDocument
    {
        public int Version { get; set; }

        public GameSnapshot[] Games { get; set; } = Array.Empty<GameSnapshot>();
    }

    private sealed class UndefinedSafeJsonElementConverter : JsonConverter<JsonElement>
    {
        public override JsonElement Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            return JsonSerializer.Deserialize<JsonElement>(ref reader);
        }

        public override void Write(Utf8JsonWriter writer, JsonElement value, JsonSerializerOptions options)
        {
            if (value.ValueKind == JsonValueKind.Undefined)
            {
                writer.WriteNullValue();
            }
            else
            {
                value.WriteTo(writer);
            }
        }
    }
}
