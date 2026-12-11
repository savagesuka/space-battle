using SpaceBattle;

namespace SpaceBattle.Core;

public static class Ioc
{
    private static readonly IocScope _rootScope = new();
    private static readonly System.Threading.AsyncLocal<IocScope> _currentScope = new();

    private static IocScope CurrentScope => _currentScope.Value ?? _rootScope;

    static Ioc()
    {
        _rootScope.Register("IoC.Register", args => new RegisterCommand((string)args[0], (Func<object[], object>)args[1]));
        _rootScope.Register("Scopes.New", _ => new IocScope(CurrentScope));
        _rootScope.Register("Scopes.Current", _ => CurrentScope);
        _rootScope.Register("Scopes.Current.Set", args => new ActionCommand(() => _currentScope.Value = (IocScope)args[0]));
    }

    public static T Resolve<T>(string key, params object[] args)
    {
        return (T)CurrentScope.Resolve(key, args);
    }

    private class RegisterCommand(string key, Func<object[], object> strategy) : ICommand
    {
        public void Execute()
        {
            CurrentScope.Register(key, strategy);
        }
    }
}
