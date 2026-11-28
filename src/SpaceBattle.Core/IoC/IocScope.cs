using System.Collections.Concurrent;

namespace SpaceBattle.Core;

public class IocScope
{
    private readonly ConcurrentDictionary<string, Func<object[], object>> _strategies = new();
    private readonly IocScope? _parent;

    public IocScope(IocScope? parent = null)
    {
        _parent = parent;
    }

    public void Register(string key, Func<object[], object> strategy)
    {
        _strategies[key] = strategy;
    }

    public object Resolve(string key, object[] args)
    {
        if (_strategies.TryGetValue(key, out var strategy))
        {
            return strategy(args);
        }

        if (_parent != null)
        {
            return _parent.Resolve(key, args);
        }

        throw new InvalidOperationException($"Dependency '{key}' not registered");
    }
}
