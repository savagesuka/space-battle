using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Server;
using Xunit;

namespace SpaceBattle.Tests;

public class ServerRegistrationTests
{
    [Fact]
    public void RegisterIoCDependencyGameQueue_RegistersQueue()
    {
        var parent = Ioc.Resolve<IocScope>("Scopes.Current");
        var child = Ioc.Resolve<IocScope>("Scopes.New");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", child).Execute();

        new RegisterIoCDependencyGameQueue().Execute();

        var queue = Ioc.Resolve<ICommandQueue>("Game.Queue");
        Assert.IsType<CommandQueue>(queue);
        Assert.Same(queue, Ioc.Resolve<ICommandReceiver>("Game.Queue"));

        Ioc.Resolve<ICommand>("Scopes.Current.Set", parent).Execute();
    }

    [Fact]
    public void RegisterIoCDependencyGameManager_RegistersManager()
    {
        var parent = Ioc.Resolve<IocScope>("Scopes.Current");
        var child = Ioc.Resolve<IocScope>("Scopes.New");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", child).Execute();

        var manager = new GameManager();
        new RegisterIoCDependencyGameManager(manager).Execute();

        Assert.Same(manager, Ioc.Resolve<GameManager>("Game.Manager"));
        Assert.Same(manager, Ioc.Resolve<GameManager>("Game.Manager"));

        Ioc.Resolve<ICommand>("Scopes.Current.Set", parent).Execute();
    }
}
