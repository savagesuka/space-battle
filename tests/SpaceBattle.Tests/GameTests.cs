using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Game;
using SpaceBattle.Server.Application;
using Xunit;

namespace SpaceBattle.Tests;

public class GameTests
{
    [Fact]
    public void Game_CreatesOwnScope_WithOwnQueue()
    {
        var parent = new IocScope();
        var item = new GameItem();

        using var game = new SpaceBattle.Server.Application.Game("game-1", item, parent);

        Assert.Equal("game-1", game.Id);
        Assert.Same(item, game.GameItem);
        Assert.NotSame(parent, game.Scope);
        Assert.IsType<CommandQueue>(game.Queue);
        Assert.Same(game.Queue, game.Scope.Resolve("Game.Queue", Array.Empty<object>()));
    }

    [Fact]
    public void Game_Scope_FallsBackToParent()
    {
        var parent = new IocScope();
        parent.Register("GameTests.ParentValue", _ => "parent");

        using var game = new SpaceBattle.Server.Application.Game("game-1", new GameItem(), parent);

        Assert.Equal("parent", game.Scope.Resolve("GameTests.ParentValue", Array.Empty<object>()));
    }

    [Fact]
    public void Game_Registration_DoesNotLeakToParent()
    {
        var parent = new IocScope();
        using (var game = new SpaceBattle.Server.Application.Game("game-1", new GameItem(), parent))
        {
            game.Scope.Register("GameTests.InnerValue", _ => "inner");
            Assert.Equal("inner", game.Scope.Resolve("GameTests.InnerValue", Array.Empty<object>()));
        }

        Assert.Throws<InvalidOperationException>(() => parent.Resolve("GameTests.InnerValue", Array.Empty<object>()));
    }

    [Fact]
    public void Game_InScope_ExecutesCommandInGameScope()
    {
        var parent = Ioc.Resolve<IocScope>("Scopes.Current");
        string? captured = null;
        ICommand scopedCommand;

        using (var game = new SpaceBattle.Server.Application.Game("game-1", new GameItem(), parent))
        {
            game.Scope.Register("GameTests.ScopedValue", _ => "scoped");
            scopedCommand = game.InScope(new ActionCommand(() => captured = Ioc.Resolve<string>("GameTests.ScopedValue")));
        }

        scopedCommand.Execute();

        Assert.Equal("scoped", captured);
    }

    [Fact]
    public void Game_Dispose_IsIdempotent()
    {
        var game = new SpaceBattle.Server.Application.Game("game-1", new GameItem(), new IocScope());

        game.Dispose();
        game.Dispose();
    }

    [Fact]
    public void Game_WithoutScheduler_ExposesJournalAndConfiguration_AndDoesNotConsumeQueue()
    {
        var game = new SpaceBattle.Server.Application.Game("g1", new GameItem(), new IocScope(), startScheduler: false);

        Assert.False(game.IsDisposed);
        Assert.Same(game.Journal, game.Scope.Resolve("Game.Journal", Array.Empty<object>()));

        game.Configure("Custom.Value", 42);
        Assert.Equal(42, game.Scope.Resolve("Custom.Value", Array.Empty<object>()));
        var snapshot = game.ConfigurationSnapshot();
        Assert.Equal(42, snapshot["Custom.Value"]);

        var other = new SpaceBattle.Server.Application.Game("g2", new GameItem(), new IocScope(), startScheduler: false);
        other.LoadConfiguration(snapshot);
        Assert.Equal(42, other.Scope.Resolve("Custom.Value", Array.Empty<object>()));

        var executed = false;
        game.Queue.Receive(new ActionCommand(() => executed = true));
        Assert.Equal(1, game.Queue.Count);
        Assert.False(executed);

        game.Dispose();
        other.Dispose();
        Assert.True(game.IsDisposed);
    }
}
