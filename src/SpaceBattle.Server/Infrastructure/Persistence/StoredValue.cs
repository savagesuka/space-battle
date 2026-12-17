using System.Text.Json;

namespace SpaceBattle.Server.Infrastructure.Persistence;

public sealed class StoredValue
{
    public string Type { get; set; } = string.Empty;

    public JsonElement Data { get; set; }

    public static StoredValue From(object value)
    {
        var type = value.GetType();
        return new StoredValue
        {
            Type = type.AssemblyQualifiedName!,
            Data = JsonSerializer.SerializeToElement(value, type),
        };
    }

    public object ToObject()
    {
        var type = System.Type.GetType(Type)!;
        return JsonSerializer.Deserialize(Data.GetRawText(), type)!;
    }
}
