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
            (Func<object[], object>)(args =>
            {
                var macro = new MacroCommand((IEnumerable<ICommand>)args[0]);

                if (args.Length > 1 && args[1] is IGameItem item)
                {
                    try
                    {
                        var journal = Ioc.Resolve<TransactionJournal>("Game.Journal");
                        return new TwoPhaseCommitCommand(macro, "macro", journal, item);
                    }
                    catch (InvalidOperationException)
                    {
                        return new TransactionalCommand(macro, item);
                    }
                }

                return macro;
            })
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
