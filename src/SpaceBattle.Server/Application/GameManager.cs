using System.Collections.Concurrent;
using SpaceBattle.Core;
using SpaceBattle.Game;

namespace SpaceBattle.Server.Application;

public class GameManager : IDisposable
{
    private readonly IocScope _rootScope;
    private readonly bool _startPerGameSchedulers;
    private readonly ConcurrentDictionary<string, Lazy<Game>> _games = new();
    private readonly object _sync = new();
    private bool _disposed;

    public event Action<Game>? GameCreated;

    public GameManager(IocScope rootScope, bool startPerGameSchedulers = true)
    {
        _rootScope = rootScope;
        _startPerGameSchedulers = startPerGameSchedulers;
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
        Game game;
        var created = false;

        lock (_sync)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(GameManager));
            }

            if (_games.TryGetValue(id, out var existing))
            {
                game = existing.Value;
            }
            else
            {
                game = new Game(id, new GameItem(), _rootScope, _startPerGameSchedulers);
                _games[id] = new Lazy<Game>(() => game, LazyThreadSafetyMode.ExecutionAndPublication);
                created = true;
            }
        }

        if (created)
        {
            GameCreated?.Invoke(game);
        }

        return game;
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

    public Game? DetachGame(string id)
    {
        lock (_sync)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(GameManager));
            }

            return _games.TryRemove(id, out var lazy) ? lazy.Value : null;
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
