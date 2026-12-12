namespace SpaceBattle.Server.Infrastructure.Persistence;

public sealed class GameSnapshot
{
    public string Id { get; set; } = string.Empty;

    public Dictionary<string, StoredValue> Values { get; set; } = new();
}
