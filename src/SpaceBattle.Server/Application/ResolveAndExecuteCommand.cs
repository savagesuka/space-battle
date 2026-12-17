using SpaceBattle;

namespace SpaceBattle.Server.Application;

public class ResolveAndExecuteCommand : ICommand
{
    private readonly ICommandResolver _resolver;
    private readonly string _commandKey;
    private readonly IGameItem _gameItem;
    private readonly object[] _args;

    public ResolveAndExecuteCommand(ICommandResolver resolver, string commandKey, IGameItem gameItem, object[] args)
    {
        _resolver = resolver;
        _commandKey = commandKey;
        _gameItem = gameItem;
        _args = args;
    }

    public void Execute()
    {
        _resolver.Resolve(_commandKey, [_gameItem, .. _args]).Execute();
    }
}
