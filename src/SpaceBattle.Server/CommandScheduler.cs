namespace SpaceBattle.Server;

public class CommandScheduler : IDisposable
{
    private readonly ICommandQueue _queue;
    private readonly CancellationTokenSource _cts = new();

    private Thread? _workerThread;
    private bool _disposed;

    public event Action<ICommand, Exception>? CommandFailed;

    public CommandScheduler(ICommandQueue queue)
    {
        _queue = queue;
    }

    public void Start()
    {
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

    public void Stop()
    {
        _cts.Cancel();
        _workerThread?.Join();
        _workerThread = null;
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
        while (!token.IsCancellationRequested)
        {
            if (!ExecuteNext())
            {
                WaitHandle.WaitAny([token.WaitHandle], 10);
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
            CommandFailed?.Invoke(command, ex);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Stop();
        _cts.Dispose();
    }
}
