using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Server.Application;
using Xunit;

namespace SpaceBattle.Tests;

public class CommandQueueStrictSemanticsTests
{
    [Fact]
    public void ReceiveRemoveReceive_PreservesFifoOrderAcrossCommands()
    {
        var queue = new CommandQueue();
        var first = new ActionCommand(() => { });
        var second = new ActionCommand(() => { });

        queue.Receive(first);
        queue.Remove(first);
        queue.Receive(second);
        queue.Receive(first);

        Assert.True(queue.TryTake(out var takenSecond));
        Assert.Same(second, takenSecond);
        Assert.True(queue.TryTake(out var takenFirst));
        Assert.Same(first, takenFirst);
        Assert.False(queue.TryTake(out _));
    }

    [Fact]
    public void RemovedEntry_ReReceivedSameCommand_IsLiveAgain()
    {
        var queue = new CommandQueue();
        var command = new ActionCommand(() => { });

        queue.Receive(command);
        queue.Remove(command);
        queue.Receive(command);

        Assert.Equal(1, queue.Count);

        Assert.Same(command, queue.Take(CancellationToken.None));
        Assert.Equal(0, queue.Count);
        Assert.False(queue.TryTake(out _));
    }

    [Fact]
    public void Complete_ThenReceive_ThrowsAndKeepsCount()
    {
        var queue = new CommandQueue();
        queue.Receive(new ActionCommand(() => { }));

        queue.Complete();

        Assert.Throws<InvalidOperationException>(() => queue.Receive(new ActionCommand(() => { })));
        Assert.Equal(1, queue.Count);
    }

    [Fact]
    public void Complete_ThenDrain_ReturnsLiveEntries_TakeThrowsWhenEmptyCompleted()
    {
        var queue = new CommandQueue();
        var first = new ActionCommand(() => { });
        var second = new ActionCommand(() => { });
        queue.Receive(first);
        queue.Receive(second);

        queue.Complete();

        Assert.True(queue.TryTake(out var takenFirst));
        Assert.Same(first, takenFirst);
        Assert.True(queue.TryTake(out var takenSecond));
        Assert.Same(second, takenSecond);
        Assert.False(queue.TryTake(out _));
        Assert.Throws<InvalidOperationException>(() => queue.Take(CancellationToken.None));
    }

    [Fact]
    public void Dispose_IsIdempotent()
    {
        var queue = new CommandQueue();
        queue.Receive(new ActionCommand(() => { }));

        queue.Complete();

        while (queue.TryTake(out _))
        {
        }

        queue.Dispose();
        queue.Dispose();
    }

    [Fact]
    public void RemovedEntries_AreNotReturned_AndDrainLeavesCountZero()
    {
        var queue = new CommandQueue();
        var commands = Enumerable.Range(0, 100).Select(_ => new ActionCommand(() => { })).ToArray();

        foreach (var command in commands)
        {
            queue.Receive(command);
        }

        foreach (var command in commands)
        {
            queue.Remove(command);
        }

        Assert.Equal(0, queue.Count);

        while (queue.TryTake(out _))
        {
        }

        Assert.Equal(0, queue.Count);
    }
}
