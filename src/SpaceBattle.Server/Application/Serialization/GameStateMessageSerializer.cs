using System.Text.Json;

namespace SpaceBattle.Server.Application.Serialization;

public static class GameStateMessageSerializer
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static string Serialize(GameStateMessage message)
    {
        return JsonSerializer.Serialize(message, Options);
    }
}
