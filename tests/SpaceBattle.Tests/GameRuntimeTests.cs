using System.Collections.Concurrent;
using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Game;
using SpaceBattle.Server.Application;
using Xunit;
using GameServer = SpaceBattle.Server.Application.Game;

namespace SpaceBattle.Tests;

public class GameRuntimeTests
{
    private sealed class RecordingBroadcaster : IGameStateBroadcaster
    {
        public ConcurrentQueue<(string GameId, long Step, IReadOnlyDictionary<string, object> State)> Calls { get; } = new();

        public void Broadcast(string gameId, long step, IReadOnlyDictionary<string, object> state)
        {
            Calls.Enqueue((gameId, step, state));
        }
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

            Thread.Sleep(5);
        }

        return false;
    }

    private static long GetTick(GameServer game)
    {
        return game.GameItem.HasValue("Tick")
            ? Convert.ToInt64(game.GameItem.GetValue("Tick"))
            : 0L;
    }

    private static GameRuntime.Options LongDelayOptions(TimeSpan? idleDelay = null)
    {
        return new GameRuntime.Options
        {
            IdleDelay = idleDelay ?? TimeSpan.FromSeconds(10),
            ResponseTimeout = TimeSpan.FromSeconds(5),
            Delay = (_, cancellationToken) => Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken),
            MaxAdvantageTicks = 10,
        };
    }

    [Fact]
    public void JoinAndRounds_TwoAgents_AdvanceStep_BroadcastAndGrantAdvantageTicks()
    {
        using var manager = new GameManager(Ioc.Resolve<IocScope>("Scopes.Current"), startPerGameSchedulers: false);
        var broadcaster = new RecordingBroadcaster();
        using var runtime = new GameRuntime(manager, broadcaster, LongDelayOptions());

        runtime.Join("g1", "p1");
        runtime.Join("g1", "p2");

        var game = Assert.Single(manager.Games);
        Assert.Equal(["p1", "p2"], game.Agents);
        Assert.True(WaitUntil(() => !broadcaster.Calls.IsEmpty, 2000));

        var before = GetTick(game);
        Assert.True(runtime.AcceptResponse("g1", "p1", 0));
        var after = GetTick(game);
        Assert.Equal(10, after - before);
        Assert.Equal(0, game.CurrentStep);

        Assert.True(runtime.AcceptResponse("g1", "p2", 0));
        Assert.True(WaitUntil(() => game.CurrentStep == 1, 2000));
        Assert.True(WaitUntil(() => broadcaster.Calls.Any(call => call.Step == 1), 2000));

        Assert.False(runtime.AcceptResponse("g1", "p1", 0));
    }

    [Fact]
    public void Join_ReusesSession_AndUnknownResponsesReturnFalse()
    {
        using var manager = new GameManager(Ioc.Resolve<IocScope>("Scopes.Current"), startPerGameSchedulers: false);
        var broadcaster = new RecordingBroadcaster();
        using var runtime = new GameRuntime(manager, broadcaster, LongDelayOptions());

        Assert.False(runtime.AcceptResponse("missing", "p1", 0));

        runtime.Join("g1", "p1");
        runtime.Join("g1", "p2");
        var game = Assert.Single(manager.Games);

        Assert.Equal(["p1", "p2"], game.Agents);
        Assert.True(WaitUntil(() => !broadcaster.Calls.IsEmpty, 2000));
        Assert.False(runtime.AcceptResponse("g1", "unknown", 0));
    }

    [Fact]
    public void RoundTimeout_DestroysGame_AndStopsSession()
    {
        using var manager = new GameManager(Ioc.Resolve<IocScope>("Scopes.Current"), startPerGameSchedulers: false);
        var broadcaster = new RecordingBroadcaster();
        var options = new GameRuntime.Options
        {
            IdleDelay = TimeSpan.FromSeconds(10),
            ResponseTimeout = TimeSpan.FromMilliseconds(1),
            Delay = (_, _) => Task.CompletedTask,
        };
        using var runtime = new GameRuntime(manager, broadcaster, options);

        runtime.Join("g1", "p1");
        var game = Assert.Single(manager.Games);

        Assert.True(WaitUntil(() => manager.Games.Count == 0, 2000));
        Assert.True(game.IsDisposed);
        Assert.False(runtime.AcceptResponse("g1", "p1", 0));
    }

    [Fact]
    public void IdleQuantum_TicksActiveGame_AndStopsAfterGameStopped()
    {
        using var manager = new GameManager(Ioc.Resolve<IocScope>("Scopes.Current"), startPerGameSchedulers: false);
        var game = manager.GetOrCreate("g1");
        var broadcaster = new RecordingBroadcaster();
        using var runtime = new GameRuntime(
            manager,
            broadcaster,
            new GameRuntime.Options { IdleDelay = TimeSpan.FromMilliseconds(1) });

        Assert.True(WaitUntil(() => GetTick(game) >= 2, 2000));

        Assert.True(manager.StopGame("g1"));
        Thread.Sleep(50);
        var tickAfterStop = GetTick(game);
        Thread.Sleep(30);
        Assert.Equal(tickAfterStop, GetTick(game));
    }

    [Fact]
    public void Runtime_Dispose_IsIdempotent_WithDefaultOptionsAndExistingGame()
    {
        using var manager = new GameManager(Ioc.Resolve<IocScope>("Scopes.Current"), startPerGameSchedulers: false);
        manager.GetOrCreate("g1");
        var runtime = new GameRuntime(manager, new RecordingBroadcaster());

        runtime.Dispose();
        runtime.Dispose();
    }

    [Fact]
    public void GameSession_SubmitResponse_BeforeRound_ReturnsFalse_AndDisposeIsIdempotent()
    {
        using var game = new GameServer("g1", new GameItem(), new IocScope(), startScheduler: false);
        using var manager = new GameManager(Ioc.Resolve<IocScope>("Scopes.Current"), startPerGameSchedulers: false);
        var session = new GameSession(
            game,
            manager,
            new RecordingBroadcaster(),
            new GameRuntime.Options(),
            CancellationToken.None);

        Assert.False(session.SubmitResponse("p1", 0));

        session.Dispose();
        session.Dispose();
    }
}
