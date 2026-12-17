using SpaceBattle;
using SpaceBattle.Core;

namespace SpaceBattle.Server.Application;

public class Game : IDisposable
{
    private readonly CommandScheduler _scheduler;
    private bool _disposed;

    public string Id { get; }

    public IGameItem GameItem { get; }

    public IocScope Scope { get; }

    public ICommandQueue Queue { get; }

    public Game(string id, IGameItem gameItem, IocScope parentScope)
    {
        Id = id;
        GameItem = gameItem;
        Scope = new IocScope(parentScope);

        Queue = new CommandQueue();
        Scope.Register("Game.Queue", _ => Queue);

        _scheduler = new CommandScheduler(Queue);
        _scheduler.Start();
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
