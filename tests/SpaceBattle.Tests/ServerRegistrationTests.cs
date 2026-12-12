using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Server;
using Xunit;

namespace SpaceBattle.Tests;

public class ServerRegistrationTests
{
    [Fact]
    public void RegisterIoCDependencyGameManager_RegistersManager()
    {
        var parent = Ioc.Resolve<IocScope>("Scopes.Current");
        var child = Ioc.Resolve<IocScope>("Scopes.New");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", child).Execute();

        var manager = new GameManager();
        try
        {
            new RegisterIoCDependencyGameManager(manager).Execute();

            Assert.Same(manager, Ioc.Resolve<GameManager>("Game.Manager"));
            Assert.Same(manager, Ioc.Resolve<GameManager>("Game.Manager"));
        }
        finally
        {
            manager.Dispose();
            Ioc.Resolve<ICommand>("Scopes.Current.Set", parent).Execute();
        }
    }
}
