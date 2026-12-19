using System.Text.Json;
using Microsoft.Extensions.Hosting;
using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Server.Application;
using SpaceBattle.Server.Application.Serialization;
using SpaceBattle.Server.Infrastructure.Persistence;
using Xunit;

namespace SpaceBattle.Tests;

public class GameQueuePersistenceTests
{
    private sealed class FakeHostLifetime : IHostApplicationLifetime
    {
        private readonly CancellationTokenSource _started = new();
        private readonly CancellationTokenSource _stopping = new();
        private readonly CancellationTokenSource _stopped = new();

        public CancellationToken ApplicationStarted => _started.Token;

        public CancellationToken ApplicationStopping => _stopping.Token;

        public CancellationToken ApplicationStopped => _stopped.Token;

        public void StopApplication()
        {
        }

        public void FireStarted() => _started.Cancel();

        public void FireStopping() => _stopping.Cancel();
    }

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
    public void CommandQueue_OriginOverload_SnapshotsPendingOriginsInFifoOrder()
    {
        var queue = new CommandQueue();
        var first = new ActionCommand(() => { });
        var second = new ActionCommand(() => { });
        var plain = new ActionCommand(() => { });

        queue.Receive(first, "origin-1");
        queue.Receive(second, "origin-2");
        queue.Receive(plain);
        queue.Receive(first, "origin-1-again");

        Assert.Equal(["origin-1", "origin-2"], queue.SnapshotPendingOrigins());

        queue.Remove(first);

        Assert.Equal(["origin-2"], queue.SnapshotPendingOrigins());

        Assert.True(queue.TryTake(out var taken));
        Assert.Same(second, taken);
        Assert.Empty(queue.SnapshotPendingOrigins());
    }

    [Fact]
    public void Shutdown_CapturesStateAndPending_LoadRestoresAndReplaysQueue()
    {
        var path = Path.Combine(Path.GetTempPath(), $"pending-{Guid.NewGuid():N}.json");
        var root = Ioc.Resolve<IocScope>("Scopes.Current");

        try
        {
            var manager = new GameManager(root);
            try
            {
                var executedWork = 0;
                var resolver = new TestCommandResolver();
                resolver.Register("Game.Work", _ => new ActionCommand(() => Interlocked.Increment(ref executedWork)));

                var interpreter = new CommandMessageInterpreter(manager, resolver);
                var lifetime = new FakeHostLifetime();
                var persistence = new GameStatePersistence(manager, new GameStateStore(), path, interpreter);
                persistence.Attach(lifetime);

                var game = manager.GetOrCreate("g1");
                game.GameItem.SetValue("Level", 5);
                game.Dispose();

                interpreter.Interpret(CommandMessageSerializer.TryParse("{\"command\":\"Game.Work\",\"gameId\":\"g1\"}")!);
                interpreter.Interpret(CommandMessageSerializer.TryParse("{\"command\":\"Game.Work\",\"gameId\":\"g1\",\"args\":[5]}")!);

                lifetime.FireStopping();
            }
            finally
            {
                manager.Dispose();
            }

            var restoreManager = new GameManager(root);
            try
            {
                var restoredWork = 0;
                var restoreResolver = new TestCommandResolver();
                restoreResolver.Register("Game.Work", _ => new ActionCommand(() => Interlocked.Increment(ref restoredWork)));

                var restoreInterpreter = new CommandMessageInterpreter(restoreManager, restoreResolver);
                new GameStatePersistence(restoreManager, new GameStateStore(), path, restoreInterpreter).Load();

                Assert.True(WaitUntil(() => restoredWork == 2, 2000));

                var restored = Assert.Single(restoreManager.Games);
                try
                {
                    Assert.Equal(5, restored.GameItem.GetValue("Level"));
                }
                finally
                {
                    restored.Dispose();
                }
            }
            finally
            {
                restoreManager.Dispose();
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Load_V1File_MigratesWithoutPending_AndDoesNotThrow()
    {
        var path = Path.Combine(Path.GetTempPath(), $"v1-{Guid.NewGuid():N}.json");
        var root = Ioc.Resolve<IocScope>("Scopes.Current");

        try
        {
            File.WriteAllText(
                path,
                "{\"Version\":1,\"Games\":[{\"Id\":\"g1\",\"Values\":{\"Level\":{\"Type\":\"System.Int32, System.Private.CoreLib\",\"Data\":5}}}]}");

            var manager = new GameManager(root);
            try
            {
                var replayed = 0;
                var resolver = new TestCommandResolver();
                resolver.Register("Game.Work", _ => new ActionCommand(() => Interlocked.Increment(ref replayed)));

                var interpreter = new CommandMessageInterpreter(manager, resolver);
                new GameStatePersistence(manager, new GameStateStore(), path, interpreter).Load();

                var restored = Assert.Single(manager.Games);
                try
                {
                    Assert.Equal(5, restored.GameItem.GetValue("Level"));
                }
                finally
                {
                    restored.Dispose();
                }

                Assert.False(WaitUntil(() => replayed > 0, 200));
            }
            finally
            {
                manager.Dispose();
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Load_WithoutInterpreter_RestoresValues_AndSkipsPending()
    {
        var path = Path.Combine(Path.GetTempPath(), $"nointerp-{Guid.NewGuid():N}.json");
        var root = Ioc.Resolve<IocScope>("Scopes.Current");

        try
        {
            File.WriteAllText(
                path,
                "{\"Version\":2,\"Games\":[{\"Id\":\"g1\",\"Values\":{\"Level\":{\"Type\":\"System.Int32, System.Private.CoreLib\",\"Data\":7}},\"Pending\":[{\"Command\":\"Game.Work\",\"GameId\":\"g1\",\"Args\":null}]}]}");

            var manager = new GameManager(root);
            try
            {
                new GameStatePersistence(manager, new GameStateStore(), path).Load();

                var restored = Assert.Single(manager.Games);
                try
                {
                    Assert.Equal(7, restored.GameItem.GetValue("Level"));
                }
                finally
                {
                    restored.Dispose();
                }
            }
            finally
            {
                manager.Dispose();
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Shutdown_WithoutPending_WritesEmptyPendingArray()
    {
        var path = Path.Combine(Path.GetTempPath(), $"nopending-{Guid.NewGuid():N}.json");
        var root = Ioc.Resolve<IocScope>("Scopes.Current");

        try
        {
            var manager = new GameManager(root);
            try
            {
                var game = manager.GetOrCreate("g1");
                game.GameItem.SetValue("Level", 3);

                var lifetime = new FakeHostLifetime();
                var persistence = new GameStatePersistence(manager, new GameStateStore(), path, null);
                persistence.Attach(lifetime);

                lifetime.FireStopping();
            }
            finally
            {
                manager.Dispose();
            }

            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var pending = document.RootElement.GetProperty("Games")[0].GetProperty("Pending");

            Assert.Equal(JsonValueKind.Array, pending.ValueKind);
            Assert.Equal(0, pending.GetArrayLength());
        }
        finally
        {
            File.Delete(path);
        }
    }
}
