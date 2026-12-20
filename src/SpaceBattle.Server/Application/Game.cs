using SpaceBattle;
using SpaceBattle.Core;

namespace SpaceBattle.Server.Application;

public class Game : IDisposable
{
    private readonly CommandScheduler _scheduler;
    private readonly object _stateSync = new();
    private readonly HashSet<string> _agents = new(StringComparer.Ordinal);
    private readonly HashSet<string> _acceptedAgents = new(StringComparer.Ordinal);
    private long _currentStep;
    private bool _disposed;

    public string Id { get; }

    public IGameItem GameItem { get; }

    public IocScope Scope { get; }

    public ICommandQueue Queue { get; }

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
        _scheduler.Dispose();
    }
}
