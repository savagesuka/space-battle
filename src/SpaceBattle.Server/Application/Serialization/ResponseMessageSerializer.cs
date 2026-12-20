using System.Text;
using System.Text.Json;

namespace SpaceBattle.Server.Application.Serialization;

public static class ResponseMessageSerializer
{
    private static readonly JsonSerializerOptions ParseOptions = new(JsonSerializerOptions.Web);

    public static string Serialize(ResponseMessage message)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("Command", message.Command);
            if (message.GameId != null)
            {
                writer.WriteString("GameId", message.GameId);
            }

            writer.WriteString("Status", message.Status);
            if (message.Error != null)
            {
                writer.WriteString("Error", message.Error);
            }

            writer.WriteEndObject();
            writer.Flush();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    public static ResponseMessage? TryParse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<ResponseMessage>(json, ParseOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
