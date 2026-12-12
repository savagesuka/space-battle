using SpaceBattle.Core;
using SpaceBattle.Server.Application;
using Xunit;

namespace SpaceBattle.Tests;

public class GameManagerTests
{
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
}
