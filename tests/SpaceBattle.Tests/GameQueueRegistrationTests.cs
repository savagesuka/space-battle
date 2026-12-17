using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Server;
using Xunit;

namespace SpaceBattle.Tests;

public class GameQueueRegistrationTests
{
    public GameQueueRegistrationTests()
    {
        var scope = Ioc.Resolve<IocScope>("Scopes.New");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", scope).Execute();
    }

    [Fact]
    public void RegisterGameQueue_ResolvesCommandQueue()
    {
        new RegisterIoCDependencyGameQueue().Execute();

        var queue = Ioc.Resolve<ICommandQueue>("Game.Queue");

        Assert.IsType<CommandQueue>(queue);
    }

    [Fact]
    public void RegisterGameQueue_ReturnsSameInstanceOnEveryResolve()
    {
        new RegisterIoCDependencyGameQueue().Execute();

        var first = Ioc.Resolve<ICommandQueue>("Game.Queue");
        var second = Ioc.Resolve<ICommandQueue>("Game.Queue");

        Assert.Same(first, second);
    }

    [Fact]
    public void RegisteredQueue_ReceivesAndTakesCommands()
    {
        new RegisterIoCDependencyGameQueue().Execute();
        var queue = Ioc.Resolve<ICommandQueue>("Game.Queue");
        var command = new ActionCommand(() => { });

        queue.Receive(command);

        Assert.Equal(1, queue.Count);
        Assert.True(queue.TryTake(out var taken));
        Assert.Same(command, taken);
        Assert.Equal(0, queue.Count);
    }
}
