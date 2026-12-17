namespace SpaceBattle.Server.Application;

public class CommandScheduler : IDisposable
{
    private readonly ICommandQueue _queue;
    private readonly object _sync = new();

    private Thread? _workerThread;
    private CancellationTokenSource? _runCts;
    private bool _disposed;

    public event Action<ICommand, Exception>? CommandFailed;

    public CommandScheduler(ICommandQueue queue)
    {
        _queue = queue;
    }

    public void Start()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(CommandScheduler));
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

        if (thread != null && !ReferenceEquals(thread, Thread.CurrentThread))
        {
            thread.Join();
        }

        cts?.Dispose();
    }

    internal bool ExecuteNext()
    {
        if (!_queue.TryTake(out var command))
        {
            return false;
        }

        Execute(command);
        return true;
    }

    private void RunLoop(CancellationToken token)
    {
        try
        {
            while (true)
            {
                ICommand command;

                try
                {
                    command = _queue.Take(token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }

                Execute(command);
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

    private void Execute(ICommand command)
    {
        try
        {
            command.Execute();
        }
        catch (Exception ex)
        {
            foreach (var handler in CommandFailed?.GetInvocationList() ?? Array.Empty<Delegate>())
            {
                try
                {
                    ((Action<ICommand, Exception>)handler)(command, ex);
                }
                catch
                {
                }
            }
        }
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

        if (thread != null && !ReferenceEquals(thread, Thread.CurrentThread))
        {
            thread.Join();
        }

        cts?.Dispose();
    }
}
