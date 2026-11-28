using SpaceBattle;

namespace SpaceBattle.Core;

public class RegisterIoCDependencyAdapterFactory : ICommand
{
    private readonly Type _interfaceType;

    public RegisterIoCDependencyAdapterFactory(Type interfaceType)
    {
        _interfaceType = interfaceType;
    }

    public void Execute()
    {
        var factory = AdapterFactoryGenerator.CreateFactory(_interfaceType);
        Ioc.Resolve<ICommand>(
            "IoC.Register",
            $"Adapters.{_interfaceType.FullName}.Factory",
            (Func<object[], object>)(_ => factory)
        ).Execute();
    }
}
