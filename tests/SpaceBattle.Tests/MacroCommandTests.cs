using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Game;
using SpaceBattle.Game.Rules;
using Xunit;

namespace SpaceBattle.Tests;

public class MacroCommandTests
{
    public MacroCommandTests()
    {
        var root = Ioc.Resolve<IocScope>("Scopes.Current");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", root).Execute();

        new RegisterIoCDependencyAdapterFactory(typeof(IMovingObject)).Execute();
        new RegisterIoCDependencyAdapterFactory(typeof(IFuelPowered)).Execute();
        new RegisterIoCDependencyGameProperties().Execute();
        new RegisterIoCDependencyGameCommands().Execute();
        new RegisterIoCDependencyMacroCommandFactory().Execute();
    }

    [Fact]
    public void MacroCommandFactory_CreatesMacroFromConfig()
    {
        var item = new GameItem();
        item.SetValue("Position", new NVector(0, 0));
        item.SetValue("Velocity", new NVector(1, 1));
        item.SetValue("FuelLevel", 10);
        item.SetValue("FuelConsumption", 1);

        var macro = Ioc.Resolve<ICommand>("Macro.Create", item, "ДвигатьсяПоПрямой");
        macro.Execute();

        Assert.Equal(new NVector(1, 1), item.GetValue("Position"));
        Assert.Equal(9, item.GetValue("FuelLevel"));
    }

    [Fact]
    public void MacroCommand_ExecutesAllSubCommands()
    {
        var calls = new List<string>();
        var cmd1 = new ActionCommand(() => calls.Add("first"));
        var cmd2 = new ActionCommand(() => calls.Add("second"));

        var macro = new MacroCommand(new[] { cmd1, cmd2 });
        macro.Execute();

        Assert.Equal(new[] { "first", "second" }, calls);
    }

    [Fact]
    public void MacroCommand_Failure_DoesNotRollBack_ByDesign()
    {
        var item = new GameItem();
        item.SetValue("Value", 1);

        var modify = new ActionCommand(() => item.SetValue("Value", 100));
        var fail = new ActionCommand(() => throw new InvalidOperationException("boom"));

        Assert.Throws<InvalidOperationException>(() => new MacroCommand(new[] { modify, fail }).Execute());

        Assert.Equal(100, item.GetValue("Value"));
    }

    [Fact]
    public void MacroFromFactory_Failure_RollsBackGameState()
    {
        var item = new GameItem();
        item.SetValue("Position", new NVector(0, 0));
        item.SetValue("FuelLevel", 10);
        item.SetValue("FuelConsumption", 1);

        var macro = Ioc.Resolve<ICommand>("Macro.Create", item, "ДвигатьсяПоПрямой");

        Assert.Throws<InvalidOperationException>(() => macro.Execute());

        Assert.Equal(10, item.GetValue("FuelLevel"));
        Assert.Equal(new NVector(0, 0), item.GetValue("Position"));
        Assert.False(item.HasValue("Velocity"));
    }

    [Fact]
    public void MacroFromFactory_Failure_RemovesKeysAddedByMacro()
    {
        var item = new GameItem();
        item.SetValue("Original", 1);

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "TestCommands.AddExtra",
            (Func<object[], object>)(args =>
            {
                var target = (IGameItem)args[0];
                return new ActionCommand(() => target.SetValue("Extra", 42));
            })
        ).Execute();

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "TestCommands.Fail",
            (Func<object[], object>)(_ => new ActionCommand(() => throw new InvalidOperationException("boom")))
        ).Execute();

        Ioc.Resolve<ICommand>(
            "IoC.Register",
            "TestRollback.config",
            (Func<object[], object>)(_ => new[] { "TestCommands.AddExtra", "TestCommands.Fail" })
        ).Execute();

        var macro = Ioc.Resolve<ICommand>("Macro.Create", item, "TestRollback");

        Assert.Throws<InvalidOperationException>(() => macro.Execute());

        Assert.False(item.HasValue("Extra"));
        Assert.Equal(1, item.GetValue("Original"));
    }

    [Fact]
    public void TransactionalCommand_RestoresAllItems_WhenSeveralItemsProvided()
    {
        var first = new GameItem();
        first.SetValue("Value", 1);
        var second = new GameItem();
        second.SetValue("Value", 2);

        var modifyBothAndFail = new ActionCommand(() =>
        {
            first.SetValue("Value", 100);
            second.SetValue("Value", 200);
            throw new InvalidOperationException("boom");
        });

        var transaction = new TransactionalCommand(modifyBothAndFail, first, second);

        Assert.Throws<InvalidOperationException>(transaction.Execute);

        Assert.Equal(1, first.GetValue("Value"));
        Assert.Equal(2, second.GetValue("Value"));
    }

    [Fact]
    public void TransactionalCommand_RestoreFails_ThrowsAggregateExceptionWithBothErrors()
    {
        var original = new InvalidOperationException("boom");
        var command = new TransactionalCommand(
            new ActionCommand(() => throw original),
            new BrokenRestoreItem());

        var aggregate = Assert.Throws<AggregateException>(command.Execute);

        Assert.Contains(original, aggregate.InnerExceptions);
        Assert.Contains(aggregate.InnerExceptions, ex => ex is NotSupportedException);
    }

    private sealed class BrokenRestoreItem : IGameItem
    {
        public object GetValue(string key) => throw new NotSupportedException();

        public void SetValue(string key, object value) => throw new NotSupportedException("restore broken");

        public bool HasValue(string key) => true;

        public void RemoveValue(string key) => throw new NotSupportedException();

        public IReadOnlyDictionary<string, object> Snapshot() => new Dictionary<string, object> { { "A", 1 } };
    }
}
