using SpaceBattle;
using SpaceBattle.Core;

namespace SpaceBattle.Game.Rules;

public class RegisterIoCDependencyMacroCommandFactory : ICommand
{
    public void Execute()
    {
        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "Commands.Macro",
            (Func<object[], object>)(args => new MacroCommand((IEnumerable<ICommand>)args[0]))
        ).Execute();

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "Macro.Create",
            (Func<object[], object>)(args => MacroCommandFactory.Create((IGameItem)args[0], (string)args[1]))
        ).Execute();

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "ДвигатьсяПоПрямой.config",
            (Func<object[], object>)(_ => new[] { "Commands.BurnFuel", "Commands.Move" })
        ).Execute();
    }
}
