using SpaceBattle;
using SpaceBattle.Core;

namespace SpaceBattle.Server;

public class RegisterIoCDependencyGameQueue : ICommand
{
    public void Execute()
    {
        var queue = new CommandQueue();

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "Game.Queue",
            (Func<object[], object>)(_ => queue)
        ).Execute();
    }
}
