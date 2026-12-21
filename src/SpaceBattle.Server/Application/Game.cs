using System.Collections.Concurrent;
using SpaceBattle;
using SpaceBattle.Core;

namespace SpaceBattle.Server.Application;

public class Game : IDisposable
{
    private readonly CommandScheduler? _scheduler;
    private readonly object _stateSync = new();
    private readonly HashSet<string> _agents = new(StringComparer.Ordinal);
    private readonly HashSet<string> _acceptedAgents = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, object> _configuration = new();
    private long _currentStep;
    private bool _disposed;

    public string Id { get; }

    public IGameItem GameItem { get; }

    public IocScope Scope { get; }

    public ICommandQueue Queue { get; }

    public TransactionJournal Journal { get; }

    public bool IsDisposed => _disposed;

    public long CurrentStep
    {
        get
        {
            lock (_stateSync)
            {
                return _currentStep;
            }
        }
    }

    public IReadOnlyCollection<string> Agents
    {
        get
        {
            lock (_stateSync)
            {
                return _agents.ToArray();
            }
        }
    }

    public bool AllAgentsAcceptedStep
    {
        get
        {
            lock (_stateSync)
            {
                return _agents.Count > 0 && _agents.IsSubsetOf(_acceptedAgents);
            }
        }
    }

    public Game(string id, IGameItem gameItem, IocScope parentScope, bool startScheduler = true)
    {
        Id = id;
        GameItem = gameItem;
        Scope = new IocScope(parentScope);

        Queue = new CommandQueue();
        Scope.Register("Game.Queue", _ => Queue);

        Journal = new TransactionJournal();
        Scope.Register("Game.Journal", _ => Journal);

        if (startScheduler)
        {
            _scheduler = new CommandScheduler(Queue);
            _scheduler.Start();
        }
    }

    public ICommand InScope(ICommand command)
    {
        return new InSeparateScopeCommand(command, Scope);
    }

    public void Configure(string key, object value)
    {
        _configuration[key] = value;
        Scope.Register(key, _ => value);
    }

    public IReadOnlyDictionary<string, object> ConfigurationSnapshot()
    {
        return new Dictionary<string, object>(_configuration);
    }

    public void LoadConfiguration(IReadOnlyDictionary<string, object> configuration)
    {
        foreach (var pair in configuration)
        {
            Configure(pair.Key, pair.Value);
        }
    }

    public void RegisterAgent(string playerId)
    {
        lock (_stateSync)
        {
            _agents.Add(playerId);
        }
    }

    public bool TryAcceptStep(string playerId, long step)
    {
        lock (_stateSync)
        {
            if (step != _currentStep)
            {
                return false;
            }

            if (!_agents.Contains(playerId))
            {
                return false;
            }

            return _acceptedAgents.Add(playerId);
        }
    }

    public void AdvanceStep()
    {
        lock (_stateSync)
        {
            _currentStep++;
            _acceptedAgents.Clear();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _scheduler?.Dispose();
    }
}
