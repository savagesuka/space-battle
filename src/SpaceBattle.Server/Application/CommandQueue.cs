using System.Collections.Concurrent;

namespace SpaceBattle.Server.Application;

public class CommandQueue : ICommandQueue
{
    private readonly BlockingCollection<ICommand> _commands = new();
    private readonly ConcurrentDictionary<ICommand, byte> _pending = new(ReferenceEqualityComparer.Instance);

    public int Count => _pending.Count;

    public void Receive(ICommand command)
    {
        if (_pending.TryAdd(command, 0))
        {
            _commands.Add(command);
        }
    }

    public bool TryTake(out ICommand command)
    {
        while (_commands.TryTake(out var item))
        {
            if (_pending.TryRemove(item, out _))
            {
                command = item;
                return true;
            }
        }

        command = null!;
        return false;
    }

    public ICommand Take(CancellationToken cancellationToken)
    {
        while (true)
        {
            var item = _commands.Take(cancellationToken);

            if (_pending.TryRemove(item, out _))
            {
                return item;
            }
        }
    }

    public void Remove(ICommand command)
    {
        _pending.TryRemove(command, out _);
    }
}
