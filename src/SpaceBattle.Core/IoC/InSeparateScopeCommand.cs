using SpaceBattle;

namespace SpaceBattle.Core;

public class InSeparateScopeCommand : ICommand
{
    private readonly ICommand _command;
    private readonly IocScope _scope;

    public InSeparateScopeCommand(ICommand command, IocScope scope)
    {
        _command = command;
        _scope = scope;
    }

    public void Execute()
    {
        var oldScope = Ioc.Resolve<IocScope>("Scopes.Current");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", _scope).Execute();
        try
        {
            _command.Execute();
        }
        finally
        {
            Ioc.Resolve<ICommand>("Scopes.Current.Set", oldScope).Execute();
        }
    }
}
