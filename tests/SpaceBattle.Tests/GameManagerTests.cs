using System.Collections.Concurrent;
using SpaceBattle.Core;
using SpaceBattle.Server.Application;
using Xunit;

namespace SpaceBattle.Tests;

public class GameManagerTests
{
    [Fact]
    public void CloseForShutdown_ReturnsGames_BlocksFurtherCreation_IsIdempotent()
    {
        var manager = new GameManager(new IocScope());
        var game = manager.GetOrCreate("g1");

        var closed = Assert.Single(manager.CloseForShutdown());

        Assert.Same(game, closed);
        Assert.Empty(manager.Games);
        Assert.Throws<ObjectDisposedException>(() => manager.GetOrCreate("g2"));

        manager.Dispose();

        Assert.Empty(manager.CloseForShutdown());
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
    public void GetOrCreate_SameId_ReturnsSameGame()
    {
        var manager = new GameManager(new IocScope());

        var first = manager.GetOrCreate("g1");
        var second = manager.GetOrCreate("g1");

        Assert.Same(first, second);
        Assert.Single(manager.Games);
        Assert.Equal("g1", first.Id);
        Assert.Same(first.Queue, second.Queue);

        manager.Dispose();

        Assert.Empty(manager.Games);
    }

    [Fact]
    public void GetOrCreate_DifferentIds_CreatesSeparateGames()
    {
        var manager = new GameManager(new IocScope());

        var first = manager.GetOrCreate("g1");
        var second = manager.GetOrCreate("g2");

        Assert.Equal(2, manager.Games.Count);
        Assert.NotSame(first.GameItem, second.GameItem);
        Assert.NotSame(first.Queue, second.Queue);

        manager.Dispose();

        Assert.Empty(manager.Games);
    }

    [Fact]
    public void GetOrCreate_ConcurrentSameId_ReturnsSingleGame()
    {
        var manager = new GameManager(new IocScope());
        var results = new SpaceBattle.Server.Application.Game[64];

        Parallel.For(0, results.Length, i => results[i] = manager.GetOrCreate("g1"));

        Assert.All(results, game => Assert.Same(results[0], game));
        Assert.Single(manager.Games);

        manager.Dispose();

        Assert.Empty(manager.Games);
    }

    [Fact]
    public void GameCreatedEvent_FiresOnceForNewGame_AndPerGameSchedulersCanBeDisabled()
    {
        using var manager = new GameManager(new IocScope(), startPerGameSchedulers: false);
        var created = new List<SpaceBattle.Server.Application.Game>();
        manager.GameCreated += created.Add;

        var first = manager.GetOrCreate("g1");
        var second = manager.GetOrCreate("g1");

        Assert.Same(first, second);
        Assert.Same(first, Assert.Single(created));

        var executed = false;
        first.Queue.Receive(new ActionCommand(() => executed = true));
        Assert.Equal(1, first.Queue.Count);
        Assert.False(executed);
    }

    [Fact]
    public void Dispose_IsIdempotent_GetOrCreateAfterDisposeThrows_SchedulerStopped()
    {
        var manager = new GameManager(new IocScope());
        var game = manager.GetOrCreate("g1");

        manager.Dispose();
        manager.Dispose();

        Assert.Empty(manager.Games);
        Assert.Throws<ObjectDisposedException>(() => manager.GetOrCreate("g1"));

        var executed = false;
        game.Queue.Receive(new ActionCommand(() => executed = true));

        Assert.False(WaitUntil(() => executed, 200));
    }

    [Fact]
    public async Task ConcurrentGetOrCreateAndDispose_NoLeakedSchedulers()
    {
        var manager = new GameManager(new IocScope());
        var seed = manager.GetOrCreate("seed");

        var unexpected = new ConcurrentQueue<Exception>();
        var created = new ConcurrentDictionary<SpaceBattle.Server.Application.Game, byte>(ReferenceEqualityComparer.Instance);

        var racers = Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
        {
            for (var i = 0; i < 200; i++)
            {
                try
                {
                    created.TryAdd(manager.GetOrCreate($"g{i % 4}"), 0);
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

        manager.Dispose();

        await Task.WhenAll(racers);

        Assert.Empty(unexpected);
        Assert.Throws<ObjectDisposedException>(() => manager.GetOrCreate("late"));
        Assert.Empty(manager.Games);

        var probeExecuted = false;
        foreach (var game in created.Keys.Append(seed))
        {
            game.Queue.Receive(new ActionCommand(() => probeExecuted = true));
        }

        Assert.False(WaitUntil(() => probeExecuted, 200));
    }
}
