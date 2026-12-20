using SpaceBattle;
using SpaceBattle.Core;
using Xunit;

namespace SpaceBattle.Tests;

public class IocConcurrencyTests
{
    [Fact]
    public void RootScope_ConcurrentRegisterAndResolve_IsThreadSafe()
    {
        var root = Ioc.Resolve<IocScope>("Scopes.Current");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", root).Execute();
        var prefix = $"Concurrency.Root.{Guid.NewGuid():N}";
        const int count = 200;

        Parallel.For(0, count, i =>
        {
            Ioc.Resolve<ICommand>("Scopes.Current.Set", root).Execute();
            var key = $"{prefix}.{i}";
            Ioc.Resolve<ICommand>(
                "IoC.Register",
                key,
                (Func<object[], object>)(_ => i)).Execute();

            Assert.Equal(i, Ioc.Resolve<int>(key));
        });

        for (var i = 0; i < count; i++)
        {
            Assert.Equal(i, Ioc.Resolve<int>($"{prefix}.{i}"));
        }
    }

    [Fact]
    public void Scopes_ConcurrentNewAndSet_AreIsolatedPerFlow()
    {
        var root = Ioc.Resolve<IocScope>("Scopes.Current");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", root).Execute();

        Parallel.For(0, 50, i =>
        {
            var previous = Ioc.Resolve<IocScope>("Scopes.Current");
            var child = Ioc.Resolve<IocScope>("Scopes.New");
            Ioc.Resolve<ICommand>("Scopes.Current.Set", child).Execute();

            try
            {
                var key = $"Concurrency.Child.{Guid.NewGuid():N}.{i}";
                Ioc.Resolve<ICommand>(
                    "IoC.Register",
                    key,
                    (Func<object[], object>)(_ => i)).Execute();

                Assert.Equal(i, Ioc.Resolve<int>(key));
                Assert.Same(child, Ioc.Resolve<IocScope>("Scopes.Current"));
            }
            finally
            {
                Ioc.Resolve<ICommand>("Scopes.Current.Set", previous).Execute();
            }
        });
    }

    [Fact]
    public async Task Scopes_ConcurrentAsyncFlows_DoNotSeeEachOthersCurrentScope()
    {
        var root = Ioc.Resolve<IocScope>("Scopes.Current");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", root).Execute();

        var tasks = Enumerable.Range(0, 20).Select(i => Task.Run(async () =>
        {
            Ioc.Resolve<ICommand>("Scopes.Current.Set", root).Execute();
            var child = Ioc.Resolve<IocScope>("Scopes.New");
            Ioc.Resolve<ICommand>("Scopes.Current.Set", child).Execute();

            await Task.Yield();

            Assert.Same(child, Ioc.Resolve<IocScope>("Scopes.Current"));
            var key = $"Concurrency.Async.{Guid.NewGuid():N}";
            Ioc.Resolve<ICommand>(
                "IoC.Register",
                key,
                (Func<object[], object>)(_ => i)).Execute();
            Assert.Equal(i, Ioc.Resolve<int>(key));

            Ioc.Resolve<ICommand>("Scopes.Current.Set", root).Execute();
        })).ToArray();

        await Task.WhenAll(tasks);
    }
}
