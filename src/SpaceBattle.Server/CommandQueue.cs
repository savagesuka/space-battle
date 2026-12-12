namespace SpaceBattle.Server;

public class CommandQueue : ICommandQueue
{
    private readonly Queue<ICommand> _queue = new();
    private readonly HashSet<ICommand> _pending = new(ReferenceEqualityComparer.Instance);
    private readonly object _lock = new();

    public int Count
    {
        get
        {
            lock (_lock)
            {
                return _pending.Count;
            }
        }
    }

    public void Receive(ICommand command)
    {
        lock (_lock)
        {
            _pending.Add(command);
            _queue.Enqueue(command);
        }
    }

    public bool TryTake(out ICommand command)
    {
        lock (_lock)
        {
            while (_queue.Count > 0)
            {
                var item = _queue.Dequeue();
                if (_pending.Remove(item))
                {
                    command = item;
                    return true;
                }
            }
        }

        command = null!;
        return false;
    }

    public void Remove(ICommand command)
    {
        lock (_lock)
        {
            _pending.Remove(command);
        }
    }
}
