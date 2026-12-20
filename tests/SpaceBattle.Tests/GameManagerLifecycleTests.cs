using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Server.Application;
using Xunit;

namespace SpaceBattle.Tests;

public class GameManagerLifecycleTests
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

            Thread.Sleep(10);
        }

        return false;
    }

    [Fact]
    public void StopGame_UnknownId_ReturnsFalse()
    {
        using var manager = new GameManager(new IocScope());

        Assert.False(manager.StopGame("missing"));
        Assert.Empty(manager.Games);
    }

    [Fact]
    public void StopGame_StopsSchedulerRemovesGame_AndRecreationCreatesNewGame()
    {
        using var manager = new GameManager(new IocScope());
        var first = manager.GetOrCreate("g1");
        first.Queue.Receive(new ActionCommand(() => { }));

        Assert.True(manager.StopGame("g1"));
        Assert.Empty(manager.Games);
        Assert.False(manager.StopGame("g1"));

        var executedAfterStop = false;
        first.Queue.Receive(new ActionCommand(() => executedAfterStop = true));
        Assert.False(WaitUntil(() => executedAfterStop, 100));

        var second = manager.GetOrCreate("g1");
        Assert.NotSame(first, second);
        Assert.Single(manager.Games);
    }

    [Fact]
    public void StopGame_AfterDispose_Throws()
    {
        var manager = new GameManager(new IocScope());
        manager.Dispose();

        Assert.Throws<ObjectDisposedException>(() => manager.StopGame("g1"));
    }
}
