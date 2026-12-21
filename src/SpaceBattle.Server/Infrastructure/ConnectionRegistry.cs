namespace SpaceBattle.Server.Infrastructure;

public sealed class ConnectionRegistry
{
    public const int DefaultMaxConnectionsPerClient = 2;

    private readonly object _sync = new();
    private readonly Dictionary<string, int> _counts = new();
    private readonly int _maxConnectionsPerClient;

    public ConnectionRegistry(int maxConnectionsPerClient = DefaultMaxConnectionsPerClient)
    {
        _maxConnectionsPerClient = maxConnectionsPerClient;
    }

    public int TrackedClientCount
    {
        get
        {
            lock (_sync)
            {
                return _counts.Count;
            }
        }
    }

    public bool TryRegister(string? clientId)
    {
        if (clientId == null)
        {
            return true;
        }

        lock (_sync)
        {
            _counts.TryGetValue(clientId, out var current);

            if (current >= _maxConnectionsPerClient)
            {
                return false;
            }

            _counts[clientId] = current + 1;
            return true;
        }
    }

    public void Release(string? clientId)
    {
        if (clientId == null)
        {
            return;
        }

        lock (_sync)
        {
            if (!_counts.TryGetValue(clientId, out var current))
            {
                return;
            }

            if (current <= 1)
            {
                _counts.Remove(clientId);
            }
            else
            {
                _counts[clientId] = current - 1;
            }
        }
    }
}
