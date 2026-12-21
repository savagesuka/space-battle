namespace SpaceBattle.Server.Application;

internal sealed class GameSession : IDisposable
{
    private readonly Game _game;
    private readonly GameManager _manager;
    private readonly IGameStateBroadcaster _broadcaster;
    private readonly GameRuntime.Options _options;
    private readonly CancellationTokenSource _cts;
    private readonly object _sync = new();

    private RealTimeRound? _round;
    private Task? _loop;
    private bool _started;
    private bool _disposed;

    public GameSession(
        Game game,
        GameManager manager,
        IGameStateBroadcaster broadcaster,
        GameRuntime.Options options,
        CancellationToken runtimeToken)
    {
        _game = game;
        _manager = manager;
        _broadcaster = broadcaster;
        _options = options;
        _cts = CancellationTokenSource.CreateLinkedTokenSource(runtimeToken);
    }

    public void Join(string playerId)
    {
        lock (_sync)
        {
            _game.RegisterAgent(playerId);

            if (!_started)
            {
                _started = true;
                _loop = Task.Run(RunLoopAsync);
            }
        }
    }

    public bool SubmitResponse(string playerId, long step)
    {
        RealTimeRound? round;

        lock (_sync)
        {
            round = _round;
        }

        return round != null && round.SubmitResponse(playerId, step);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _cts.Cancel();
    }

    private async Task RunLoopAsync()
    {
        while (true)
        {
            var agents = _game.Agents.ToList();
            var round = new RealTimeRound(
                _game,
                _broadcaster,
                agents,
                _options.MaxAdvantageTicks,
                _options.ResponseTimeout,
                _options.Delay,
                () => GameRuntime.CreateTickCommand(_game));

            lock (_sync)
            {
                _round = round;
            }

            var outcome = await round.RunRoundAsync(_cts.Token).ConfigureAwait(false);

            lock (_sync)
            {
                _round = null;
            }

            if (_cts.IsCancellationRequested)
            {
                return;
            }

            if (outcome == RoundOutcome.TimedOut)
            {
                _manager.StopGame(_game.Id);
                return;
            }
        }
    }
}
