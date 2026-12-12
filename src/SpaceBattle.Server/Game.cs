using SpaceBattle;
using SpaceBattle.Core;

namespace SpaceBattle.Server;

public class Game : IDisposable
{
    private readonly CommandScheduler _scheduler;
    private bool _disposed;

    public string Id { get; }

    public IGameItem GameItem { get; }

    public IocScope Scope { get; }

    public ICommandQueue Queue { get; }

    public Game(string id, IGameItem gameItem)
    {
        Id = id;
        GameItem = gameItem;

        var parentScope = Ioc.Resolve<IocScope>("Scopes.Current");
        Scope = Ioc.Resolve<IocScope>("Scopes.New");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", Scope).Execute();

        try
        {
            Queue = new CommandQueue();
            Scope.Register("Game.Queue", _ => Queue);

            _scheduler = new CommandScheduler(Queue);
            _scheduler.Start();
        }
        finally
        {
            Ioc.Resolve<ICommand>("Scopes.Current.Set", parentScope).Execute();
        }
    }

    public ICommand InScope(ICommand command)
    {
        return new InSeparateScopeCommand(command, Scope);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _scheduler.Dispose();
    }
}
