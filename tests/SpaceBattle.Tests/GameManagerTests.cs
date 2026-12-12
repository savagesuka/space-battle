using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Server;
using Xunit;

namespace SpaceBattle.Tests;

public class GameManagerTests
{
    [Fact]
    public void GetOrCreate_SameId_ReturnsSameGame()
    {
        var parent = Ioc.Resolve<IocScope>("Scopes.Current");
        var manager = new GameManager();

        var first = manager.GetOrCreate("g1");
        try
        {
            var second = manager.GetOrCreate("g1");

            Assert.Same(first, second);
            Assert.Single(manager.Games);
            Assert.Equal("g1", first.Id);
        }
        finally
        {
            first.Dispose();
        }

        Assert.Same(parent, Ioc.Resolve<IocScope>("Scopes.Current"));
    }

    [Fact]
    public void GetOrCreate_DifferentIds_CreatesSeparateGames()
    {
        var parent = Ioc.Resolve<IocScope>("Scopes.Current");
        var manager = new GameManager();

        var first = manager.GetOrCreate("g1");
        var second = manager.GetOrCreate("g2");
        try
        {
            Assert.Equal(2, manager.Games.Count);
            Assert.NotSame(first.GameItem, second.GameItem);
        }
        finally
        {
            second.Dispose();
            first.Dispose();
        }

        Assert.Same(parent, Ioc.Resolve<IocScope>("Scopes.Current"));
    }
}
