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

    [Fact]
    public void AdapterGenerator_Throws_WhenTypeIsNotInterface()
    {
        Assert.Throws<ArgumentException>(() => AdapterGenerator.GenerateAdapter(typeof(string)));
    }

    [Fact]
    public void AdapterFactoryGenerator_Throws_WhenTypeIsNotInterface()
    {
        Assert.Throws<ArgumentException>(() => AdapterFactoryGenerator.GenerateFactory(typeof(string)));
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
    public void AdapterGenerator_CachedTypeReturnedFromLock()
    {
        var interfaceType = typeof(ICacheTestObject);

        var adapterTypesField = typeof(AdapterGenerator)
            .GetField("_adapterTypes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        var buildLockField = typeof(AdapterGenerator)
            .GetField("_buildLock", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;

        var dictionary = (System.Collections.IDictionary)adapterTypesField.GetValue(null)!;
        var buildLock = buildLockField.GetValue(null)!;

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
            System.Threading.Thread.Sleep(50);
            dictionary[interfaceType] = expectedType;
        }

        thread.Join();
        Assert.Same(expectedType, result);
    }

    [Fact]
    public void AdapterFactoryGenerator_CachedTypeReturnedFromLock()
    {
        var interfaceType = typeof(IFactoryCacheTestObject);

        var factoryTypesField = typeof(AdapterFactoryGenerator)
            .GetField("_factoryTypes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        var buildLockField = typeof(AdapterFactoryGenerator)
            .GetField("_buildLock", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;

        var dictionary = (System.Collections.IDictionary)factoryTypesField.GetValue(null)!;
        var buildLock = buildLockField.GetValue(null)!;

        var expectedType = AdapterFactoryGenerator.GenerateFactory(interfaceType);

        Type? result = null;
        var thread = new System.Threading.Thread(() =>
        {
            result = AdapterFactoryGenerator.GenerateFactory(interfaceType);
        });

        lock (buildLock)
        {
            dictionary.Remove(interfaceType);
            thread.Start();
            System.Threading.Thread.Sleep(50);
            dictionary[interfaceType] = expectedType;
        }

        thread.Join();
        Assert.Same(expectedType, result);
    }

    [Fact]
    public void GeneratedAdapter_AttributedProperty_UsesCustomDependencyKey()
    {
        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "Custom.Key",
            (Func<object[], object>)(args => ((IGameItem)args[0]).GetValue("AttrValue"))
        ).Execute();

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "Custom.Key.Set",
            (Func<object[], object>)(args =>
            {
                ((IGameItem)args[0]).SetValue("AttrValue", args[1]);
                return new ActionCommand(() => { });
            })
        ).Execute();

        var factory = AdapterFactoryGenerator.CreateFactory<IAttributedTestObject>();
        var item = new GameItem();
        item.SetValue("AttrValue", 11);

        var adapter = factory.Create(item);
        Assert.Equal(11, adapter.Value);

        adapter.Value = 22;
        Assert.Equal(22, item.GetValue("AttrValue"));
    }

    [Fact]
    public void GeneratedAdapter_ReferenceTypeSetter_DoesNotBox()
    {
        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "SpaceBattle.Tests.IReferenceTypeSetter.Name",
            (Func<object[], object>)(args => ((IGameItem)args[0]).GetValue("Name"))
        ).Execute();

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "SpaceBattle.Tests.IReferenceTypeSetter.Name.Set",
            (Func<object[], object>)(args =>
            {
                ((IGameItem)args[0]).SetValue("Name", args[1]);
                return new ActionCommand(() => { });
            })
        ).Execute();

        var factory = AdapterFactoryGenerator.CreateFactory<IReferenceTypeSetter>();
        var item = new GameItem();

        var adapter = factory.Create(item);
        adapter.Name = "ref";

        Assert.Equal("ref", item.GetValue("Name"));
    }
}

public interface IAttributedTestObject
{
    [Dependency("Custom.Key")]
    int Value { get; set; }
}

public interface IReferenceTypeSetter
{
    string Name { get; set; }
}

public interface ICacheTestObject
{
    int CachedValue { get; set; }
}

public interface IFactoryCacheTestObject
{
    int Value { get; set; }
}
