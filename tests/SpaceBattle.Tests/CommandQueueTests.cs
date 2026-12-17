using System.Collections.Concurrent;
using System.Diagnostics;
using SpaceBattle;
using SpaceBattle.Server;
using Xunit;

namespace SpaceBattle.Tests;

public class CommandQueueTests
{
    private const int Producers = 4;
    private const int Consumers = 4;
    private const int CommandsPerProducer = 250;
    private const int TotalCommands = Producers * CommandsPerProducer;
    private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(30);

    private sealed class StubCommand : ICommand
    {
        public void Execute()
        {
        }
    }

    [Fact]
    public void TryTake_EmptyQueue_ReturnsFalse()
    {
        var queue = new CommandQueue();

        Assert.False(queue.TryTake(out var command));
        Assert.Null(command);
    }

    [Fact]
    public void TryTake_ReturnsCommandsInFifoOrder()
    {
        var queue = new CommandQueue();
        var first = new StubCommand();
        var second = new StubCommand();
        var third = new StubCommand();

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
    public void TryTake_SkipsRemovedCommand()
    {
        var queue = new CommandQueue();
        var removed = new StubCommand();
        var kept = new StubCommand();

        queue.Receive(removed);
        queue.Receive(kept);
        queue.Remove(removed);

        Assert.True(queue.TryTake(out var taken));
        Assert.Same(kept, taken);
        Assert.False(queue.TryTake(out _));
    }

    [Fact]
    public void Count_ReflectsReceiveRemoveAndTake()
    {
        var queue = new CommandQueue();
        var first = new StubCommand();
        var second = new StubCommand();

        Assert.Equal(0, queue.Count);

        queue.Receive(first);
        queue.Receive(second);
        Assert.Equal(2, queue.Count);

        queue.Remove(first);
        Assert.Equal(1, queue.Count);

        Assert.True(queue.TryTake(out var taken));
        Assert.Same(second, taken);
        Assert.Equal(0, queue.Count);
    }

    [Fact]
    public void Receive_SameCommandInstanceTwice_IsEnqueuedOnce()
    {
        var queue = new CommandQueue();
        var command = new StubCommand();

        queue.Receive(command);
        queue.Receive(command);

        Assert.Equal(1, queue.Count);
        Assert.True(queue.TryTake(out var taken));
        Assert.Same(command, taken);
        Assert.False(queue.TryTake(out _));
    }

    [Fact]
    public void Remove_UnknownCommand_DoesNothing()
    {
        var queue = new CommandQueue();

        queue.Remove(new StubCommand());

        Assert.Equal(0, queue.Count);
    }

    [Fact]
    public async Task Take_BlocksUntilCommandIsReceived()
    {
        var queue = new CommandQueue();
        var command = new StubCommand();
        var task = Task.Run(() => queue.Take(CancellationToken.None));

        queue.Receive(command);

        Assert.Same(command, await task.WaitAsync(TimeLimit));
    }

    [Fact]
    public void Take_CanceledToken_ThrowsOperationCanceledException()
    {
        var queue = new CommandQueue();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() => queue.Take(cts.Token));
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
    public void Take_SkipsRemovedCommandAndReturnsNextAvailable()
    {
        var queue = new CommandQueue();
        var removed = new StubCommand();
        var kept = new StubCommand();

        queue.Receive(removed);
        queue.Remove(removed);
        queue.Receive(kept);

        Assert.Same(kept, queue.Take(CancellationToken.None));
    }

    [Fact]
    public async Task ParallelProducersAndConsumers_NeitherLoseNorDuplicateCommands()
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
                queue.Receive(new StubCommand());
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
        var commands = Enumerable.Range(0, TotalCommands).Select(_ => new StubCommand()).ToArray();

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
