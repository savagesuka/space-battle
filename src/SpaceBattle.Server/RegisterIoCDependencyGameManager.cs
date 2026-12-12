using SpaceBattle.Core;

namespace SpaceBattle.Server;

public class RegisterIoCDependencyGameManager : ICommand
{
    private readonly GameManager _manager;

    public RegisterIoCDependencyGameManager(GameManager manager)
    {
        _manager = manager;
    }

    public void Execute()
    {
        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "Game.Manager",
            (Func<object[], object>)(_ => _manager)
        ).Execute();
    }
}
