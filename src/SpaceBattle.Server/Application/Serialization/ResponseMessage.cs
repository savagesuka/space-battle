namespace SpaceBattle.Server.Application.Serialization;

public sealed class ResponseMessage
{
    public string Command { get; set; } = string.Empty;

    public string? GameId { get; set; }

    public string Status { get; set; } = "ok";

    public string? Error { get; set; }
}
