using Microsoft.Extensions.Hosting;
using SpaceBattle.Core;
using SpaceBattle.Server.Application;
using SpaceBattle.Server.Infrastructure.Persistence;
using Xunit;

namespace SpaceBattle.Tests;

public class GameStatePersistenceTests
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
}
