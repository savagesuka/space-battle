using System.Collections.Concurrent;
using Microsoft.Extensions.Hosting;
using SpaceBattle.Core;
using SpaceBattle.Server.Application;
using SpaceBattle.Server.Infrastructure.Persistence;
using Xunit;

namespace SpaceBattle.Tests;

public class GameStatePersistenceTests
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

    [Fact]
    public void SaveThenLoad_RestoresGameState()
    {
        var path = Path.Combine(Path.GetTempPath(), $"persist-{Guid.NewGuid():N}.json");

        try
        {
            var firstManager = new GameManager(new IocScope());
            var firstGame = firstManager.GetOrCreate("g1");
            firstGame.GameItem.SetValue("Level", 5);
            firstGame.GameItem.SetValue("Name", "alpha");
            firstGame.GameItem.SetValue("Path", new[] { 1, 2 });

            var first = new GameStatePersistence(firstManager, new GameStateStore(), path);
            first.Save();
            firstGame.Dispose();

            var secondManager = new GameManager(new IocScope());
            var second = new GameStatePersistence(secondManager, new GameStateStore(), path);
            second.Load();

            var restored = Assert.Single(secondManager.Games);
            try
            {
                Assert.Equal("g1", restored.Id);
                Assert.Equal(5, restored.GameItem.GetValue("Level"));
                Assert.Equal("alpha", restored.GameItem.GetValue("Name"));
                Assert.Equal(new[] { 1, 2 }, (int[])restored.GameItem.GetValue("Path"));
            }
            finally
            {
                restored.Dispose();
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Attach_RegistersLifetimeCallbacks()
    {
        var path = Path.Combine(Path.GetTempPath(), $"attach-{Guid.NewGuid():N}.json");

        try
        {
            var firstManager = new GameManager(new IocScope());
            var game = firstManager.GetOrCreate("g1");
            game.GameItem.SetValue("Level", 7);

            var saveLifetime = new FakeHostLifetime();
            var first = new GameStatePersistence(firstManager, new GameStateStore(), path);
            first.Attach(saveLifetime);

            saveLifetime.FireStopping();
            game.Dispose();

            var secondManager = new GameManager(new IocScope());
            var second = new GameStatePersistence(secondManager, new GameStateStore(), path);
            var loadLifetime = new FakeHostLifetime();
            second.Attach(loadLifetime);
            loadLifetime.FireStarted();

            var restored = Assert.Single(secondManager.Games);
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
            File.Delete(path);
        }
    }

    [Fact]
    public void Attach_Stopping_StopsSchedulers_ThenSavesFinalState_ThenReleasesManager()
    {
        var path = Path.Combine(Path.GetTempPath(), $"shutdown-{Guid.NewGuid():N}.json");

        try
        {
            var manager = new GameManager(new IocScope());
            var game = manager.GetOrCreate("g1");
            game.GameItem.SetValue("Level", 42);

            var lifetime = new FakeHostLifetime();
            var persistence = new GameStatePersistence(manager, new GameStateStore(), path);
            persistence.Attach(lifetime);

            var applied = false;
            game.Queue.Receive(new ActionCommand(() =>
            {
                game.GameItem.SetValue("Level", 100);
                applied = true;
            }));

            Assert.True(WaitUntil(() => applied, 2000));

            lifetime.FireStopping();

            var probeExecuted = false;
            game.Queue.Receive(new ActionCommand(() => probeExecuted = true));

            Assert.False(WaitUntil(() => probeExecuted, 200));
            Assert.Empty(manager.Games);

            var restoreManager = new GameManager(new IocScope());
            var restorePersistence = new GameStatePersistence(restoreManager, new GameStateStore(), path);
            restorePersistence.Load();

            var restored = Assert.Single(restoreManager.Games);
            try
            {
                Assert.Equal(100, restored.GameItem.GetValue("Level"));
            }
            finally
            {
                restored.Dispose();
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Attach_Stopping_RepeatedFire_DoesNotOverwriteSavedState()
    {
        var path = Path.Combine(Path.GetTempPath(), $"twice-{Guid.NewGuid():N}.json");

        try
        {
            var manager = new GameManager(new IocScope());
            var game = manager.GetOrCreate("g1");
            game.GameItem.SetValue("Level", 5);

            var firstLifetime = new FakeHostLifetime();
            var secondLifetime = new FakeHostLifetime();
            var persistence = new GameStatePersistence(manager, new GameStateStore(), path);
            persistence.Attach(firstLifetime);
            persistence.Attach(secondLifetime);

            firstLifetime.FireStopping();
            secondLifetime.FireStopping();

            var restoreManager = new GameManager(new IocScope());
            new GameStatePersistence(restoreManager, new GameStateStore(), path).Load();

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
            File.Delete(path);
        }
    }

    [Fact]
    public void Attach_Stopping_WithoutGames_SavesEmptyState()
    {
        var path = Path.Combine(Path.GetTempPath(), $"nogames-{Guid.NewGuid():N}.json");

        try
        {
            var manager = new GameManager(new IocScope());
            var lifetime = new FakeHostLifetime();
            var persistence = new GameStatePersistence(manager, new GameStateStore(), path);
            persistence.Attach(lifetime);

            lifetime.FireStopping();

            Assert.True(File.Exists(path));

            var restoreManager = new GameManager(new IocScope());
            new GameStatePersistence(restoreManager, new GameStateStore(), path).Load();

            Assert.Empty(restoreManager.Games);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Shutdown_RaceWithGetOrCreate_AllCreatedGamesSaved_SchedulersStopped()
    {
        var path = Path.Combine(Path.GetTempPath(), $"race-{Guid.NewGuid():N}.json");

        try
        {
            var manager = new GameManager(new IocScope());
            var lifetime = new FakeHostLifetime();
            var persistence = new GameStatePersistence(manager, new GameStateStore(), path);
            persistence.Attach(lifetime);

            var createdIds = new ConcurrentDictionary<string, byte>();
            var createdGames = new ConcurrentDictionary<string, SpaceBattle.Server.Application.Game>();
            var unexpected = new ConcurrentQueue<Exception>();

            var racers = Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
            {
                for (var i = 0; i < 200; i++)
                {
                    var id = $"g{i % 4}";

                    try
                    {
                        var game = manager.GetOrCreate(id);
                        createdIds.TryAdd(id, 0);
                        createdGames.TryAdd(id, game);
                    }
                    catch (ObjectDisposedException)
                    {
                    }
                    catch (Exception ex)
                    {
                        unexpected.Enqueue(ex);
                    }
                }
            })).ToArray();

            var stopper = Task.Run(() => lifetime.FireStopping());

            await Task.WhenAll(racers.Concat([stopper]));

            Assert.Empty(unexpected);
            Assert.Empty(manager.Games);
            Assert.Throws<ObjectDisposedException>(() => manager.GetOrCreate("late"));

            var restoredManager = new GameManager(new IocScope());
            new GameStatePersistence(restoredManager, new GameStateStore(), path).Load();
            var restoredGames = restoredManager.Games.ToList();
            try
            {
                Assert.Subset(
                    restoredGames.Select(game => game.Id).ToHashSet(),
                    createdIds.Keys.ToHashSet());
            }
            finally
            {
                foreach (var game in restoredGames)
                {
                    game.Dispose();
                }
            }

            var probeExecuted = false;
            foreach (var game in createdGames.Values)
            {
                game.Queue.Receive(new ActionCommand(() => probeExecuted = true));
            }

            Assert.False(WaitUntil(() => probeExecuted, 200));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
