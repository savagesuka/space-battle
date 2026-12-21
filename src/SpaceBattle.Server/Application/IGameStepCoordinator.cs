namespace SpaceBattle.Server.Application;

public interface IGameStepCoordinator
{
    void Join(string gameId, string playerId);

    bool AcceptResponse(string gameId, string playerId, long step);
}
