using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Server.Application;
using Xunit;

namespace SpaceBattle.Tests;

public class GameQuantumSchedulerTests
{
    private static bool WaitUntil(Func<bool> condition, int timeoutMs)
    {
        var deadline = Environment.TickCount64 + timeoutMs;
        while (Environment.TickCount64 < deadline)
        {
            if (condition())
            {
                return true;
            }

            Thread.Sleep(5);
        }

        return false;
    }

    [Fact]
    public void Constructor_InvalidCommandsPerQuantum_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GameQuantumScheduler(commandsPerQuantum: 0));
    }

    [Fact]
    public void RunQuantum_WithoutParticipants_ReturnsFalse()
    {
        using var scheduler = new GameQuantumScheduler();

        Assert.False(scheduler.RunQuantum());
    }

    [Fact]
    public void RunQuantum_SkipsNonRunnableParticipants_AndReturnsFalseWhenNoneRunnable()
    {
        var queue = new CommandQueue();
        var executed = false;
        queue.Receive(new ActionCommand(() => executed = true));
        var participant = new QuantumParticipant("p1", queue, isRunnable: () => false);
        using var scheduler = new GameQuantumScheduler([participant]);

        Assert.False(scheduler.RunQuantum());
        Assert.False(executed);
    }

    [Fact]
    public void RunQuantum_DistributesQuantaFairly_AndLimitsCommandsPerQuantum()
    {
        var firstQueue = new CommandQueue();
        var secondQueue = new CommandQueue();
        var log = new List<string>();
        firstQueue.Receive(new ActionCommand(() => log.Add("p1-a")));
        firstQueue.Receive(new ActionCommand(() => log.Add("p1-b")));
        firstQueue.Receive(new ActionCommand(() => log.Add("p1-c")));
        secondQueue.Receive(new ActionCommand(() => log.Add("p2-a")));

        var participants = new[]
        {
            new QuantumParticipant("p1", firstQueue),
            new QuantumParticipant("p2", secondQueue),
        };
        using var scheduler = new GameQuantumScheduler(
            participants,
            commandsPerQuantum: 2,
            execute: command => command.Execute());

        Assert.True(scheduler.RunQuantum());
        Assert.Equal(["p1-a", "p1-b"], log);

        Assert.True(scheduler.RunQuantum());
        Assert.Equal(["p1-a", "p1-b", "p2-a"], log);

        Assert.True(scheduler.RunQuantum());
        Assert.Equal(["p1-a", "p1-b", "p2-a", "p1-c"], log);

        Assert.False(scheduler.RunQuantum());
        Assert.False(scheduler.RunQuantum());
    }

    [Fact]
    public void RunQuantum_WhenQueueEmpty_ExecutesIdleCommand()
    {
        var idleTicks = 0;
        var participant = new QuantumParticipant(
            "p1",
            new CommandQueue(),
            idleCommandFactory: () => new ActionCommand(() => idleTicks++));
        using var scheduler = new GameQuantumScheduler([participant], idleDelay: TimeSpan.FromMilliseconds(1));

        Assert.True(scheduler.RunQuantum());
        Assert.Equal(1, idleTicks);
    }

    [Fact]
    public void RunQuantum_WhenIdleFactoryReturnsNull_ReturnsFalse()
    {
        var participant = new QuantumParticipant(
            "p1",
            new CommandQueue(),
            idleCommandFactory: () => null);
        using var scheduler = new GameQuantumScheduler([participant]);

        Assert.False(scheduler.RunQuantum());
    }

    [Fact]
    public void RunQuantum_WhenCommandThrows_RecordsErrorAndContinues()
    {
        var queue = new CommandQueue();
        var secondExecuted = false;
        queue.Receive(new ActionCommand(() => throw new InvalidOperationException("boom")));
        queue.Receive(new ActionCommand(() => secondExecuted = true));
        var participant = new QuantumParticipant("p1", queue);
        using var scheduler = new GameQuantumScheduler([participant], commandsPerQuantum: 2);

        Assert.True(scheduler.RunQuantum());
        Assert.True(secondExecuted);
        Assert.IsType<InvalidOperationException>(scheduler.LastError);
    }

    [Fact]
    public void AddAndRemoveParticipant_UpdatesScheduler()
    {
        var queue = new CommandQueue();
        var executed = false;
        queue.Receive(new ActionCommand(() => executed = true));
        var participant = new QuantumParticipant("p1", queue);
        using var scheduler = new GameQuantumScheduler();

        scheduler.AddParticipant(participant);

        Assert.False(scheduler.RemoveParticipant("missing"));
        Assert.True(scheduler.RunQuantum());
        Assert.True(executed);
        Assert.True(scheduler.RemoveParticipant("p1"));
        Assert.False(scheduler.RunQuantum());
    }

    [Fact]
    public void Start_ProcessesCommandsAndIdleTicks_UntilStop()
    {
        var queue = new CommandQueue();
        var commandExecuted = false;
        queue.Receive(new ActionCommand(() => commandExecuted = true));
        var idleTicks = 0;
        var participant = new QuantumParticipant(
            "p1",
            queue,
            idleCommandFactory: () => new ActionCommand(() => idleTicks++));
        using var scheduler = new GameQuantumScheduler([participant], idleDelay: TimeSpan.FromMilliseconds(1));

        scheduler.Start();
        scheduler.Start();

        Assert.True(WaitUntil(() => commandExecuted && idleTicks > 0, 2000));

        scheduler.Stop();
        var ticksAfterStop = idleTicks;
        Thread.Sleep(30);

        Assert.Equal(ticksAfterStop, idleTicks);
    }

    [Fact]
    public void Stop_WithoutStart_DoesNothing_AndLifecycleGuardsWork()
    {
        var scheduler = new GameQuantumScheduler();
        scheduler.Stop();

        scheduler.Start();
        scheduler.Stop();
        scheduler.Stop();
        scheduler.Dispose();
        scheduler.Dispose();
        scheduler.Stop();

        Assert.Throws<ObjectDisposedException>(() => scheduler.Start());
    }

    [Fact]
    public void Dispose_WithoutStart_IsSafe()
    {
        var scheduler = new GameQuantumScheduler();

        scheduler.Dispose();
    }

    [Fact]
    public void Dispose_WhileRunning_StopsWorker()
    {
        var scheduler = new GameQuantumScheduler(idleDelay: TimeSpan.FromMilliseconds(1));
        scheduler.Start();

        scheduler.Dispose();
    }
}
