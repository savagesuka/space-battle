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
    private readonly ConcurrentDictionary<ICommand, ConcurrentDictionary<long, byte>> _liveIdsByCommand = new(ReferenceEqualityComparer.Instance);
    private long _sequence;

    public int Count => _liveIdsByCommand.Values.Sum(ids => ids.Count);

    public void Receive(ICommand command)
    {
        var entry = new QueueEntry(command, Interlocked.Increment(ref _sequence));
        var ids = _liveIdsByCommand.GetOrAdd(command, _ => new ConcurrentDictionary<long, byte>());
        ids.TryAdd(entry.Id, 0);

        try
        {
            _entries.Add(entry);
        }
        catch (InvalidOperationException)
        {
            ids.TryRemove(entry.Id, out _);
            throw;
        }
    }

    public bool TryTake(out ICommand command)
    {
        while (_entries.TryTake(out var entry))
        {
            if (_liveIdsByCommand[entry.Command].TryRemove(entry.Id, out _))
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

            if (_liveIdsByCommand[entry.Command].TryRemove(entry.Id, out _))
            {
                return entry.Command;
            }
        }
    }

    public void Remove(ICommand command)
    {
        if (_liveIdsByCommand.TryGetValue(command, out var ids))
        {
            ids.Clear();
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
