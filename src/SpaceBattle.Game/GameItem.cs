using SpaceBattle;

namespace SpaceBattle.Game;

public class GameItem : IGameItem
{
    private readonly Dictionary<string, object> _properties = new();

    public object GetValue(string key)
    {
        if (!_properties.TryGetValue(key, out var value))
        {
            throw new InvalidOperationException($"Property '{key}' not found");
        }
        return value;
    }

    public void SetValue(string key, object value)
    {
        _properties[key] = value;
    }

    public bool HasValue(string key)
    {
        return _properties.ContainsKey(key);
    }

    public void RemoveValue(string key)
    {
        _properties.Remove(key);
    }

    public IReadOnlyDictionary<string, object> Snapshot()
    {
        return new Dictionary<string, object>(_properties);
    }
}
