using System.Reflection;
using SpaceBattle;
using Xunit;

namespace SpaceBattle.Tests;

public class DependencyAttributeTests
{
    public interface IAttributedDependency
    {
        [Dependency("Custom.Dependency.Key")]
        int Value { get; set; }

        int Plain { get; set; }
    }

    [Fact]
    public void DependencyAttribute_StoresDependencyKey()
    {
        var attr = new DependencyAttribute("My.Key");

        Assert.Equal("My.Key", attr.DependencyKey);
    }

    [Fact]
    public void DependencyAttribute_IsAppliedToProperty()
    {
        var property = typeof(IAttributedDependency).GetProperty("Value")!;
        var attr = property.GetCustomAttribute<DependencyAttribute>();

        Assert.NotNull(attr);
        Assert.Equal("Custom.Dependency.Key", attr!.DependencyKey);
    }

    [Fact]
    public void DependencyAttribute_MissingOnProperty_ReturnsNull()
    {
        var property = typeof(IAttributedDependency).GetProperty("Plain")!;
        var attr = property.GetCustomAttribute<DependencyAttribute>();

        Assert.Null(attr);
    }
}
