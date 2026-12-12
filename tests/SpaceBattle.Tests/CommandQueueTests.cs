using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Server.Application;
using Xunit;

namespace SpaceBattle.Tests;

public class CommandQueueTests
{
    [Fact]
    public void Receive_IncreasesCount_TryTake_DequeuesCommand()
    {
        var queue = new CommandQueue();
        var command = new ActionCommand(() => { });

        queue.Receive(command);

        Assert.Equal(1, queue.Count);
        Assert.True(queue.TryTake(out var taken));
        Assert.Same(command, taken);
        Assert.Equal(0, queue.Count);
    }

    [Fact]
    public void TryTake_OnEmptyQueue_ReturnsFalse()
    {
        var queue = new CommandQueue();

        Assert.False(queue.TryTake(out var taken));
        Assert.Null(taken);
        Assert.Equal(0, queue.Count);
    }

    [Fact]
    public void Remove_RemovesCommandFromQueue()
    {
        var queue = new CommandQueue();
        var first = new ActionCommand(() => { });
        var second = new ActionCommand(() => { });

        queue.Receive(first);
        queue.Receive(second);
        Assert.Equal(2, queue.Count);

        queue.Remove(second);
        Assert.Equal(1, queue.Count);

        Assert.True(queue.TryTake(out var taken));
        Assert.Same(first, taken);
        Assert.Equal(0, queue.Count);
        Assert.False(queue.TryTake(out _));
    }

    [Fact]
    public void Take_ReturnsCommand_AndSkipsRemoved()
    {
        var queue = new CommandQueue();
        var removed = new ActionCommand(() => { });
        var actual = new ActionCommand(() => { });

        queue.Receive(removed);
        queue.Receive(actual);
        queue.Remove(removed);

        var taken = queue.Take(CancellationToken.None);

        Assert.Same(actual, taken);
        Assert.Equal(0, queue.Count);
    }

    [Fact]
    public void Take_WithCancelledToken_Throws()
    {
        var queue = new CommandQueue();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() => queue.Take(cts.Token));
    }

    [Fact]
    public void Queue_UsesReferenceEquality_ForPendingCommands()
    {
        var queue = new CommandQueue();
        var first = new ValueEqualCommand(1);
        var second = new ValueEqualCommand(1);
        Assert.Equal(first, second);

        queue.Receive(first);
        queue.Receive(second);

        Assert.Equal(2, queue.Count);

        queue.Remove(second);
        Assert.Equal(1, queue.Count);

        Assert.True(queue.TryTake(out var taken));
        Assert.Same(first, taken);
        Assert.False(queue.TryTake(out _));
    }

    private sealed class ValueEqualCommand(int id) : ICommand
    {
        public int Id { get; } = id;

        public void Execute()
        {
        }

        public override bool Equals(object? obj)
        {
            return obj is ValueEqualCommand other && other.Id == Id;
        }

        public override int GetHashCode()
        {
            return Id;
        }
    }

    [Fact]
    public void Receive_SameCommandTwice_TakesItOnce()
    {
        var queue = new CommandQueue();
        var command = new ActionCommand(() => { });

        queue.Receive(command);
        queue.Receive(command);

        Assert.True(queue.TryTake(out var taken));
        Assert.Same(command, taken);
        Assert.False(queue.TryTake(out _));
    }

    [Fact]
    public void Queue_IsThreadSafe_UnderConcurrentReceive()
    {
        var queue = new CommandQueue();
        const int producerCount = 4;
        const int commandsPerProducer = 100;

        Parallel.For(0, producerCount, _ =>
        {
            for (var i = 0; i < commandsPerProducer; i++)
            {
                queue.Receive(new ActionCommand(() => { }));
            }
        });

        var takenCount = 0;
        while (queue.TryTake(out _))
        {
            takenCount++;
        }

        Assert.Equal(producerCount * commandsPerProducer, takenCount);
        Assert.Equal(0, queue.Count);
    }
}
