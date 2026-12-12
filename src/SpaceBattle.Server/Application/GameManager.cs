using System.Collections.Concurrent;
using SpaceBattle.Core;
using SpaceBattle.Game;

namespace SpaceBattle.Server.Application;

public class GameManager : IDisposable
{
    private readonly IocScope _rootScope;
    private readonly ConcurrentDictionary<string, Lazy<Game>> _games = new();

    public GameManager(IocScope rootScope)
    {
        _rootScope = rootScope;
    }

    public ICollection<Game> Games => _games.Values.Select(lazy => lazy.Value).ToList();

    public Game GetOrCreate(string id)
    {
        var lazy = _games.GetOrAdd(
            id,
            gameId => new Lazy<Game>(
                () => new Game(gameId, new GameItem(), _rootScope),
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
