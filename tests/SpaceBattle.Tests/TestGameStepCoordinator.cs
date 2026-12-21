using SpaceBattle.Server.Application;

namespace SpaceBattle.Tests;

internal sealed class TestGameStepCoordinator : IGameStepCoordinator
{
    public List<(string GameId, string PlayerId)> Joined { get; } = new();

    public Func<string, string, long, bool> AcceptHandler { get; set; } = (_, _, _) => true;

    public void Join(string gameId, string playerId)
    {
        Joined.Add((gameId, playerId));
    }

    public bool AcceptResponse(string gameId, string playerId, long step)
    {
        return AcceptHandler(gameId, playerId, step);
    }
}
