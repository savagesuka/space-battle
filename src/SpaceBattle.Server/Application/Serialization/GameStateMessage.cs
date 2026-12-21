namespace SpaceBattle.Server.Application.Serialization;

public sealed class GameStateMessage
{
    public string Type { get; set; } = "state";

    public string GameId { get; set; } = string.Empty;

    public long Step { get; set; }

    public IReadOnlyDictionary<string, object> State { get; set; } = new Dictionary<string, object>();
}
