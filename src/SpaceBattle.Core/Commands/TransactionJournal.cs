using System.Collections.Concurrent;
using SpaceBattle;

namespace SpaceBattle.Core;

public enum TransactionState
{
    Prepared,
    Committed,
    RolledBack,
}

public sealed class TransactionRecord
{
    private TransactionRecord(
        Guid id,
        string name,
        IGameItem[] items,
        IReadOnlyDictionary<string, object>[] backups,
        TransactionState state)
    {
        Id = id;
        Name = name;
        Items = items;
        Backups = backups;
        State = state;
    }

    public Guid Id { get; }

    public string Name { get; }

    public TransactionState State { get; internal set; }

    public IReadOnlyList<IGameItem> Items { get; }

    public IReadOnlyList<IReadOnlyDictionary<string, object>> Backups { get; }

    internal static TransactionRecord Create(string name, IGameItem[] items)
    {
        var backups = items.Select(item => item.Snapshot()).ToArray();
        return new TransactionRecord(Guid.NewGuid(), name, items, backups, TransactionState.Prepared);
    }
}

public sealed class TransactionJournal
{
    private readonly ConcurrentDictionary<Guid, TransactionRecord> _records = new();

    public IReadOnlyCollection<TransactionRecord> Records => _records.Values.ToList();

    public TransactionRecord Begin(string name, params IGameItem[] items)
    {
        var record = TransactionRecord.Create(name, items);
        _records[record.Id] = record;
        return record;
    }

    public TransactionRecord Get(Guid id)
    {
        return _records.TryGetValue(id, out var record)
            ? record
            : throw new KeyNotFoundException($"Transaction '{id}' not found.");
    }

    public void Commit(Guid id)
    {
        var record = Get(id);

        if (record.State != TransactionState.Prepared)
        {
            throw new InvalidOperationException($"Transaction '{id}' is not prepared (state: {record.State}).");
        }

        record.State = TransactionState.Committed;
    }

    public void Rollback(Guid id)
    {
        var record = Get(id);

        if (record.State != TransactionState.Prepared)
        {
            throw new InvalidOperationException($"Transaction '{id}' cannot be rolled back (state: {record.State}).");
        }

        RestoreAll(record);
        record.State = TransactionState.RolledBack;
    }

    public int RecoverPrepared()
    {
        var recovered = 0;

        foreach (var record in _records.Values
                     .OrderBy(record => record.Id)
                     .Where(record => record.State == TransactionState.Prepared)
                     .ToList())
        {
            RestoreAll(record);
            record.State = TransactionState.RolledBack;
            recovered++;
        }

        return recovered;
    }

    private static void RestoreAll(TransactionRecord record)
    {
        List<Exception>? errors = null;

        for (var i = 0; i < record.Items.Count; i++)
        {
            try
            {
                Restore(record.Items[i], record.Backups[i]);
            }
            catch (Exception restoreError)
            {
                (errors ??= new List<Exception>()).Add(restoreError);
            }
        }

        if (errors != null)
        {
            throw new AggregateException(errors);
        }
    }

    private static void Restore(IGameItem item, IReadOnlyDictionary<string, object> backup)
    {
        var current = item.Snapshot();

        foreach (var key in current.Keys)
        {
            if (!backup.ContainsKey(key))
            {
                item.RemoveValue(key);
            }
        }

        foreach (var pair in backup)
        {
            item.SetValue(pair.Key, pair.Value);
        }
    }
}
