using SpaceBattle;
using SpaceBattle.Core;

namespace SpaceBattle.Game;

public class RegisterIoCDependencyGameCommands : ICommand
{
    public void Execute()
    {
        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "Commands.Move",
            (Func<object[], object>)(args =>
            {
                var factory = Ioc.Resolve<IAdapterFactory<IMovingObject>>("Adapters.SpaceBattle.Game.IMovingObject.Factory");
                var adapter = factory.Create((IGameItem)args[0]);
                return new MoveCommand(adapter);
            })
        ).Execute();

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "Commands.Rotate",
            (Func<object[], object>)(args =>
            {
                var factory = Ioc.Resolve<IAdapterFactory<IRotatingObject>>("Adapters.SpaceBattle.Game.IRotatingObject.Factory");
                var adapter = factory.Create((IGameItem)args[0]);
                return new RotateCommand(adapter);
            })
        ).Execute();

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "Commands.BurnFuel",
            (Func<object[], object>)(args =>
            {
                var factory = Ioc.Resolve<IAdapterFactory<IFuelPowered>>("Adapters.SpaceBattle.Game.IFuelPowered.Factory");
                var adapter = factory.Create((IGameItem)args[0]);
                return new BurnFuelCommand(adapter);
            })
        ).Execute();
    }
}
