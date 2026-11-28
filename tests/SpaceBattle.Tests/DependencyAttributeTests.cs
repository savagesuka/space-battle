using System.Reflection;
using SpaceBattle;
using Xunit;

namespace SpaceBattle.Tests;

public class DependencyAttributeTests
{
    public interface IAttributedObject
    {
        [Dependency("Custom.Value")]
        int Value { get; set; }

        string Name { get; set; }
    }

    [Fact]
    public void DependencyAttribute_StoresDependencyKey()
    {
        var attr = new DependencyAttribute("my-key");
        Assert.Equal("my-key", attr.DependencyKey);
    }

    [Fact]
    public void DependencyAttribute_IsAppliedToProperty()
    {
        var property = typeof(IAttributedObject).GetProperty("Value")!;
        var attr = property.GetCustomAttribute<DependencyAttribute>();

        Assert.NotNull(attr);
        Assert.Equal("Custom.Value", attr!.DependencyKey);
    }

    [Fact]
    public void DependencyAttribute_MissingOnProperty_ReturnsNull()
    {
        var property = typeof(IAttributedObject).GetProperty("Name")!;
        var attr = property.GetCustomAttribute<DependencyAttribute>();

        Assert.Null(attr);
    }
}
