namespace SpaceBattle;

[AttributeUsage(AttributeTargets.Property)]
public class DependencyAttribute : Attribute
{
    public string DependencyKey { get; }

    public DependencyAttribute(string dependencyKey)
    {
        DependencyKey = dependencyKey;
    }
}
