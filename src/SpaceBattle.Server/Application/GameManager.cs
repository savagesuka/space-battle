using System.Collections.Concurrent;
using SpaceBattle.Core;
using SpaceBattle.Game;

namespace SpaceBattle.Server.Application;

public class GameManager : IDisposable
{
    private readonly IocScope _rootScope;
    private readonly ConcurrentDictionary<string, Lazy<Game>> _games = new();
    private readonly object _sync = new();
    private bool _disposed;

    public GameManager(IocScope rootScope)
    {
        _rootScope = rootScope;
    }

    public ICollection<Game> Games
    {
        get
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return Array.Empty<Game>();
                }

                return _games.Values.Select(lazy => lazy.Value).ToList();
            }
        }
    }

    public Game GetOrCreate(string id)
    {
        lock (_sync)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(GameManager));
            }

            var lazy = _games.GetOrAdd(
                id,
                gameId => new Lazy<Game>(
                    () => new Game(gameId, new GameItem(), _rootScope),
                    LazyThreadSafetyMode.ExecutionAndPublication));

            return lazy.Value;
        }
    }

    public IReadOnlyList<Game> CloseForShutdown()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return Array.Empty<Game>();
            }

            _disposed = true;
            var games = _games.Values.Select(lazy => lazy.Value).ToList();
            _games.Clear();
            return games;
        }
    }

    public bool StopGame(string id)
    {
        Game game;

        lock (_sync)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(GameManager));
            }

            if (!_games.TryGetValue(id, out var lazy))
            {
                return false;
            }

            _games.TryRemove(id, out _);
            game = lazy.Value;
        }

        game.Dispose();
        return true;
    }

    public void Dispose()
    {
        foreach (var game in CloseForShutdown())
        {
            game.Dispose();
        }
    }
}
