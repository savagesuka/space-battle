namespace SpaceBattle.Server.Infrastructure.Persistence;

public sealed class GameSnapshot
{
    public string Id { get; set; } = string.Empty;

    public Dictionary<string, StoredValue> Values { get; set; } = new();

    public Dictionary<string, StoredValue>? Config { get; set; }

    public List<SpaceBattle.Server.Application.Serialization.CommandMessage>? Pending { get; set; }

    public PersistedQueue? Queue { get; set; }
}
