using System.Collections.Concurrent;
using SpaceBattle;
using SpaceBattle.Core;

namespace SpaceBattle.Server.Application;

public sealed class GameRuntime : IGameStepCoordinator, IDisposable
{
    public sealed class Options
    {
        public int CommandsPerQuantum { get; set; } = 10;

        public TimeSpan IdleDelay { get; set; } = TimeSpan.FromMilliseconds(50);

        public int MaxAdvantageTicks { get; set; } = 10;

        public TimeSpan ResponseTimeout { get; set; } = TimeSpan.FromSeconds(5);

        public Func<TimeSpan, CancellationToken, Task>? Delay { get; set; }
    }

    private readonly GameManager _manager;
    private readonly IGameStateBroadcaster _broadcaster;
    private readonly Options _options;
    private readonly GameQuantumScheduler _scheduler;
    private readonly ConcurrentDictionary<string, GameSession> _sessions = new();
    private readonly CancellationTokenSource _cts = new();
    private bool _disposed;

    public GameRuntime(GameManager manager, IGameStateBroadcaster broadcaster, Options? options = null)
    {
        _manager = manager;
        _broadcaster = broadcaster;
        _options = options ?? new Options();
        _scheduler = new GameQuantumScheduler(
            commandsPerQuantum: _options.CommandsPerQuantum,
            idleDelay: _options.IdleDelay);

        foreach (var game in manager.Games)
        {
            RegisterGame(game);
        }

        manager.GameCreated += RegisterGame;
        _scheduler.Start();
    }

    public void Join(string gameId, string playerId)
    {
        var game = _manager.GetOrCreate(gameId);
        var session = _sessions.GetOrAdd(
            gameId,
            _ => new GameSession(game, _manager, _broadcaster, _options, _cts.Token));

        session.Join(playerId);
    }

    public bool AcceptResponse(string gameId, string playerId, long step)
    {
        return _sessions.TryGetValue(gameId, out var session)
            && session.SubmitResponse(playerId, step);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _manager.GameCreated -= RegisterGame;
        _cts.Cancel();

        foreach (var session in _sessions.Values)
        {
            session.Dispose();
        }

        _scheduler.Dispose();
        _cts.Dispose();
    }

    private void RegisterGame(Game game)
    {
        _scheduler.AddParticipant(new QuantumParticipant(
            game.Id,
            game.Queue,
            idleCommandFactory: () => CreateTickCommand(game),
            isRunnable: () => !game.IsDisposed));
    }

    internal static ICommand CreateTickCommand(Game game)
    {
        return game.InScope(new ActionCommand(() => IncrementTick(game)));
    }

    internal static void IncrementTick(Game game)
    {
        var tick = game.GameItem.HasValue("Tick")
            ? Convert.ToInt64(game.GameItem.GetValue("Tick"))
            : 0L;
        game.GameItem.SetValue("Tick", tick + 1);
    }
}
