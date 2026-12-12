using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Server.Infrastructure;
using Xunit;

namespace SpaceBattle.Tests;

public class IocCommandResolverTests
{
    [Fact]
    public void Resolve_UsesCurrentIocScope()
    {
        var parent = Ioc.Resolve<IocScope>("Scopes.Current");
        var child = Ioc.Resolve<IocScope>("Scopes.New");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", child).Execute();

        try
        {
            var expected = new ActionCommand(() => { });
            Ioc.Resolve<ICommand>(
                "IoC.Register",
                "Resolver.Command",
                (Func<object[], object>)(_ => expected)
            ).Execute();

            var resolver = new IocCommandResolver();

            Assert.Same(expected, resolver.Resolve("Resolver.Command", Array.Empty<object>()));
        }
        finally
        {
            Ioc.Resolve<ICommand>("Scopes.Current.Set", parent).Execute();
        }
    }
}
