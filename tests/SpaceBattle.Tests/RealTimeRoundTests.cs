using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Game;
using SpaceBattle.Server.Application;
using Xunit;
using GameServer = SpaceBattle.Server.Application.Game;

namespace SpaceBattle.Tests;

public class RealTimeRoundTests
{
    private sealed class RecordingBroadcaster : IGameStateBroadcaster
    {
        public List<(string GameId, long Step, IReadOnlyDictionary<string, object> State)> Calls { get; } = new();

        public void Broadcast(string gameId, long step, IReadOnlyDictionary<string, object> state)
        {
            Calls.Add((gameId, step, state));
        }
    }

    private static Task NeverCompletes(TimeSpan _, CancellationToken __)
    {
        return new TaskCompletionSource<bool>().Task;
    }

    [Fact]
    public void Constructor_NegativeAdvantageTicks_Throws()
    {
        using var game = new GameServer("g1", new GameItem(), new IocScope());

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new RealTimeRound(game, new RecordingBroadcaster(), ["p1"], maxAdvantageTicks: -1));
    }

    [Fact]
    public void SubmitResponse_BeforeRound_ReturnsFalse()
    {
        using var game = new GameServer("g1", new GameItem(), new IocScope());
        var round = new RealTimeRound(game, new RecordingBroadcaster(), ["p1"]);

        Assert.False(round.SubmitResponse("p1", 0));
    }

    [Fact]
    public async Task RunRound_BroadcastsState_CompletesOnAllResponses_GrantsCappedAdvantageTicks()
    {
        var item = new GameItem();
        item.SetValue("HP", 5);
        using var game = new GameServer("g1", item, new IocScope());
        var broadcaster = new RecordingBroadcaster();
        var ticks = 0;
        var furnished = 0;
        var round = new RealTimeRound(
            game,
            broadcaster,
            ["p1", "p2"],
            maxAdvantageTicks: 10,
            responseTimeout: TimeSpan.FromSeconds(1),
            delay: NeverCompletes,
            advantageTickFactory: () =>
            {
                furnished++;
                return furnished <= 15 ? new ActionCommand(() => ticks++) : null;
            });

        Assert.Equal(["p1", "p2"], game.Agents);

        var roundTask = round.RunRoundAsync();

        var call = Assert.Single(broadcaster.Calls);
        Assert.Equal("g1", call.GameId);
        Assert.Equal(0, call.Step);
        Assert.Equal(5, call.State["HP"]);

        Assert.True(round.SubmitResponse("p1", 0));
        Assert.Equal("p1", round.FirstResponder);
        Assert.Equal(10, round.AdvantageTicks);
        Assert.Equal(10, ticks);
        Assert.False(game.AllAgentsAcceptedStep);

        Assert.False(round.SubmitResponse("p1", 0));
        Assert.False(round.SubmitResponse("unknown", 0));
        Assert.False(round.SubmitResponse("p2", 1));

        Assert.True(round.SubmitResponse("p2", 0));

        Assert.Equal(RoundOutcome.Completed, await roundTask);
        Assert.Equal(1, game.CurrentStep);
        Assert.False(round.SubmitResponse("p1", 1));
    }

    [Fact]
    public async Task RunRound_SingleAgent_WithoutAdvantageFactory_Completes()
    {
        using var game = new GameServer("g1", new GameItem(), new IocScope());
        var round = new RealTimeRound(
            game,
            new RecordingBroadcaster(),
            ["p1"],
            delay: NeverCompletes);

        var roundTask = round.RunRoundAsync();

        Assert.True(round.SubmitResponse("p1", 0));
        Assert.Equal("p1", round.FirstResponder);
        Assert.Equal(0, round.AdvantageTicks);

        Assert.Equal(RoundOutcome.Completed, await roundTask);
        Assert.Equal(1, game.CurrentStep);
    }

    [Fact]
    public async Task RunRound_ZeroMaxAdvantageTicks_DoesNotCallFactory()
    {
        using var game = new GameServer("g1", new GameItem(), new IocScope());
        var factoryCalls = 0;
        var round = new RealTimeRound(
            game,
            new RecordingBroadcaster(),
            ["p1", "p2"],
            maxAdvantageTicks: 0,
            delay: NeverCompletes,
            advantageTickFactory: () =>
            {
                factoryCalls++;
                return new ActionCommand(() => { });
            });

        var roundTask = round.RunRoundAsync();

        Assert.True(round.SubmitResponse("p1", 0));
        Assert.Equal(0, round.AdvantageTicks);
        Assert.Equal(0, factoryCalls);

        Assert.True(round.SubmitResponse("p2", 0));
        Assert.Equal(RoundOutcome.Completed, await roundTask);
    }

    [Fact]
    public async Task RunRound_AdvantageStops_WhenFactoryReturnsNull()
    {
        using var game = new GameServer("g1", new GameItem(), new IocScope());
        var calls = 0;
        var round = new RealTimeRound(
            game,
            new RecordingBroadcaster(),
            ["p1", "p2"],
            maxAdvantageTicks: 10,
            delay: NeverCompletes,
            advantageTickFactory: () =>
            {
                calls++;
                return calls == 1 ? new ActionCommand(() => { }) : null;
            });

        var roundTask = round.RunRoundAsync();

        Assert.True(round.SubmitResponse("p1", 0));
        Assert.Equal(1, round.AdvantageTicks);
        Assert.Equal(2, calls);

        Assert.True(round.SubmitResponse("p2", 0));
        Assert.Equal(RoundOutcome.Completed, await roundTask);
    }

    [Fact]
    public async Task RunRound_Timeout_WithCustomDelay_RejectsLateResponses()
    {
        using var game = new GameServer("g1", new GameItem(), new IocScope());
        var round = new RealTimeRound(
            game,
            new RecordingBroadcaster(),
            ["p1"],
            delay: (_, _) => Task.CompletedTask);

        var outcome = await round.RunRoundAsync();

        Assert.Equal(RoundOutcome.TimedOut, outcome);
        Assert.Equal(0, game.CurrentStep);
        Assert.False(round.SubmitResponse("p1", 0));
    }

    [Fact]
    public async Task RunRound_DefaultDelay_ZeroTimeout_TimesOut()
    {
        using var game = new GameServer("g1", new GameItem(), new IocScope());
        var round = new RealTimeRound(
            game,
            new RecordingBroadcaster(),
            ["p1"],
            responseTimeout: TimeSpan.Zero);

        var outcome = await round.RunRoundAsync();

        Assert.Equal(RoundOutcome.TimedOut, outcome);
        Assert.Equal(0, game.CurrentStep);
    }
}
