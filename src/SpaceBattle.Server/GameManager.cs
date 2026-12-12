using System.Collections.Concurrent;
using SpaceBattle.Game;

namespace SpaceBattle.Server;

public class GameManager : IDisposable
{
    private readonly ConcurrentDictionary<string, Game> _games = new();

    public ICollection<Game> Games => _games.Values;

    public Game GetOrCreate(string id)
    {
        return _games.GetOrAdd(id, static gameId => new Game(gameId, new GameItem()));
    }

    public void Dispose()
    {
        foreach (var game in _games.Values)
        {
            game.Dispose();
        }

        _games.Clear();
    }
}
