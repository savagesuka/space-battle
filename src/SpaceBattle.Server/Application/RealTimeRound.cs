namespace SpaceBattle.Server.Application;

public enum RoundOutcome
{
    Completed,
    TimedOut,
}

public sealed class RealTimeRound
{
    private readonly Game _game;
    private readonly IGameStateBroadcaster _broadcaster;
    private readonly int _maxAdvantageTicks;
    private readonly TimeSpan _responseTimeout;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly Func<ICommand?>? _advantageTickFactory;

    private TaskCompletionSource<bool>? _responsesComplete;
    private long _roundStep;

    public string? FirstResponder { get; private set; }

    public int AdvantageTicks { get; private set; }

    public RealTimeRound(
        Game game,
        IGameStateBroadcaster broadcaster,
        IEnumerable<string> agents,
        int maxAdvantageTicks = 10,
        TimeSpan? responseTimeout = null,
        Func<TimeSpan, CancellationToken, Task>? delay = null,
        Func<ICommand?>? advantageTickFactory = null)
    {
        if (maxAdvantageTicks < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxAdvantageTicks));
        }

        _game = game;
        _broadcaster = broadcaster;
        _maxAdvantageTicks = maxAdvantageTicks;
        _responseTimeout = responseTimeout ?? TimeSpan.FromSeconds(5);
        _delay = delay ?? ((timeout, cancellationToken) => Task.Delay(timeout, cancellationToken));
        _advantageTickFactory = advantageTickFactory;

        foreach (var agent in agents)
        {
            game.RegisterAgent(agent);
        }
    }

    public async Task<RoundOutcome> RunRoundAsync(CancellationToken cancellationToken = default)
    {
        var step = _game.CurrentStep;
        _roundStep = step;
        FirstResponder = null;
        AdvantageTicks = 0;
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _responsesComplete = completion;

        _broadcaster.Broadcast(_game.Id, step, _game.GameItem.Snapshot());

        var timeoutTask = _delay(_responseTimeout, cancellationToken);
        var completedTask = await Task.WhenAny(completion.Task, timeoutTask).ConfigureAwait(false);
        _responsesComplete = null;

        if (completedTask == completion.Task)
        {
            _game.AdvanceStep();
            return RoundOutcome.Completed;
        }

        return RoundOutcome.TimedOut;
    }

    public bool SubmitResponse(string playerId, long step)
    {
        if (_responsesComplete == null || step != _roundStep)
        {
            return false;
        }

        if (!_game.TryAcceptStep(playerId, step))
        {
            return false;
        }

        if (FirstResponder == null)
        {
            FirstResponder = playerId;
            GrantAdvantageTicks();
        }

        if (_game.AllAgentsAcceptedStep)
        {
            _responsesComplete.TrySetResult(true);
        }

        return true;
    }

    private void GrantAdvantageTicks()
    {
        if (_advantageTickFactory == null)
        {
            return;
        }

        var executed = 0;

        for (var i = 0; i < _maxAdvantageTicks; i++)
        {
            var command = _advantageTickFactory();

            if (command == null)
            {
                break;
            }

            command.Execute();
            executed++;
        }

        AdvantageTicks = executed;
    }
}
