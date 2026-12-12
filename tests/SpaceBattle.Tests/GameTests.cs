using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Game;
using SpaceBattle.Server;
using Xunit;

namespace SpaceBattle.Tests;

public class GameTests
{
    [Fact]
    public void Game_CreatesOwnScope_WithOwnQueue()
    {
        var parent = Ioc.Resolve<IocScope>("Scopes.Current");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", parent).Execute();

        var item = new GameItem();

        using var game = new SpaceBattle.Server.Game("game-1", item);

        Assert.Equal("game-1", game.Id);
        Assert.Same(item, game.GameItem);
        Assert.NotSame(parent, game.Scope);
        Assert.IsType<CommandQueue>(game.Queue);
        Assert.Same(game.Queue, game.Scope.Resolve("Game.Queue", Array.Empty<object>()));
        Assert.Same(parent, Ioc.Resolve<IocScope>("Scopes.Current"));
    }

    [Fact]
    public void Game_Scope_FallsBackToParent()
    {
        var parent = Ioc.Resolve<IocScope>("Scopes.Current");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", parent).Execute();
        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "GameTests.ParentValue",
            (Func<object[], object>)(_ => "parent")
        ).Execute();

        var item = new GameItem();

        using var game = new SpaceBattle.Server.Game("game-1", item);

        Assert.Equal("parent", game.Scope.Resolve("GameTests.ParentValue", Array.Empty<object>()));
    }

    [Fact]
    public void Game_Registration_DoesNotLeakToParent()
    {
        var parent = Ioc.Resolve<IocScope>("Scopes.Current");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", parent).Execute();

        var item = new GameItem();
        using (var game = new SpaceBattle.Server.Game("game-1", item))
        {
            game.Scope.Register("GameTests.InnerValue", _ => "inner");
            Assert.Equal("inner", game.Scope.Resolve("GameTests.InnerValue", Array.Empty<object>()));
        }

        Assert.Throws<InvalidOperationException>(() => Ioc.Resolve<string>("GameTests.InnerValue"));
    }

    [Fact]
    public void Game_InScope_ExecutesCommandInGameScope()
    {
        var parent = Ioc.Resolve<IocScope>("Scopes.Current");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", parent).Execute();

        var item = new GameItem();

        string? captured = null;
        ICommand scopedCommand;
        using (var game = new SpaceBattle.Server.Game("game-1", item))
        {
            game.Scope.Register("GameTests.ScopedValue", _ => "scoped");
            scopedCommand = game.InScope(new ActionCommand(() => captured = Ioc.Resolve<string>("GameTests.ScopedValue")));
        }

        scopedCommand.Execute();

        Assert.Equal("scoped", captured);
        Assert.Same(parent, Ioc.Resolve<IocScope>("Scopes.Current"));
    }

    [Fact]
    public void Game_Dispose_IsIdempotent()
    {
        var parent = Ioc.Resolve<IocScope>("Scopes.Current");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", parent).Execute();

        var game = new SpaceBattle.Server.Game("game-1", new GameItem());
        game.Dispose();
        game.Dispose();

        Assert.Same(parent, Ioc.Resolve<IocScope>("Scopes.Current"));
    }
}
