using System.Text.Json;

namespace SpaceBattle.Server.Application.Serialization;

public sealed class CommandMessage
{
    public Guid? Id { get; set; }

    public string Command { get; set; } = string.Empty;

    public string? GameId { get; set; }

    public string? PlayerId { get; set; }

    public long? Step { get; set; }

    public JsonElement Args { get; set; }
}
