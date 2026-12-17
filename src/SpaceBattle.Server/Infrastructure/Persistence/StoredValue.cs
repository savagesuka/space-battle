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
        return JsonSerializer.Deserialize(Data.GetRawText(), ResolveType(Type))!;
    }

    private static Type ResolveType(string storedType)
    {
        var type = System.Type.GetType(storedType);

        if (type != null)
        {
            return type;
        }

        var fullName = storedType.Split(',')[0].Trim();

        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            var candidate = assembly.GetType(fullName, false);

            if (candidate != null)
            {
                return candidate;
            }
        }

        throw new InvalidOperationException($"Stored type '{storedType}' could not be resolved.");
    }
}
