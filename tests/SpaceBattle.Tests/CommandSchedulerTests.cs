using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Server.Application;
using Xunit;

namespace SpaceBattle.Tests;

public class CommandSchedulerTests : IDisposable
{
    private readonly CommandQueue _queue = new();
    private readonly CommandScheduler _scheduler;

    public CommandSchedulerTests()
    {
        _scheduler = new CommandScheduler(_queue);
    }

    public void Dispose()
    {
        _scheduler.Dispose();
    }

    [Fact]
    public void ExecuteNext_ExecutesCommand_FromQueue()
    {
        var executed = false;
        _queue.Receive(new ActionCommand(() => executed = true));

        Assert.True(_scheduler.ExecuteNext());
        Assert.True(executed);
        Assert.False(_scheduler.ExecuteNext());
    }

    [Fact]
    public void ExecuteNext_ReturnsFalse_WhenQueueEmpty()
    {
        Assert.False(_scheduler.ExecuteNext());
    }

    [Fact]
    public void Execute_OnException_RaisesCommandFailed()
    {
        var expected = new InvalidOperationException("boom");
        var failing = new ActionCommand(() => throw expected);
        ICommand? failedCommand = null;
        Exception? captured = null;

        _scheduler.CommandFailed += (command, ex) =>
        {
            failedCommand = command;
            captured = ex;
        };

        _queue.Receive(failing);

        Assert.True(_scheduler.ExecuteNext());
        Assert.Same(failing, failedCommand);
        Assert.Same(expected, captured);
    }

    [Fact]
    public void Execute_OnException_WithoutHandler_Continues()
    {
        var failing = new ActionCommand(() => throw new InvalidOperationException("boom"));

        _queue.Receive(failing);

        Assert.True(_scheduler.ExecuteNext());
        Assert.False(_scheduler.ExecuteNext());
    }

    [Fact]
    public void RunLoop_ExecutesCommands_UntilStop()
    {
        var executed = 0;
        _queue.Receive(new ActionCommand(() => executed++));

        _scheduler.Start();

        Assert.True(WaitUntil(() => executed == 1, 2000));
        _scheduler.Stop();

        Assert.Equal(1, executed);
    }

    [Fact]
    public void RunLoop_Idle_ThenExecutesCommand_PushedLater()
    {
        _scheduler.Start();

        Thread.Sleep(50);

        var executed = false;
        _queue.Receive(new ActionCommand(() => executed = true));

        Assert.True(WaitUntil(() => executed, 2000));
        _scheduler.Stop();
    }

    [Fact]
    public void Start_Twice_DoesNotSpawnSecondThread()
    {
        var executed = 0;
        _queue.Receive(new ActionCommand(() => executed++));

        _scheduler.Start();
        _scheduler.Start();

        Assert.True(WaitUntil(() => executed == 1, 2000));
        _scheduler.Stop();

        Assert.Equal(1, executed);
    }

    [Fact]
    public void Stop_WithoutStart_DoesNothing()
    {
        _scheduler.Stop();
    }

    [Fact]
    public void Stop_AfterDispose_DoesNothing()
    {
        _scheduler.Dispose();
        _scheduler.Stop();
    }

    [Fact]
    public void Start_AfterDispose_Throws()
    {
        _scheduler.Dispose();

        Assert.Throws<ObjectDisposedException>(() => _scheduler.Start());
    }

    [Fact]
    public void Dispose_IsIdempotent()
    {
        _scheduler.Start();
        _scheduler.Dispose();
        _scheduler.Dispose();
    }

    [Fact]
    public void Start_AfterStop_RestartsWorker()
    {
        var firstRun = 0;
        _queue.Receive(new ActionCommand(() => firstRun++));

        _scheduler.Start();
        Assert.True(WaitUntil(() => firstRun == 1, 2000));
        _scheduler.Stop();

        var restarted = 0;
        _scheduler.Start();
        _queue.Receive(new ActionCommand(() => restarted++));

        Assert.True(WaitUntil(() => restarted == 1, 2000));
        _scheduler.Stop();
    }

    [Fact]
    public void ConcurrentStartAndStop_SchedulerRemainsFunctional()
    {
        Parallel.For(0, 100, i =>
        {
            if (i % 2 == 0)
            {
                _scheduler.Start();
            }
            else
            {
                _scheduler.Stop();
            }
        });

        _scheduler.Stop();

        var executed = 0;
        _scheduler.Start();
        _queue.Receive(new ActionCommand(() => Interlocked.Increment(ref executed)));

        Assert.True(WaitUntil(() => executed == 1, 2000));
        _scheduler.Stop();
    }

    [Fact]
    public void CommandFailed_HandlerThrows_SchedulerSurvivesAndOtherHandlersStillInvoked()
    {
        var secondHandlerInvoked = false;
        _scheduler.CommandFailed += (_, _) => throw new InvalidOperationException("handler");
        _scheduler.CommandFailed += (_, _) => secondHandlerInvoked = true;

        var executed = false;
        _queue.Receive(new ActionCommand(() => throw new InvalidOperationException("boom")));
        _queue.Receive(new ActionCommand(() => executed = true));

        _scheduler.Start();

        Assert.True(WaitUntil(() => executed && secondHandlerInvoked, 2000));
        _scheduler.Stop();
    }

    [Fact]
    public void Worker_ExecutesCommands_StrictlySequentially()
    {
        const int total = 20;
        var current = 0;
        var peak = 0;
        var executedCount = 0;

        for (var i = 0; i < total; i++)
        {
            _queue.Receive(new ActionCommand(() =>
            {
                var entered = Interlocked.Increment(ref current);

                int observed;
                while ((observed = Volatile.Read(ref peak)) < entered)
                {
                    Interlocked.CompareExchange(ref peak, entered, observed);
                }

                Thread.Sleep(1);
                Interlocked.Decrement(ref current);
                Interlocked.Increment(ref executedCount);
            }));
        }

        _scheduler.Start();

        Assert.True(WaitUntil(() => executedCount == total, 5000));
        _scheduler.Stop();

        Assert.Equal(1, peak);
    }

    [Fact]
    public void Stop_FromWorkerCommand_DoesNotDeadlock_AndSchedulerStops()
    {
        var stopped = false;
        _queue.Receive(new ActionCommand(() =>
        {
            _scheduler.Stop();
            stopped = true;
        }));

        _scheduler.Start();

        Assert.True(WaitUntil(() => stopped, 2000));

        var executed = false;
        _queue.Receive(new ActionCommand(() => executed = true));

        Assert.False(WaitUntil(() => executed, 200));
    }

    [Fact]
    public void Dispose_FromWorkerCommand_DoesNotDeadlock_AndSchedulerStops()
    {
        var disposed = false;
        _queue.Receive(new ActionCommand(() =>
        {
            _scheduler.Dispose();
            disposed = true;
        }));

        _scheduler.Start();

        Assert.True(WaitUntil(() => disposed, 2000));

        var executed = false;
        _queue.Receive(new ActionCommand(() => executed = true));

        Assert.False(WaitUntil(() => executed, 200));
    }

    private static bool WaitUntil(Func<bool> condition, int timeoutMs)
    {
        var deadline = Environment.TickCount64 + timeoutMs;
        while (Environment.TickCount64 < deadline)
        {
            if (condition())
            {
                return true;
            }

            Thread.Sleep(10);
        }

        return false;
    }
}
