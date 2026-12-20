using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Game;
using SpaceBattle.Game.Rules;
using Xunit;

namespace SpaceBattle.Tests;

public interface IExtensibleObject
{
    int Value { get; set; }
}

public class ExtensibilityTests
{
    public ExtensibilityTests()
    {
        var root = Ioc.Resolve<IocScope>("Scopes.Current");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", root).Execute();

        new RegisterIoCDependencyAdapterFactory(typeof(IMovingObject)).Execute();
        new RegisterIoCDependencyGameProperties().Execute();
        new RegisterIoCDependencyGameCommands().Execute();
        new RegisterIoCDependencyMacroCommandFactory().Execute();
    }

    [Fact]
    public void NewRule_RegisteredViaIoC_IsUsedInMacroConfig_WithoutChangingExistingCommands()
    {
        object? observedPosition = null;

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "Extensibility.ObserveAfterMove",
            (Func<object[], object>)(args =>
            {
                var item = (IGameItem)args[0];
                return new ActionCommand(() => observedPosition = item.GetValue("Position"));
            })).Execute();

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "Extensibility.MoveAndObserve.config",
            (Func<object[], object>)(_ => new[] { "Commands.Move", "Extensibility.ObserveAfterMove" })).Execute();

        var item = new GameItem();
        item.SetValue("Position", new NVector(0, 0));
        item.SetValue("Velocity", new NVector(3, 4));

        var macro = Ioc.Resolve<ICommand>("Macro.Create", item, "Extensibility.MoveAndObserve");
        macro.Execute();

        Assert.Equal(new NVector(3, 4), item.GetValue("Position"));
        Assert.Equal(new NVector(3, 4), observedPosition);
    }

    [Fact]
    public void NewAdapterInterface_IsGeneratedAndResolvedWithoutChangingGenerator()
    {
        new RegisterIoCDependencyAdapterFactory(typeof(IExtensibleObject)).Execute();

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            $"{typeof(IExtensibleObject).FullName}.Value",
            (Func<object[], object>)(args => ((IGameItem)args[0]).GetValue("Value"))).Execute();

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            $"{typeof(IExtensibleObject).FullName}.Value.Set",
            (Func<object[], object>)(args =>
            {
                ((IGameItem)args[0]).SetValue("Value", args[1]);
                return new ActionCommand(() => { });
            })).Execute();

        var item = new GameItem();
        item.SetValue("Value", 10);
        var factory = Ioc.Resolve<IAdapterFactory<IExtensibleObject>>(
            $"Adapters.{typeof(IExtensibleObject).FullName}.Factory");

        var adapter = factory.Create(item);
        Assert.Equal(10, adapter.Value);

        adapter.Value = 20;
        Assert.Equal(20, item.GetValue("Value"));
    }
}
