using System.Text.Json;

namespace SpaceBattle.Server.Infrastructure.Persistence;

public class GameStateStore
{
    public void Save(string path, IEnumerable<GameSnapshot> games)
    {
        var json = JsonSerializer.Serialize(games.ToArray());
        File.WriteAllText(path, json);
    }

    public IReadOnlyList<GameSnapshot> Load(string path)
    {
        if (!File.Exists(path))
        {
            return Array.Empty<GameSnapshot>();
        }

        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<List<GameSnapshot>>(json) ?? new List<GameSnapshot>();
    }
}
