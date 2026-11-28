using SpaceBattle;
using SpaceBattle.Core;
using Xunit;

namespace SpaceBattle.Tests;

public class ScopeTests
{
    public ScopeTests()
    {
        var root = Ioc.Resolve<IocScope>("Scopes.Current");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", root).Execute();
    }

    [Fact]
    public void Scopes_New_CreatesChildScope()
    {
        var parent = Ioc.Resolve<IocScope>("Scopes.Current");
        var child = Ioc.Resolve<IocScope>("Scopes.New");

        Assert.NotNull(child);
        Assert.NotSame(parent, child);
    }

    [Fact]
    public void Scopes_New_UsesCurrentScopeAsParent()
    {
        var parent = Ioc.Resolve<IocScope>("Scopes.Current");
        var child = Ioc.Resolve<IocScope>("Scopes.New");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", child).Execute();

        Assert.Same(child, Ioc.Resolve<IocScope>("Scopes.Current"));

        var grandchild = Ioc.Resolve<IocScope>("Scopes.New");

        Assert.NotSame(parent, grandchild);
        Assert.NotSame(child, grandchild);

        // grandchild should resolve the registration made in child.
        Ioc.Resolve<ICommand>("IoC.Register", "Test.GrandchildCheck", (Func<object[], object>)(_ => "ok")).Execute();
        Assert.Equal("ok", Ioc.Resolve<string>("Test.GrandchildCheck"));
    }

    [Fact]
    public void Scopes_Register_InChildScope_DoesNotAffectParent()
    {
        var parent = Ioc.Resolve<IocScope>("Scopes.Current");
        var child = Ioc.Resolve<IocScope>("Scopes.New");

        Ioc.Resolve<ICommand>("Scopes.Current.Set", child).Execute();
        Ioc.Resolve<ICommand>("IoC.Register", "Test.ChildValue", (Func<object[], object>)(_ => "child")).Execute();

        Ioc.Resolve<ICommand>("Scopes.Current.Set", parent).Execute();
        Assert.Throws<InvalidOperationException>(() => Ioc.Resolve<object>("Test.ChildValue"));

        Ioc.Resolve<ICommand>("Scopes.Current.Set", child).Execute();
        Assert.Equal("child", Ioc.Resolve<string>("Test.ChildValue"));
    }

    [Fact]
    public void Scopes_Child_FallsBackToParent()
    {
        var parent = Ioc.Resolve<IocScope>("Scopes.Current");
        Ioc.Resolve<ICommand>("IoC.Register", "Test.ParentValue", (Func<object[], object>)(_ => "parent")).Execute();

        var child = Ioc.Resolve<IocScope>("Scopes.New");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", child).Execute();

        Assert.Equal("parent", Ioc.Resolve<string>("Test.ParentValue"));
    }

    [Fact]
    public void InSeparateScopeCommand_ExecutesInTargetScope()
    {
        var parent = Ioc.Resolve<IocScope>("Scopes.Current");
        var child = Ioc.Resolve<IocScope>("Scopes.New");

        Ioc.Resolve<ICommand>("Scopes.Current.Set", child).Execute();
        Ioc.Resolve<ICommand>("IoC.Register", "Test.ScopedValue", (Func<object[], object>)(_ => "child")).Execute();
        Ioc.Resolve<ICommand>("Scopes.Current.Set", parent).Execute();

        string? capturedValue = null;
        var cmd = new ActionCommand(() => capturedValue = Ioc.Resolve<string>("Test.ScopedValue"));
        var scopedCmd = new InSeparateScopeCommand(cmd, child);
        scopedCmd.Execute();

        Assert.Equal("child", capturedValue);
        Assert.Same(parent, Ioc.Resolve<IocScope>("Scopes.Current"));
    }
}
