using SpaceBattle;
using SpaceBattle.Server.Application;

namespace SpaceBattle.Tests;

internal sealed class TestCommandResolver : ICommandResolver
{
    private readonly Dictionary<string, Func<object[], ICommand>> _factories = new();

    public void Register(string key, Func<object[], ICommand> factory)
    {
        _factories[key] = factory;
    }

    public ICommand Resolve(string key, object[] args)
    {
        return _factories[key](args);
    }
}
