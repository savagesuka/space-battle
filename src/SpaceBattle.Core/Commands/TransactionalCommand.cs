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
            for (var i = 0; i < _items.Length; i++)
            {
                Restore(_items[i], backups[i], original);
            }

            throw;
        }
    }

    private static void Restore(IGameItem item, IReadOnlyDictionary<string, object> backup, Exception original)
    {
        try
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
        catch (Exception restoreError)
        {
            throw new AggregateException(original, restoreError);
        }
    }
}
