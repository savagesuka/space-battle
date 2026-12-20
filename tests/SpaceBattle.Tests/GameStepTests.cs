using SpaceBattle.Core;
using SpaceBattle.Game;
using Xunit;
using GameServer = SpaceBattle.Server.Application.Game;

namespace SpaceBattle.Tests;

public class GameStepTests
{
    private static GameServer CreateGame()
    {
        return new GameServer("g1", new GameItem(), new IocScope());
    }

    [Fact]
    public void NewGame_StartsWithStepZero_AndNoAgents()
    {
        using var game = CreateGame();

        Assert.Equal(0, game.CurrentStep);
        Assert.Empty(game.Agents);
        Assert.False(game.AllAgentsAcceptedStep);
    }

    [Fact]
    public void RegisterAgent_IsIdempotent()
    {
        using var game = CreateGame();

        game.RegisterAgent("p1");
        game.RegisterAgent("p1");

        Assert.Equal(["p1"], game.Agents);
    }

    [Fact]
    public void TryAcceptStep_RejectsWrongStep_UnknownAgent_AndDuplicates()
    {
        using var game = CreateGame();
        game.RegisterAgent("p1");

        Assert.False(game.TryAcceptStep("p1", 1));
        Assert.False(game.TryAcceptStep("unknown", 0));
        Assert.True(game.TryAcceptStep("p1", 0));
        Assert.False(game.TryAcceptStep("p1", 0));
    }

    [Fact]
    public void AllAgentsAcceptedStep_IsTrueOnlyAfterEveryRegisteredAgentAccepted()
    {
        using var game = CreateGame();
        game.RegisterAgent("p1");
        game.RegisterAgent("p2");

        Assert.False(game.AllAgentsAcceptedStep);

        Assert.True(game.TryAcceptStep("p1", 0));
        Assert.False(game.AllAgentsAcceptedStep);

        Assert.True(game.TryAcceptStep("p2", 0));
        Assert.True(game.AllAgentsAcceptedStep);
    }

    [Fact]
    public void AdvanceStep_IncrementsStep_AndClearsAcceptedAgents()
    {
        using var game = CreateGame();
        game.RegisterAgent("p1");
        Assert.True(game.TryAcceptStep("p1", 0));

        game.AdvanceStep();

        Assert.Equal(1, game.CurrentStep);
        Assert.False(game.AllAgentsAcceptedStep);
        Assert.False(game.TryAcceptStep("p1", 0));
        Assert.True(game.TryAcceptStep("p1", 1));
    }
}
