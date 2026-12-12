using System.Collections.Concurrent;
using SpaceBattle.Game;

namespace SpaceBattle.Server;

public class GameManager : IDisposable
{
    private readonly ConcurrentDictionary<string, Lazy<Game>> _games = new();

    public ICollection<Game> Games => _games.Values.Select(lazy => lazy.Value).ToList();

    public Game GetOrCreate(string id)
    {
        var lazy = _games.GetOrAdd(
            id,
            static gameId => new Lazy<Game>(
                () => new Game(gameId, new GameItem()),
                LazyThreadSafetyMode.ExecutionAndPublication));

        return lazy.Value;
    }

    public void Dispose()
    {
        foreach (var lazy in _games.Values)
        {
            lazy.Value.Dispose();
        }

        _games.Clear();
    }
}
