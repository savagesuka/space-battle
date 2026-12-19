using Microsoft.Extensions.Hosting;
using SpaceBattle.Server.Application;
using SpaceBattle.Server.Application.Serialization;

namespace SpaceBattle.Server.Infrastructure.Persistence;

public class GameStatePersistence
{
    private readonly GameManager _manager;
    private readonly GameStateStore _store;
    private readonly string _path;
    private readonly CommandMessageInterpreter? _interpreter;
    private int _shutdownCompleted;

    public GameStatePersistence(GameManager manager, GameStateStore store, string path)
        : this(manager, store, path, null)
    {
    }

    public GameStatePersistence(GameManager manager, GameStateStore store, string path, CommandMessageInterpreter? interpreter)
    {
        _manager = manager;
        _store = store;
        _path = path;
        _interpreter = interpreter;
    }

    public void Attach(IHostApplicationLifetime lifetime)
    {
        lifetime.ApplicationStarted.Register(Load);
        lifetime.ApplicationStopping.Register(Shutdown);
    }

    private void Shutdown()
    {
        if (Interlocked.Exchange(ref _shutdownCompleted, 1) != 0)
        {
            return;
        }

        var games = _manager.CloseForShutdown();

        foreach (var game in games)
        {
            game.Dispose();
        }

        SaveGames(games);

        _manager.Dispose();
    }

    public void Save()
    {
        SaveGames(_manager.Games);
    }

    private void SaveGames(IEnumerable<SpaceBattle.Server.Application.Game> games)
    {
        var snapshots = games.Select(game => new GameSnapshot
        {
            Id = game.Id,
            Values = game.GameItem.Snapshot()
                .ToDictionary(pair => pair.Key, pair => StoredValue.From(pair.Value)),
            Pending = GetPendingMessages(game),
        });

        _store.Save(_path, snapshots);
    }

    private static List<CommandMessage> GetPendingMessages(SpaceBattle.Server.Application.Game game)
    {
        var queue = (CommandQueue)game.Queue;
        return queue.SnapshotPendingOrigins().OfType<CommandMessage>().ToList();
    }

    public void Load()
    {
        foreach (var snapshot in _store.Load(_path))
        {
            var game = _manager.GetOrCreate(snapshot.Id);
            foreach (var pair in snapshot.Values)
            {
                game.GameItem.SetValue(pair.Key, pair.Value.ToObject());
            }

            if (_interpreter != null)
            {
                foreach (var message in snapshot.Pending ?? new List<CommandMessage>())
                {
                    _interpreter.Interpret(message);
                }
            }
        }
    }
}
