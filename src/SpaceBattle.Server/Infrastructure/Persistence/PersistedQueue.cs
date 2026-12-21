namespace SpaceBattle.Server.Infrastructure.Persistence;

public sealed class PersistedCommand
{
    public Guid Id { get; set; }

    public string Command { get; set; } = string.Empty;

    public string? ObjectId { get; set; }

    public System.Text.Json.JsonElement Args { get; set; }

    public List<Guid>? Commands { get; set; }
}

public sealed class PersistedQueue
{
    public Dictionary<Guid, PersistedCommand> Commands { get; set; } = new();

    public List<Guid> Queue { get; set; } = new();
}
