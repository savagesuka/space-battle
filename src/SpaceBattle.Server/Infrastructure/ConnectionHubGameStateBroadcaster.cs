using SpaceBattle.Server.Application.Serialization;

namespace SpaceBattle.Server.Infrastructure;

public sealed class ConnectionHubGameStateBroadcaster : IGameStateBroadcaster
{
    private readonly ConnectionHub _hub;

    public ConnectionHubGameStateBroadcaster(ConnectionHub hub)
    {
        _hub = hub;
    }

    public void Broadcast(string gameId, long step, IReadOnlyDictionary<string, object> state)
    {
        var json = GameStateMessageSerializer.Serialize(new GameStateMessage
        {
            GameId = gameId,
            Step = step,
            State = state,
        });

        _hub.PublishState(gameId, json);
    }
}
