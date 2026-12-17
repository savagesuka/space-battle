namespace SpaceBattle.Server.Application;

public class CommandScheduler : IDisposable
{
    private readonly ICommandQueue _queue;
    private readonly CancellationTokenSource _cts = new();
    private readonly object _sync = new();

    private Thread? _workerThread;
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

            _workerThread = new Thread(() => RunLoop(_cts.Token))
            {
                IsBackground = true,
            };
            _workerThread.Start();
        }
    }

    public void Stop()
    {
        Thread? thread;

        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _cts.Cancel();
            thread = _workerThread;
            _workerThread = null;
        }

        thread?.Join();
    }

    public bool ExecuteNext()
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

    private void Execute(ICommand command)
    {
        try
        {
            command.Execute();
        }
        catch (Exception ex)
        {
            CommandFailed?.Invoke(command, ex);
        }
    }

    public void Dispose()
    {
        Thread? thread;

        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _cts.Cancel();
            thread = _workerThread;
            _workerThread = null;
        }

        thread?.Join();
        _cts.Dispose();
    }
}
