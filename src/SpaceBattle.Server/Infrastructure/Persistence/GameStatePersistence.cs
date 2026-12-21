using System.Text.Json;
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

    public void Save()
    {
        SaveGames(_manager.Games);
    }

    public void Load()
    {
        foreach (var snapshot in _store.Load(_path))
        {
            Restore(snapshot);
        }
    }

    public static GameSnapshot Capture(SpaceBattle.Server.Application.Game game)
    {
        return new GameSnapshot
        {
            Id = game.Id,
            Values = game.GameItem.Snapshot()
                .ToDictionary(pair => pair.Key, pair => StoredValue.From(pair.Value)),
            Config = game.ConfigurationSnapshot()
                .ToDictionary(pair => pair.Key, pair => StoredValue.From(pair.Value)),
            Queue = CaptureQueue(game),
        };
    }

    public static PersistedQueue CaptureQueue(SpaceBattle.Server.Application.Game game)
    {
        var queue = new PersistedQueue();

        foreach (var message in OriginAwareQueue.SnapshotOrigins(game.Queue).OfType<CommandMessage>())
        {
            var id = message.Id ?? Guid.NewGuid();
            message.Id = id;
            var persisted = new PersistedCommand
            {
                Id = id,
                Command = message.Command,
                ObjectId = message.GameId,
                Args = message.Args,
            };

            if (message.Command == "Commands.Macro"
                && message.Args.ValueKind == JsonValueKind.Array
                && message.Args.EnumerateArray().All(element => element.ValueKind == JsonValueKind.String))
            {
                persisted.Commands = new List<Guid>();

                foreach (var commandKey in message.Args.EnumerateArray())
                {
                    var childId = Guid.NewGuid();
                    queue.Commands[childId] = new PersistedCommand
                    {
                        Id = childId,
                        Command = commandKey.GetString()!,
                        ObjectId = message.GameId,
                    };
                    persisted.Commands.Add(childId);
                }
            }

            queue.Commands[id] = persisted;
            queue.Queue.Add(id);
        }

        return queue;
    }

    public SpaceBattle.Server.Application.Game Restore(GameSnapshot snapshot)
    {
        var game = _manager.GetOrCreate(snapshot.Id);

        foreach (var pair in snapshot.Values)
        {
            game.GameItem.SetValue(pair.Key, pair.Value.ToObject());
        }

        if (snapshot.Config != null)
        {
            game.LoadConfiguration(snapshot.Config.ToDictionary(pair => pair.Key, pair => pair.Value.ToObject()));
        }

        ReplayPending(game, snapshot);
        return game;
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

    private void SaveGames(IEnumerable<SpaceBattle.Server.Application.Game> games)
    {
        _store.Save(_path, games.Select(Capture));
    }

    private void ReplayPending(SpaceBattle.Server.Application.Game game, GameSnapshot snapshot)
    {
        if (_interpreter == null)
        {
            return;
        }

        if (snapshot.Queue != null)
        {
            foreach (var id in snapshot.Queue.Queue)
            {
                var persisted = snapshot.Queue.Commands[id];
                _interpreter.Interpret(new CommandMessage
                {
                    Id = id,
                    Command = persisted.Command,
                    GameId = persisted.ObjectId,
                    Args = persisted.Args,
                });
            }

            return;
        }

        foreach (var message in snapshot.Pending ?? new List<CommandMessage>())
        {
            _interpreter.Interpret(message);
        }
    }
}
