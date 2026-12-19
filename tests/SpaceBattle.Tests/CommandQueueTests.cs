using System.Collections.Concurrent;
using System.Diagnostics;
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
    public void Receive_SameCommandTwice_EnqueuesTwoEntries()
    {
        var queue = new CommandQueue();
        var command = new ActionCommand(() => { });

        queue.Receive(command);
        queue.Receive(command);

        Assert.Equal(2, queue.Count);
        Assert.True(queue.TryTake(out var first));
        Assert.Same(command, first);
        Assert.True(queue.TryTake(out var second));
        Assert.Same(command, second);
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

    private const int Producers = 4;
    private const int Consumers = 4;
    private const int CommandsPerProducer = 250;
    private const int TotalCommands = Producers * CommandsPerProducer;
    private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(30);

    [Fact]
    public void TryTake_ReturnsCommandsInFifoOrder()
    {
        var queue = new CommandQueue();
        var first = new ActionCommand(() => { });
        var second = new ActionCommand(() => { });
        var third = new ActionCommand(() => { });

        queue.Receive(first);
        queue.Receive(second);
        queue.Receive(third);

        Assert.True(queue.TryTake(out var takenFirst));
        Assert.Same(first, takenFirst);
        Assert.True(queue.TryTake(out var takenSecond));
        Assert.Same(second, takenSecond);
        Assert.True(queue.TryTake(out var takenThird));
        Assert.Same(third, takenThird);
        Assert.False(queue.TryTake(out _));
    }

    [Fact]
    public async Task Take_BlocksUntilCommandIsReceived()
    {
        var queue = new CommandQueue();
        var command = new ActionCommand(() => { });
        var task = Task.Run(() => queue.Take(CancellationToken.None));

        queue.Receive(command);

        Assert.Same(command, await task.WaitAsync(TimeLimit));
    }

    [Fact]
    public async Task Take_CancellationWhileBlocked_ThrowsOperationCanceledException()
    {
        var queue = new CommandQueue();
        using var cts = new CancellationTokenSource();
        var task = Task.Run(() => queue.Take(cts.Token));

        cts.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() => task.WaitAsync(TimeLimit));
    }

    [Fact]
    public async Task ConcurrentProducersAndConsumers_NeitherLoseNorDuplicateCommands()
    {
        var queue = new CommandQueue();
        var taken = new ConcurrentQueue<ICommand>();
        var takenCount = 0;
        var producersDone = 0;
        var deadline = Stopwatch.StartNew();

        var producers = Enumerable.Range(0, Producers).Select(_ => Task.Run(() =>
        {
            for (var i = 0; i < CommandsPerProducer; i++)
            {
                queue.Receive(new ActionCommand(() => { }));
            }

            Interlocked.Increment(ref producersDone);
        })).ToArray();

        var consumers = Enumerable.Range(0, Consumers).Select(_ => Task.Run(() =>
        {
            while (takenCount < TotalCommands && deadline.Elapsed < TimeLimit)
            {
                if (queue.TryTake(out var command))
                {
                    taken.Enqueue(command);
                    Interlocked.Increment(ref takenCount);
                }
            }
        })).ToArray();

        await Task.WhenAll(producers.Concat(consumers));

        Assert.Equal(TotalCommands, takenCount);
        Assert.Equal(TotalCommands, taken.Count);
        Assert.Equal(TotalCommands, new HashSet<ICommand>(taken, ReferenceEqualityComparer.Instance).Count);
        Assert.Equal(0, queue.Count);
    }

    [Fact]
    public async Task ConcurrentRemoveAndTake_KeepsEveryNonRemovedCommandAvailable()
    {
        var queue = new CommandQueue();
        var commands = Enumerable.Range(0, TotalCommands).Select(_ => (ICommand)new ActionCommand(() => { })).ToArray();

        foreach (var command in commands)
        {
            queue.Receive(command);
        }

        var taken = new ConcurrentQueue<ICommand>();
        var takers = Enumerable.Range(0, Consumers).Select(_ => Task.Run(() =>
        {
            while (queue.TryTake(out var command))
            {
                taken.Enqueue(command);
            }
        })).ToArray();

        var removers = commands.Where((command, index) => index % 2 == 0)
            .Select(command => Task.Run(() => queue.Remove(command)))
            .ToArray();

        await Task.WhenAll(takers.Concat(removers));

        while (queue.TryTake(out var leftover))
        {
            taken.Enqueue(leftover);
        }

        var takenSet = new HashSet<ICommand>(taken, ReferenceEqualityComparer.Instance);
        var nonRemoved = commands.Where((_, index) => index % 2 != 0).ToArray();

        Assert.Equal(taken.Count, takenSet.Count);
        Assert.All(nonRemoved, command => Assert.Contains(command, takenSet));
        Assert.Equal(0, queue.Count);
    }
}
