using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Game;
using Xunit;

namespace SpaceBattle.Tests;

public class AdapterGenerationTests
{
    public AdapterGenerationTests()
    {
        var root = Ioc.Resolve<IocScope>("Scopes.Current");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", root).Execute();
        new RegisterIoCDependencyAdapterFactory(typeof(IMovingObject)).Execute();
        new RegisterIoCDependencyAdapterFactory(typeof(IFuelPowered)).Execute();
        new RegisterIoCDependencyGameProperties().Execute();
    }

    [Fact]
    public void AdapterGenerator_CreatesAdapter_TypeImplementsInterface()
    {
        var adapterType = AdapterGenerator.GenerateAdapter(typeof(IMovingObject));
        Assert.True(typeof(IMovingObject).IsAssignableFrom(adapterType));
    }

    [Fact]
    public void AdapterFactoryGenerator_CreatesFactory_ThatCreatesAdapter()
    {
        var factory = AdapterFactoryGenerator.CreateFactory<IMovingObject>();
        var item = new GameItem();
        item.SetValue("Position", new NVector(1, 2));
        item.SetValue("Velocity", new NVector(3, 4));

        var adapter = factory.Create(item);

        Assert.Equal(new NVector(1, 2), adapter.Position);
        Assert.Equal(new NVector(3, 4), adapter.Velocity);
    }

    [Fact]
    public void GeneratedAdapter_SetValue_ResolvesSetterCommand()
    {
        var factory = AdapterFactoryGenerator.CreateFactory<IMovingObject>();
        var item = new GameItem();
        item.SetValue("Position", new NVector(0, 0));
        item.SetValue("Velocity", new NVector(0, 0));

        var adapter = factory.Create(item);
        adapter.Position = new NVector(5, 6);

        Assert.Equal(new NVector(5, 6), item.GetValue("Position"));
    }

    [Fact]
    public void GeneratedAdapter_ReadOnlyProperty_DoesNotHaveSetter()
    {
        var adapterType = AdapterGenerator.GenerateAdapter(typeof(IMovingObject));
        var velocityProperty = adapterType.GetProperty("Velocity")!;
        Assert.True(velocityProperty.CanRead);
        Assert.False(velocityProperty.CanWrite);
    }
}
