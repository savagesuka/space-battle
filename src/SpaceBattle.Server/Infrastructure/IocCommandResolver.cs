using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Server.Application;

namespace SpaceBattle.Server.Infrastructure;

public class IocCommandResolver : ICommandResolver
{
    public ICommand Resolve(string key, object[] args)
    {
        return Ioc.Resolve<ICommand>(key, args);
    }
}
