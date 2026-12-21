using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Server.Application;
using SpaceBattle.Server.Application.Serialization;
using SpaceBattle.Server.Infrastructure;
using SpaceBattle.Server.Infrastructure.Persistence;
using Xunit;

namespace SpaceBattle.Tests;

public class GameMigrationTests
{
    private static bool WaitUntil(Func<bool> condition, int timeoutMs)
    {
        var deadline = Environment.TickCount64 + timeoutMs;
        while (Environment.TickCount64 < deadline)
        {
            if (condition())
            {
                return true;
            }

            Thread.Sleep(10);
        }

        return false;
    }

    [Fact]
    public async Task MigrateAsync_TransfersStateAndRoutesMessagesOnDedicatedThread()
    {
        var root = Ioc.Resolve<IocScope>("Scopes.Current");
        var path = Path.Combine(Path.GetTempPath(), $"migration-{Guid.NewGuid():N}.json");
        using var source = new GameManager(root, startPerGameSchedulers: false);
        using var target = new GameManager(root, startPerGameSchedulers: false);
        using var service = new GameMigrationService();

        Assert.NotEqual(Environment.CurrentManagedThreadId, service.ThreadId);

        var sourceGame = source.GetOrCreate("g1");
        sourceGame.GameItem.SetValue("Level", 6);
        sourceGame.Configure("Config.Key", "migrated");

        var sourceResolver = new TestCommandResolver();
        sourceResolver.Register("Game.Work", _ => new ActionCommand(() => { }));
        var sourceInterpreter = new CommandMessageInterpreter(source, sourceResolver);
        sourceInterpreter.Interpret(new CommandMessage { Command = "Game.Work", GameId = "g1" });

        var acceptedThreadId = 0;
        var acceptedCalls = 0;
        var steps = new TestGameStepCoordinator
        {
            AcceptHandler = (_, _, step) =>
            {
                Interlocked.Increment(ref acceptedCalls);
                Volatile.Write(ref acceptedThreadId, Environment.CurrentManagedThreadId);
                return step == 0;
            },
        };
        var targetResolver = new TestCommandResolver();
        targetResolver.Register("Game.Work", _ => new ActionCommand(() => { }));
        var targetInterpreter = new CommandMessageInterpreter(target, targetResolver, steps);
        var targetPersistence = new GameStatePersistence(target, new GameStateStore(), path, targetInterpreter);

        await service.MigrateAsync("g1", source, target, targetPersistence, targetInterpreter);

        Assert.True(sourceGame.IsDisposed);
        Assert.Empty(source.Games);
        var migrated = Assert.Single(target.Games);
        Assert.Equal(6, migrated.GameItem.GetValue("Level"));
        Assert.Equal("migrated", migrated.ConfigurationSnapshot()["Config.Key"]);
        var pending = OriginAwareQueue.SnapshotOrigins(migrated.Queue)
            .OfType<CommandMessage>()
            .ToList();
        Assert.Single(pending);

        service.Post(
            "g1",
            new CommandMessage { Command = "Game.Work", GameId = "g1", PlayerId = "p1", Step = 0 });

        Assert.True(WaitUntil(() => Volatile.Read(ref acceptedCalls) == 1, 2000));
        Assert.Equal(service.ThreadId, Volatile.Read(ref acceptedThreadId));
        Assert.NotEqual(Environment.CurrentManagedThreadId, Volatile.Read(ref acceptedThreadId));
        Assert.Equal(
            2,
            OriginAwareQueue.SnapshotOrigins(migrated.Queue).OfType<CommandMessage>().Count());

        service.Post(
            "g1",
            new CommandMessage { Command = "Game.Work", GameId = "g1", PlayerId = "p1", Step = 7 });

        Assert.True(WaitUntil(() => Volatile.Read(ref acceptedCalls) == 2, 2000));
        Assert.Equal(service.ThreadId, Volatile.Read(ref acceptedThreadId));
        Assert.Equal(
            2,
            OriginAwareQueue.SnapshotOrigins(migrated.Queue).OfType<CommandMessage>().Count());

        service.Post("missing", new CommandMessage { Command = "Game.Work", GameId = "g1" });

        service.Dispose();
        service.Dispose();
        Assert.Throws<ObjectDisposedException>(() =>
            service.Post("g1", new CommandMessage { Command = "Game.Work", GameId = "g1" }));
    }

    [Fact]
    public async Task MigrateAsync_MissingGame_FaultsTaskAndRecordsLastError()
    {
        var root = Ioc.Resolve<IocScope>("Scopes.Current");
        var path = Path.Combine(Path.GetTempPath(), $"migration-missing-{Guid.NewGuid():N}.json");
        using var source = new GameManager(root, startPerGameSchedulers: false);
        using var target = new GameManager(root, startPerGameSchedulers: false);
        using var service = new GameMigrationService();
        var targetInterpreter = new CommandMessageInterpreter(target, new TestCommandResolver());
        var targetPersistence = new GameStatePersistence(target, new GameStateStore(), path, targetInterpreter);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.MigrateAsync("missing", source, target, targetPersistence, targetInterpreter));

        Assert.Contains("missing", error.Message);
        Assert.Same(error, service.LastError);
        Assert.Empty(target.Games);
    }

    [Fact]
    public void DetachGame_AfterDispose_Throws()
    {
        var root = Ioc.Resolve<IocScope>("Scopes.Current");
        var manager = new GameManager(root, startPerGameSchedulers: false);
        manager.Dispose();

        Assert.Throws<ObjectDisposedException>(() => manager.DetachGame("g1"));
    }
}
