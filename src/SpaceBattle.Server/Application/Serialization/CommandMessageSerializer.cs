using System.Text;
using System.Text.Json;

namespace SpaceBattle.Server.Application.Serialization;

public static class CommandMessageSerializer
{
    private static readonly JsonSerializerOptions ParseOptions = new(JsonSerializerOptions.Web);

    public static string Serialize(CommandMessage message)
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

            writer.WritePropertyName("Args");
            if (message.Args.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
            {
                writer.WriteNullValue();
            }
            else
            {
                message.Args.WriteTo(writer);
            }

            writer.WriteEndObject();
            writer.Flush();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    public static CommandMessage? TryParse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<CommandMessage>(json, ParseOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
