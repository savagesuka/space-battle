using SpaceBattle;

namespace SpaceBattle.Core;

public class TransactionalCommand : ICommand
{
    private readonly ICommand _command;
    private readonly IGameItem[] _items;

    public TransactionalCommand(ICommand command, params IGameItem[] items)
    {
        _command = command;
        _items = items;
    }

    public void Execute()
    {
        var backups = _items.Select(item => item.Snapshot()).ToArray();

        try
        {
            _command.Execute();
        }
        catch (Exception original)
        {
            RestoreAll(backups, original);
            throw;
        }
    }

    private void RestoreAll(IReadOnlyDictionary<string, object>[] backups, Exception original)
    {
        List<Exception>? restoreErrors = null;

        for (var i = 0; i < _items.Length; i++)
        {
            try
            {
                Restore(_items[i], backups[i]);
            }
            catch (Exception restoreError)
            {
                (restoreErrors ??= new List<Exception>()).Add(restoreError);
            }
        }

        if (restoreErrors != null)
        {
            restoreErrors.Insert(0, original);
            throw new AggregateException(restoreErrors);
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
