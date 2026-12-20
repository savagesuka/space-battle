namespace SpaceBattle.Server.Application;

public sealed class GameQuantumScheduler : IDisposable
{
    private readonly object _sync = new();
    private readonly List<QuantumParticipant> _participants;
    private readonly int _commandsPerQuantum;
    private readonly TimeSpan _idleDelay;
    private readonly Action<ICommand> _execute;

    private int _nextIndex;
    private Thread? _workerThread;
    private CancellationTokenSource? _runCts;
    private bool _disposed;

    public Exception? LastError { get; private set; }

    public GameQuantumScheduler(
        IEnumerable<QuantumParticipant>? participants = null,
        int commandsPerQuantum = 10,
        TimeSpan? idleDelay = null,
        Action<ICommand>? execute = null)
    {
        if (commandsPerQuantum <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(commandsPerQuantum));
        }

        _participants = participants?.ToList() ?? new List<QuantumParticipant>();
        _commandsPerQuantum = commandsPerQuantum;
        _idleDelay = idleDelay ?? TimeSpan.FromMilliseconds(50);
        _execute = execute ?? (command => command.Execute());
    }

    public void AddParticipant(QuantumParticipant participant)
    {
        lock (_sync)
        {
            _participants.Add(participant);
        }
    }

    public bool RemoveParticipant(string id)
    {
        lock (_sync)
        {
            var index = _participants.FindIndex(participant => participant.Id == id);

            if (index < 0)
            {
                return false;
            }

            _participants.RemoveAt(index);
            return true;
        }
    }

    public bool RunQuantum()
    {
        var participant = SelectNext();

        if (participant == null)
        {
            return false;
        }

        var executed = 0;

        for (var i = 0; i < _commandsPerQuantum && participant.Queue.TryTake(out var command); i++)
        {
            ExecuteSafely(command);
            executed++;
        }

        if (executed == 0 && participant.IdleCommandFactory != null)
        {
            var idleCommand = participant.IdleCommandFactory();

            if (idleCommand != null)
            {
                ExecuteSafely(idleCommand);
                executed++;
            }
        }

        return executed > 0;
    }

    public void Start()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(GameQuantumScheduler));
            }

            if (_workerThread != null)
            {
                return;
            }

            var cts = new CancellationTokenSource();
            _runCts = cts;
            _workerThread = new Thread(() => RunLoop(cts.Token))
            {
                IsBackground = true,
            };
            _workerThread.Start();
        }
    }

    public void Stop()
    {
        Thread? thread;
        CancellationTokenSource? cts;

        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            cts = _runCts;
            _runCts = null;
            thread = _workerThread;
        }

        cts?.Cancel();
        thread?.Join();
        cts?.Dispose();
    }

    public void Dispose()
    {
        Thread? thread;
        CancellationTokenSource? cts;

        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            cts = _runCts;
            _runCts = null;
            thread = _workerThread;
        }

        cts?.Cancel();
        thread?.Join();
        cts?.Dispose();
    }

    private QuantumParticipant? SelectNext()
    {
        lock (_sync)
        {
            for (var offset = 0; offset < _participants.Count; offset++)
            {
                var index = (_nextIndex + offset) % _participants.Count;
                var candidate = _participants[index];

                if (candidate.IsRunnable())
                {
                    _nextIndex = (index + 1) % _participants.Count;
                    return candidate;
                }
            }

            return null;
        }
    }

    private void ExecuteSafely(ICommand command)
    {
        try
        {
            _execute(command);
        }
        catch (Exception ex)
        {
            LastError = ex;
        }
    }

    private void RunLoop(CancellationToken token)
    {
        try
        {
            while (true)
            {
                RunQuantum();

                if (token.WaitHandle.WaitOne(_idleDelay))
                {
                    return;
                }
            }
        }
        finally
        {
            lock (_sync)
            {
                _workerThread = null;
            }
        }
    }
}
