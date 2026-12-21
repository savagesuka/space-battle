using System.Collections.Concurrent;
using SpaceBattle.Server.Application.Serialization;

namespace SpaceBattle.Server.Infrastructure;

public sealed class ConnectionHub
{
    private readonly ConcurrentDictionary<string, IConnectionSink> _sinks = new();
    private readonly ConcurrentDictionary<string, string> _lastStatesByGame = new();

    public int ConnectedCount => _sinks.Count;

    public void Register(string clientId, IConnectionSink sink)
    {
        _sinks[clientId] = sink;

        foreach (var state in _lastStatesByGame.Values)
        {
            sink.Send(state);
        }
    }

    public void Unregister(string clientId, IConnectionSink sink)
    {
        if (_sinks.TryGetValue(clientId, out var current) && ReferenceEquals(current, sink))
        {
            _sinks.TryRemove(clientId, out _);
        }
    }

    public void PublishState(string gameId, string json)
    {
        _lastStatesByGame[gameId] = json;

        foreach (var sink in _sinks.Values)
        {
            sink.Send(json);
        }
    }
}
