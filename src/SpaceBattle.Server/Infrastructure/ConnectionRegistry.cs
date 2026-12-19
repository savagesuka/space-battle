using System.Collections.Concurrent;

namespace SpaceBattle.Server.Infrastructure;

public sealed class ConnectionRegistry
{
    public const int DefaultMaxConnectionsPerClient = 2;

    private readonly ConcurrentDictionary<string, int> _counts = new();
    private readonly int _maxConnectionsPerClient;

    public ConnectionRegistry(int maxConnectionsPerClient = DefaultMaxConnectionsPerClient)
    {
        _maxConnectionsPerClient = maxConnectionsPerClient;
    }

    public bool TryRegister(string? clientId)
    {
        if (clientId == null)
        {
            return true;
        }

        var count = _counts.AddOrUpdate(clientId, 1, static (_, current) => current + 1);

        if (count > _maxConnectionsPerClient)
        {
            _counts.AddOrUpdate(clientId, -1, static (_, current) => current - 1);
            return false;
        }

        return true;
    }

    public void Release(string? clientId)
    {
        if (clientId != null)
        {
            _counts.AddOrUpdate(clientId, -1, static (_, current) => current - 1);
        }
    }
}
