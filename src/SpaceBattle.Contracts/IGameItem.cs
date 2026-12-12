namespace SpaceBattle;

public interface IGameItem
{
    object GetValue(string key);
    void SetValue(string key, object value);
    bool HasValue(string key);
    void RemoveValue(string key);
    IReadOnlyDictionary<string, object> Snapshot();
}
