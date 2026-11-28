using System.Reflection;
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

public interface ICoverageObject
{
    [Dependency("Custom.Amount")]
    int Amount { get; set; }

    string Label { get; set; }
}

public interface ICacheTestObject
{
    int Number { get; set; }
}

public class AdapterGenerationTests
{
    public AdapterGenerationTests()
    {
        var root = Ioc.Resolve<IocScope>("Scopes.Current");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", root).Execute();

        new RegisterIoCDependencyAdapterFactory(typeof(ITestObject)).Execute();
        new RegisterIoCDependencyAdapterFactory(typeof(ICoverageObject)).Execute();
        new RegisterIoCDependencyAdapterFactory(typeof(ICacheTestObject)).Execute();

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

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "Custom.Amount",
            (Func<object[], object>)(args => ((IGameItem)args[0]).GetValue("Amount"))
        ).Execute();

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "Custom.Amount.Set",
            (Func<object[], object>)(args =>
            {
                ((IGameItem)args[0]).SetValue("Amount", args[1]);
                return new ActionCommand(() => { });
            })
        ).Execute();

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "SpaceBattle.Tests.ICoverageObject.Label",
            (Func<object[], object>)(args => ((IGameItem)args[0]).GetValue("Label"))
        ).Execute();

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "SpaceBattle.Tests.ICoverageObject.Label.Set",
            (Func<object[], object>)(args =>
            {
                ((IGameItem)args[0]).SetValue("Label", args[1]);
                return new ActionCommand(() => { });
            })
        ).Execute();

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "SpaceBattle.Tests.ICacheTestObject.Number",
            (Func<object[], object>)(args => ((IGameItem)args[0]).GetValue("Number"))
        ).Execute();

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "SpaceBattle.Tests.ICacheTestObject.Number.Set",
            (Func<object[], object>)(args =>
            {
                ((IGameItem)args[0]).SetValue("Number", args[1]);
                return new ActionCommand(() => { });
            })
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

    [Fact]
    public void AdapterGenerator_Throws_WhenTypeIsNotInterface()
    {
        Assert.Throws<ArgumentException>(() => AdapterGenerator.GenerateAdapter(typeof(object)));
    }

    [Fact]
    public void AdapterFactoryGenerator_Throws_WhenTypeIsNotInterface()
    {
        Assert.Throws<ArgumentException>(() => AdapterFactoryGenerator.GenerateFactory(typeof(object)));
    }

    [Fact]
    public void AdapterGenerator_CreateAdapter_CreatesInstance()
    {
        var item = new GameItem();
        item.SetValue("Value", 7);
        item.SetValue("Name", "created");

        var adapter = AdapterGenerator.CreateAdapter<ITestObject>(item);

        Assert.Equal(7, adapter.Value);
        Assert.Equal("created", adapter.Name);
    }

    [Fact]
    public void GeneratedAdapter_AttributedProperty_UsesCustomDependencyKey()
    {
        var item = new GameItem();
        item.SetValue("Amount", 5);

        var adapter = AdapterFactoryGenerator.CreateFactory<ICoverageObject>().Create(item);

        Assert.Equal(5, adapter.Amount);
    }

    [Fact]
    public void GeneratedAdapter_ReferenceTypeSetter_DoesNotBox()
    {
        var item = new GameItem();
        item.SetValue("Label", "initial");

        var adapter = AdapterFactoryGenerator.CreateFactory<ICoverageObject>().Create(item);
        adapter.Label = "updated";

        Assert.Equal("updated", item.GetValue("Label"));
    }

    [Fact]
    public void AdapterGenerator_CachedTypeReturnedFromLock()
    {
        var interfaceType = typeof(ICacheTestObject);

        var adapterTypesField = typeof(AdapterGenerator)
            .GetField("_adapterTypes", BindingFlags.NonPublic | BindingFlags.Static)!;
        var buildLockField = typeof(AdapterGenerator)
            .GetField("_buildLock", BindingFlags.NonPublic | BindingFlags.Static)!;

        var dictionary = (System.Collections.IDictionary)adapterTypesField.GetValue(null)!;
        var buildLock = buildLockField.GetValue(null)!;

        // Prime cache and remember the generated type.
        var expectedType = AdapterGenerator.GenerateAdapter(interfaceType);

        Type? result = null;
        var thread = new System.Threading.Thread(() =>
        {
            result = AdapterGenerator.GenerateAdapter(interfaceType);
        });

        lock (buildLock)
        {
            dictionary.Remove(interfaceType);

            thread.Start();

            // Give the worker time to pass the first cache check and block on the lock.
            System.Threading.Thread.Sleep(50);

            // Re-insert the cached type while still holding the lock.
            dictionary[interfaceType] = expectedType;
        }

        thread.Join();
        Assert.Same(expectedType, result);
    }
}
