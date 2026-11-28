using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Game;
using Xunit;

namespace SpaceBattle.Tests;

public interface ITestObject
{
    int Value { get; set; }
    string Name { get; }
}

public class AdapterGenerationTests
{
    public AdapterGenerationTests()
    {
        var root = Ioc.Resolve<IocScope>("Scopes.Current");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", root).Execute();

        new RegisterIoCDependencyAdapterFactory(typeof(ITestObject)).Execute();

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "SpaceBattle.Tests.ITestObject.Value",
            (Func<object[], object>)(args => ((IGameItem)args[0]).GetValue("Value"))
        ).Execute();

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "SpaceBattle.Tests.ITestObject.Value.Set",
            (Func<object[], object>)(args =>
            {
                ((IGameItem)args[0]).SetValue("Value", args[1]);
                return new ActionCommand(() => { });
            })
        ).Execute();

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "SpaceBattle.Tests.ITestObject.Name",
            (Func<object[], object>)(args => ((IGameItem)args[0]).GetValue("Name"))
        ).Execute();
    }

    [Fact]
    public void AdapterGenerator_CreatesAdapter_TypeImplementsInterface()
    {
        var adapterType = AdapterGenerator.GenerateAdapter(typeof(ITestObject));
        Assert.True(typeof(ITestObject).IsAssignableFrom(adapterType));
    }

    [Fact]
    public void AdapterFactoryGenerator_CreatesFactory_ThatCreatesAdapter()
    {
        var factory = AdapterFactoryGenerator.CreateFactory<ITestObject>();
        var item = new GameItem();
        item.SetValue("Value", 42);
        item.SetValue("Name", "test");

        var adapter = factory.Create(item);

        Assert.Equal(42, adapter.Value);
        Assert.Equal("test", adapter.Name);
    }

    [Fact]
    public void GeneratedAdapter_SetValue_ResolvesSetterCommand()
    {
        var factory = AdapterFactoryGenerator.CreateFactory<ITestObject>();
        var item = new GameItem();
        item.SetValue("Value", 0);

        var adapter = factory.Create(item);
        adapter.Value = 100;

        Assert.Equal(100, item.GetValue("Value"));
    }

    [Fact]
    public void GeneratedAdapter_ReadOnlyProperty_DoesNotHaveSetter()
    {
        var adapterType = AdapterGenerator.GenerateAdapter(typeof(ITestObject));
        var nameProperty = adapterType.GetProperty("Name")!;
        Assert.True(nameProperty.CanRead);
        Assert.False(nameProperty.CanWrite);
    }
}
