using System.Collections.Concurrent;

namespace SpaceBattle.Server.Application;

public class CommandQueue : ICommandQueue, IDisposable
{
    private sealed class QueueEntry
    {
        public QueueEntry(ICommand command, long id)
        {
            Command = command;
            Id = id;
        }

        public ICommand Command { get; }

        public long Id { get; }
    }

    private readonly BlockingCollection<QueueEntry> _entries = new();
    private readonly ConcurrentDictionary<long, QueueEntry> _live = new();
    private long _sequence;

    public int Count => _live.Count;

    public void Receive(ICommand command)
    {
        var entry = new QueueEntry(command, Interlocked.Increment(ref _sequence));
        _live[entry.Id] = entry;

        try
        {
            _entries.Add(entry);
        }
        catch (InvalidOperationException)
        {
            _live.TryRemove(entry.Id, out _);
            throw;
        }
    }

    public bool TryTake(out ICommand command)
    {
        while (_entries.TryTake(out var entry))
        {
            if (_live.TryRemove(entry.Id, out _))
            {
                command = entry.Command;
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
            var entry = _entries.Take(cancellationToken);

            if (_live.TryRemove(entry.Id, out _))
            {
                return entry.Command;
            }
        }
    }

    public void Remove(ICommand command)
    {
        foreach (var pair in _live)
        {
            if (ReferenceEquals(pair.Value.Command, command))
            {
                _live.TryRemove(pair.Key, out _);
            }
        }
    }

    public void Complete()
    {
        _entries.CompleteAdding();
    }

    public void Dispose()
    {
        _entries.Dispose();
    }
}
