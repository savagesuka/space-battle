using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Game;
using Xunit;

namespace SpaceBattle.Tests;

public interface IFactoryRegistrationTest
{
    int Value { get; set; }
}

public class RegisterIoCDependencyAdapterFactoryTests
{
    public RegisterIoCDependencyAdapterFactoryTests()
    {
        var root = Ioc.Resolve<IocScope>("Scopes.Current");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", root).Execute();

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            $"{typeof(IFactoryRegistrationTest).FullName}.Value",
            (Func<object[], object>)(args => ((IGameItem)args[0]).GetValue("Value"))
        ).Execute();

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            $"{typeof(IFactoryRegistrationTest).FullName}.Value.Set",
            (Func<object[], object>)(args =>
            {
                ((IGameItem)args[0]).SetValue("Value", args[1]);
                return new ActionCommand(() => { });
            })
        ).Execute();
    }

    [Fact]
    public void RegisterIoCDependencyAdapterFactory_Execute_RegistersFactory()
    {
        new RegisterIoCDependencyAdapterFactory(typeof(IFactoryRegistrationTest)).Execute();

        var factory = Ioc.Resolve<IAdapterFactory<IFactoryRegistrationTest>>(
            $"Adapters.{typeof(IFactoryRegistrationTest).FullName}.Factory");

        var item = new GameItem();
        item.SetValue("Value", 55);

        var adapter = factory.Create(item);

        Assert.Equal(55, adapter.Value);
    }
}
