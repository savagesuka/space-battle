using SpaceBattle;
using SpaceBattle.Core;

namespace SpaceBattle.Game;

public class RegisterIoCDependencyGameProperties : ICommand
{
    public void Execute()
    {
        RegisterPropertyGetter<IMovingObject, NVector>("Position");
        RegisterPropertySetter<IMovingObject, NVector>("Position");
        RegisterPropertyGetter<IMovingObject, NVector>("Velocity");

        RegisterPropertyGetter<IRotatingObject, Angle>("Angle");
        RegisterPropertySetter<IRotatingObject, Angle>("Angle");
        RegisterPropertyGetter<IRotatingObject, Angle>("AngularVelocity");

        RegisterPropertyGetter<IFuelPowered, int>("FuelLevel");
        RegisterPropertySetter<IFuelPowered, int>("FuelLevel");
        RegisterPropertyGetter<IFuelPowered, int>("FuelConsumption");
    }

    private static void RegisterPropertyGetter<TAdapter, TValue>(string propertyName)
    {
        var key = $"{typeof(TAdapter).FullName}.{propertyName}";
        Ioc.Resolve<ICommand>(
            "IoC.Register",
            key,
            (Func<object[], object>)(args => ((IGameItem)args[0]).GetValue(propertyName))
        ).Execute();
    }

    private static void RegisterPropertySetter<TAdapter, TValue>(string propertyName)
    {
        var key = $"{typeof(TAdapter).FullName}.{propertyName}.Set";
        Ioc.Resolve<ICommand>(
            "IoC.Register",
            key,
            (Func<object[], object>)(args =>
            {
                ((IGameItem)args[0]).SetValue(propertyName, args[1]);
                return new ActionCommand(() => { });
            })
        ).Execute();
    }
}
