using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Game;
using SpaceBattle.Game.Rules;
using Xunit;

namespace SpaceBattle.Tests;

public class MacroCommandTests
{
    public MacroCommandTests()
    {
        var root = Ioc.Resolve<IocScope>("Scopes.Current");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", root).Execute();

        new RegisterIoCDependencyAdapterFactory(typeof(IMovingObject)).Execute();
        new RegisterIoCDependencyAdapterFactory(typeof(IFuelPowered)).Execute();
        new RegisterIoCDependencyGameProperties().Execute();
        new RegisterIoCDependencyGameCommands().Execute();
        new RegisterIoCDependencyMacroCommandFactory().Execute();
    }

    [Fact]
    public void MacroCommandFactory_CreatesMacroFromConfig()
    {
        var item = new GameItem();
        item.SetValue("Position", new NVector(0, 0));
        item.SetValue("Velocity", new NVector(1, 1));
        item.SetValue("FuelLevel", 10);
        item.SetValue("FuelConsumption", 1);

        var macro = Ioc.Resolve<ICommand>("Macro.Create", item, "ДвигатьсяПоПрямой");
        macro.Execute();

        Assert.Equal(new NVector(1, 1), item.GetValue("Position"));
        Assert.Equal(9, item.GetValue("FuelLevel"));
    }

    [Fact]
    public void MacroCommand_ExecutesAllSubCommands()
    {
        var calls = new List<string>();
        var cmd1 = new ActionCommand(() => calls.Add("first"));
        var cmd2 = new ActionCommand(() => calls.Add("second"));

        var macro = new MacroCommand(new[] { cmd1, cmd2 });
        macro.Execute();

        Assert.Equal(new[] { "first", "second" }, calls);
    }
}
