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
}
