using SpaceBattle;

namespace SpaceBattle.Core;

public static class Ioc
{
    private static readonly IocScope _rootScope = new();
    private static readonly System.Threading.AsyncLocal<IocScope> _currentScope = new();

    static Ioc()
    {
        _rootScope.Register("IoC.Register", args => new RegisterCommand((string)args[0], (Func<object[], object>)args[1]));
        _rootScope.Register("Scopes.New", _ => new IocScope(_currentScope.Value ?? _rootScope));
        _rootScope.Register("Scopes.Current", _ => _currentScope.Value ?? _rootScope);
        _rootScope.Register("Scopes.Current.Set", args => new ActionCommand(() => _currentScope.Value = (IocScope)args[0]));
    }

    public static T Resolve<T>(string key, params object[] args)
    {
        var scope = _currentScope.Value ?? _rootScope;
        return (T)scope.Resolve(key, args);
    }

    private class RegisterCommand(string key, Func<object[], object> strategy) : ICommand
    {
        public void Execute()
        {
            var scope = _currentScope.Value ?? _rootScope;
            scope.Register(key, strategy);
        }
    }
}
