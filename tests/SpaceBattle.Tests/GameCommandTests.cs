using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Game;
using Xunit;

namespace SpaceBattle.Tests;

public class GameCommandTests
{
    public GameCommandTests()
    {
        var root = Ioc.Resolve<IocScope>("Scopes.Current");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", root).Execute();

        new RegisterIoCDependencyAdapterFactory(typeof(IMovingObject)).Execute();
        new RegisterIoCDependencyAdapterFactory(typeof(IRotatingObject)).Execute();
        new RegisterIoCDependencyAdapterFactory(typeof(IFuelPowered)).Execute();
        new RegisterIoCDependencyGameProperties().Execute();
        new RegisterIoCDependencyGameCommands().Execute();
    }

    [Fact]
    public void MoveCommand_MovesObject()
    {
        var item = new GameItem();
        item.SetValue("Position", new NVector(12, 5));
        item.SetValue("Velocity", new NVector(-7, 3));

        var cmd = Ioc.Resolve<ICommand>("Commands.Move", item);
        cmd.Execute();

        Assert.Equal(new NVector(5, 8), item.GetValue("Position"));
    }

    [Fact]
    public void RotateCommand_RotatesObject()
    {
        var item = new GameItem();
        item.SetValue("Angle", new Angle(2));
        item.SetValue("AngularVelocity", new Angle(3));

        var cmd = Ioc.Resolve<ICommand>("Commands.Rotate", item);
        cmd.Execute();

        Assert.Equal(new Angle(5), item.GetValue("Angle"));
    }

    [Fact]
    public void BurnFuelCommand_ConsumesFuel()
    {
        var item = new GameItem();
        item.SetValue("FuelLevel", 100);
        item.SetValue("FuelConsumption", 5);

        var cmd = Ioc.Resolve<ICommand>("Commands.BurnFuel", item);
        cmd.Execute();

        Assert.Equal(95, item.GetValue("FuelLevel"));
    }
}
