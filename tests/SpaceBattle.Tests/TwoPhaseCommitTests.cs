using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Game;
using Xunit;

namespace SpaceBattle.Tests;

public class TwoPhaseCommitTests
{
    private sealed class RollbackFailingItem : IGameItem
    {
        public object GetValue(string key) => throw new NotSupportedException();

        public void SetValue(string key, object value) => throw new NotSupportedException("restore broken");

        public bool HasValue(string key) => true;

        public void RemoveValue(string key) => throw new NotSupportedException();

        public IReadOnlyDictionary<string, object> Snapshot() => new Dictionary<string, object> { ["A"] = 1 };
    }

    [Fact]
    public void TwoPhaseCommit_OnSuccess_CommitsCommandAndJournalRecord()
    {
        var item = new GameItem();
        item.SetValue("A", 1);
        var journal = new TransactionJournal();
        var command = new TwoPhaseCommitCommand(
            new ActionCommand(() => item.SetValue("A", 2)),
            "change-a",
            journal,
            item);

        command.Execute();

        var record = Assert.Single(journal.Records);
        Assert.Equal("change-a", record.Name);
        Assert.Equal(TransactionState.Committed, record.State);
        Assert.Same(item, Assert.Single(record.Items));
        Assert.Equal(1, Assert.Single(record.Backups)["A"]);
        Assert.Equal(2, item.GetValue("A"));
    }

    [Fact]
    public void TwoPhaseCommit_OnCommandFailure_RollsBackState_AndMarksRolledBack()
    {
        var item = new GameItem();
        item.SetValue("A", 1);
        var journal = new TransactionJournal();
        var command = new TwoPhaseCommitCommand(
            new ActionCommand(() =>
            {
                item.SetValue("A", 100);
                item.SetValue("Extra", 5);
                throw new InvalidOperationException("boom");
            }),
            "failing",
            journal,
            item);

        var error = Assert.Throws<InvalidOperationException>(command.Execute);

        Assert.Equal("boom", error.Message);
        Assert.Equal(1, item.GetValue("A"));
        Assert.False(item.HasValue("Extra"));
        Assert.Equal(TransactionState.RolledBack, Assert.Single(journal.Records).State);
    }

    [Fact]
    public void TwoPhaseCommit_OnRollbackFailure_ThrowsAggregateWithOriginalAndRollbackErrors()
    {
        var journal = new TransactionJournal();
        var original = new InvalidOperationException("original");
        var command = new TwoPhaseCommitCommand(
            new ActionCommand(() => throw original),
            "broken",
            journal,
            new RollbackFailingItem());

        var aggregate = Assert.Throws<AggregateException>(command.Execute);

        Assert.Contains(original, aggregate.InnerExceptions);
        Assert.Contains(aggregate.InnerExceptions, ex => ex is AggregateException);
        Assert.Equal(TransactionState.Prepared, Assert.Single(journal.Records).State);
    }

    [Fact]
    public void Journal_Get_UnknownId_Throws()
    {
        var journal = new TransactionJournal();
        var id = Guid.NewGuid();

        Assert.Throws<KeyNotFoundException>(() => journal.Get(id));
    }

    [Fact]
    public void Journal_Commit_AndRollback_RejectMissingOrNonPreparedTransactions()
    {
        var journal = new TransactionJournal();
        var item = new GameItem();
        item.SetValue("A", 1);
        var missingId = Guid.NewGuid();

        Assert.Throws<KeyNotFoundException>(() => journal.Commit(missingId));
        Assert.Throws<KeyNotFoundException>(() => journal.Rollback(missingId));

        var committed = journal.Begin("committed", item);
        journal.Commit(committed.Id);
        Assert.Throws<InvalidOperationException>(() => journal.Commit(committed.Id));
        Assert.Throws<InvalidOperationException>(() => journal.Rollback(committed.Id));

        var rolledBack = journal.Begin("rolled-back", item);
        journal.Rollback(rolledBack.Id);
        Assert.Throws<InvalidOperationException>(() => journal.Rollback(rolledBack.Id));
    }

    [Fact]
    public void Journal_Rollback_ReportsAllRestoreErrors()
    {
        var journal = new TransactionJournal();
        var record = journal.Begin("broken", new RollbackFailingItem(), new RollbackFailingItem());

        var aggregate = Assert.Throws<AggregateException>(() => journal.Rollback(record.Id));

        Assert.Equal(2, aggregate.InnerExceptions.Count);
        Assert.All(aggregate.InnerExceptions, ex => Assert.IsType<NotSupportedException>(ex));
    }

    [Fact]
    public void Journal_RecoverPrepared_RestoresOnlyPreparedTransactions()
    {
        var journal = new TransactionJournal();
        var firstItem = new GameItem();
        firstItem.SetValue("A", 1);
        var secondItem = new GameItem();
        secondItem.SetValue("A", 10);

        var first = journal.Begin("first", firstItem);
        firstItem.SetValue("A", 2);
        firstItem.SetValue("Extra", 3);

        var committed = journal.Begin("committed", secondItem);
        journal.Commit(committed.Id);
        secondItem.SetValue("A", 20);

        var third = journal.Begin("third", new GameItem());
        third.Items[0].SetValue("A", 30);

        var recovered = journal.RecoverPrepared();

        Assert.Equal(2, recovered);
        Assert.Equal(1, firstItem.GetValue("A"));
        Assert.False(firstItem.HasValue("Extra"));
        Assert.Equal(20, secondItem.GetValue("A"));
        Assert.Equal(TransactionState.RolledBack, first.State);
        Assert.Equal(TransactionState.Committed, committed.State);
        Assert.Equal(TransactionState.RolledBack, third.State);
        Assert.Equal(0, journal.RecoverPrepared());
        Assert.Equal(3, journal.Records.Count);
    }
}
