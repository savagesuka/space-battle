using SpaceBattle;
using SpaceBattle.Core;

namespace SpaceBattle.Server;

public class Game : IDisposable
{
    private readonly IocScope _parentScope;
    private bool _disposed;

    public string Id { get; }

    public IGameItem GameItem { get; }

    public IocScope Scope { get; }

    public Game(string id, IGameItem gameItem)
    {
        Id = id;
        GameItem = gameItem;
        _parentScope = Ioc.Resolve<IocScope>("Scopes.Current");
        Scope = Ioc.Resolve<IocScope>("Scopes.New");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", Scope).Execute();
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
        Ioc.Resolve<ICommand>("Scopes.Current.Set", _parentScope).Execute();
    }
}
