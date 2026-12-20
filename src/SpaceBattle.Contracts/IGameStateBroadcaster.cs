namespace SpaceBattle;

public interface IGameStateBroadcaster
{
    void Broadcast(string gameId, long step, IReadOnlyDictionary<string, object> state);
}
