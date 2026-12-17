using SpaceBattle;

namespace SpaceBattle.Server.Application;

public interface ICommandResolver
{
    ICommand Resolve(string key, object[] args);
}
