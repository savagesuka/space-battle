using System.Collections.Concurrent;
using SpaceBattle.Server.Application;
using SpaceBattle.Server.Application.Serialization;
using SpaceBattle.Server.Infrastructure.Persistence;

namespace SpaceBattle.Server.Infrastructure;

public sealed class GameMigrationService : IDisposable
{
    private sealed record Route(CommandMessageInterpreter Interpreter);

    private readonly BlockingCollection<Action> _inbox = new();
    private readonly ConcurrentDictionary<string, Route> _routes = new();
    private readonly Thread _worker;
    private int _disposed;

    public GameMigrationService()
    {
        _worker = new Thread(Run)
        {
            IsBackground = true,
            Name = "SpaceBattle.GameMigration",
        };
        _worker.Start();
    }

    public int ThreadId => _worker.ManagedThreadId;

    public Exception? LastError { get; private set; }

    public Task MigrateAsync(
        string gameId,
        GameManager source,
        GameManager target,
        GameStatePersistence targetPersistence,
        CommandMessageInterpreter targetInterpreter)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        Enqueue(() =>
        {
            try
            {
                var game = source.DetachGame(gameId)
                    ?? throw new InvalidOperationException($"Game '{gameId}' was not found in source manager.");
                var snapshot = GameStatePersistence.Capture(game);
                game.Dispose();
                targetPersistence.Restore(snapshot);
                _routes[gameId] = new Route(targetInterpreter);
                completion.SetResult();
            }
            catch (Exception exception)
            {
                LastError = exception;
                completion.SetException(exception);
            }
        });

        return completion.Task;
    }

    public void Post(string gameId, CommandMessage message)
    {
        Enqueue(() =>
        {
            if (_routes.TryGetValue(gameId, out var route))
            {
                route.Interpreter.Interpret(message);
            }
        });
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _inbox.CompleteAdding();
        _worker.Join();
        _inbox.Dispose();
    }

    private void Enqueue(Action action)
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            throw new ObjectDisposedException(nameof(GameMigrationService));
        }

        _inbox.Add(action);
    }

    private void Run()
    {
        foreach (var action in _inbox.GetConsumingEnumerable())
        {
            action();
        }
    }
}
