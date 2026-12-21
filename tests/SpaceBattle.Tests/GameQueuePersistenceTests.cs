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
    public void CommandQueue_Origins_SnapshotFifoOrder_DedupFreeEntries()
    {
        var queue = new CommandQueue();
        var first = new ActionCommand(() => { });
        var second = new ActionCommand(() => { });
        var plain = new ActionCommand(() => { });

        queue.Receive(first, "origin-1");
        queue.Receive(second, "origin-2");
        queue.Receive(plain);

        Assert.Equal(["origin-1", "origin-2"], queue.SnapshotPendingOrigins());

        queue.Remove(first);

        Assert.Equal(["origin-2"], queue.SnapshotPendingOrigins());

        Assert.True(queue.TryTake(out var taken));
        Assert.Same(second, taken);
        Assert.Empty(queue.SnapshotPendingOrigins());

        Assert.True(queue.TryTake(out taken));
        Assert.Same(plain, taken);
        Assert.False(queue.TryTake(out _));
    }

    [Fact]
    public void CommandQueue_SameCommandTwiceWithDifferentOrigins_TwoIndependentEntries()
    {
        var queue = new CommandQueue();
        var command = new ActionCommand(() => { });

        queue.Receive(command, "origin-1");
        queue.Receive(command, "origin-2");

        Assert.Equal(2, queue.Count);
        Assert.Equal(["origin-1", "origin-2"], queue.SnapshotPendingOrigins());

        queue.Remove(command);

        Assert.Equal(0, queue.Count);
        Assert.Empty(queue.SnapshotPendingOrigins());
        Assert.False(queue.TryTake(out _));
    }

    [Fact]
    public async Task CommandQueue_ManyReceiveTakeRemove_NoLeaksAndExactCount()
    {
        var queue = new CommandQueue();
        var unexpected = new System.Collections.Concurrent.ConcurrentQueue<Exception>();
        const int total = 5_000;

        var producers = Enumerable.Range(0, 2).Select(t => Task.Run(() =>
        {
            for (var i = 0; i < total; i++)
            {
                try
                {
                    queue.Receive(new ActionCommand(() => { }), $"origin-{i}");
                }
                catch (Exception ex)
                {
                    unexpected.Enqueue(ex);
                }
            }
        })).ToArray();

        var removers = Enumerable.Range(0, 2).Select(t => Task.Run(() =>
        {
            for (var i = 0; i < total; i++)
            {
                queue.Remove(new ActionCommand(() => { }));
            }
        })).ToArray();

        var consumers = Enumerable.Range(0, 2).Select(t => Task.Run(() =>
        {
            while (queue.TryTake(out _))
            {
            }
        })).ToArray();

        await Task.WhenAll(producers.Concat(removers));

        while (queue.TryTake(out _))
        {
        }

        await Task.WhenAll(consumers);

        Assert.Empty(unexpected);
        Assert.Equal(0, queue.Count);
        Assert.Empty(queue.SnapshotPendingOrigins());
    }

    [Fact]
    public void OriginAwareQueue_PlainQueue_FallsBackToReceive()
    {
        var queue = new Moq.Mock<ICommandQueue>();
        var command = new ActionCommand(() => { });

        OriginAwareQueue.ReceiveWithOrigin(queue.Object, command, "origin");

        queue.Verify(q => q.Receive(command), Moq.Times.Once);
        Assert.Empty(OriginAwareQueue.SnapshotOrigins(queue.Object));
    }

    [Fact]
    public void OriginAwareQueue_OriginAwareQueueWithNullOrigin_FallsBackToReceive()
    {
        var queue = new CommandQueue();
        var command = new ActionCommand(() => { });

        OriginAwareQueue.ReceiveWithOrigin(queue, command, null);

        Assert.Equal(1, queue.Count);
        Assert.True(queue.TryTake(out var taken));
        Assert.Same(command, taken);
    }

    [Fact]
    public void OriginAwareQueue_OriginAwareQueue_UsesOrigin()
    {
        var queue = new CommandQueue();
        var command = new ActionCommand(() => { });

        OriginAwareQueue.ReceiveWithOrigin(queue, command, "origin");

        Assert.Equal(["origin"], OriginAwareQueue.SnapshotOrigins(queue));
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
    public void Shutdown_WithoutPending_WritesEmptyQueue()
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
            var queue = document.RootElement.GetProperty("Games")[0].GetProperty("Queue");
            var commands = queue.GetProperty("Commands");
            var order = queue.GetProperty("Queue");

            Assert.Equal(JsonValueKind.Object, commands.ValueKind);
            Assert.Empty(commands.EnumerateObject());
            Assert.Equal(JsonValueKind.Array, order.ValueKind);
            Assert.Equal(0, order.GetArrayLength());
            Assert.False(document.RootElement.GetProperty("Games")[0].TryGetProperty("Pending", out _));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
