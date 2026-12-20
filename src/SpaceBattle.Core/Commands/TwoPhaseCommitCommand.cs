namespace SpaceBattle.Core;

public sealed class TwoPhaseCommitCommand : ICommand
{
    private readonly ICommand _command;
    private readonly string _name;
    private readonly TransactionJournal _journal;
    private readonly IGameItem[] _items;

    public TwoPhaseCommitCommand(
        ICommand command,
        string name,
        TransactionJournal journal,
        params IGameItem[] items)
    {
        _command = command;
        _name = name;
        _journal = journal;
        _items = items;
    }

    public void Execute()
    {
        var record = _journal.Begin(_name, _items);

        try
        {
            _command.Execute();
            _journal.Commit(record.Id);
        }
        catch (Exception original)
        {
            try
            {
                _journal.Rollback(record.Id);
            }
            catch (Exception rollbackError)
            {
                throw new AggregateException(original, rollbackError);
            }

            throw;
        }
    }
}
