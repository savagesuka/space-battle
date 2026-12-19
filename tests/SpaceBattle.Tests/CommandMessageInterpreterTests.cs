using System.Text.Json;
using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Game;
using SpaceBattle.Server.Application;
using SpaceBattle.Server.Application.Serialization;
using SpaceBattle.Server.Infrastructure;
using Xunit;

namespace SpaceBattle.Tests;

public class CommandMessageInterpreterTests
{
    private static bool WaitUntil(Func<bool> condition, int timeoutMs)
    {
        var deadline = Environment.TickCount64 + timeoutMs;
        while (Environment.TickCount64 < deadline)
        {
            if (condition())
            {
                return true;
            }

            Thread.Sleep(10);
        }

        return false;
    }

    [Fact]
    public void Interpret_WithGameId_CreatesGame_AndResolvesInItsScope()
    {
        var manager = new GameManager(Ioc.Resolve<IocScope>("Scopes.Current"));
        try
        {
            var executed = false;
            object[]? receivedArgs = null;
            IocScope? resolveScope = null;
            IocScope? executedScope = null;

            var resolver = new TestCommandResolver();
            resolver.Register("InterpreterTests.GameCommand", args =>
            {
                receivedArgs = args;
                resolveScope = Ioc.Resolve<IocScope>("Scopes.Current");
                return new ActionCommand(() =>
                {
                    executedScope = Ioc.Resolve<IocScope>("Scopes.Current");
                    executed = true;
                });
            });

            var interpreter = new CommandMessageInterpreter(manager, resolver);
            var message = CommandMessageSerializer.TryParse(
                "{\"command\":\"InterpreterTests.GameCommand\",\"gameId\":\"g1\",\"args\":[5]}")!;

            interpreter.Interpret(message);

            var game = Assert.Single(manager.Games);
            Assert.True(WaitUntil(() => executedScope != null, 2000));
            Assert.True(executed);
            Assert.Equal("g1", game.Id);
            Assert.Same(game.GameItem, receivedArgs![0]);
            Assert.Equal(5L, receivedArgs[1]);
            Assert.Same(game.Scope, resolveScope);
            Assert.Same(game.Scope, executedScope);
        }
        finally
        {
            manager.Dispose();
        }
    }

    [Fact]
    public void Interpret_ResolvesCommand_RegisteredOnlyInGameScope()
    {
        var manager = new GameManager(Ioc.Resolve<IocScope>("Scopes.Current"));
        try
        {
            var executed = false;
            object[]? receivedArgs = null;
            IocScope? resolveScope = null;

            var game = manager.GetOrCreate("g1");
            game.Scope.Register("InterpreterTests.GameScoped", args =>
            {
                resolveScope = Ioc.Resolve<IocScope>("Scopes.Current");
                receivedArgs = args;
                return new ActionCommand(() => executed = true);
            });

            var interpreter = new CommandMessageInterpreter(manager, new IocCommandResolver());
            var message = CommandMessageSerializer.TryParse(
                "{\"command\":\"InterpreterTests.GameScoped\",\"gameId\":\"g1\"}")!;

            interpreter.Interpret(message);

            Assert.True(WaitUntil(() => executed, 2000));
            Assert.Same(game.Scope, resolveScope);
            Assert.Same(game.GameItem, receivedArgs![0]);
        }
        finally
        {
            manager.Dispose();
        }
    }

    [Fact]
    public void Interpret_ResolvesCommand_FromRootScope_WhileCurrentIsGameScope()
    {
        var root = Ioc.Resolve<IocScope>("Scopes.Current");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", root).Execute();

        var manager = new GameManager(root);
        try
        {
            var executed = false;
            IocScope? resolveScope = null;

            Ioc.Resolve<ICommand>(
                "IoC.Register",
                "InterpreterTests.RootScoped",
                (Func<object[], object>)(args =>
                {
                    resolveScope = Ioc.Resolve<IocScope>("Scopes.Current");
                    return new ActionCommand(() => executed = true);
                })
            ).Execute();

            var interpreter = new CommandMessageInterpreter(manager, new IocCommandResolver());
            var message = CommandMessageSerializer.TryParse(
                "{\"command\":\"InterpreterTests.RootScoped\",\"gameId\":\"g2\"}")!;

            interpreter.Interpret(message);

            var game = Assert.Single(manager.Games);

            Assert.True(WaitUntil(() => executed, 2000));
            Assert.Same(game.Scope, resolveScope);
        }
        finally
        {
            manager.Dispose();
        }
    }

    [Fact]
    public void Interpret_AfterManagerClosed_IgnoresMessage_WithoutThrowing()
    {
        var manager = new GameManager(new IocScope());
        manager.Dispose();

        var interpreter = new CommandMessageInterpreter(manager, new TestCommandResolver());
        var message = CommandMessageSerializer.TryParse(
            "{\"command\":\"InterpreterTests.GameCommand\",\"gameId\":\"g1\"}")!;

        interpreter.Interpret(message);

        Assert.Empty(manager.Games);
    }

    [Fact]
    public void Interpret_WithoutGameId_DoesNothing()
    {
        var manager = new GameManager(new IocScope());
        try
        {
            var interpreter = new CommandMessageInterpreter(manager, new TestCommandResolver());
            var message = CommandMessageSerializer.TryParse("{\"command\":\"InterpreterTests.GameCommand\"}")!;

            interpreter.Interpret(message);

            Assert.Empty(manager.Games);
        }
        finally
        {
            manager.Dispose();
        }
    }

    [Fact]
    public void Interpret_UnknownCommand_DoesNotThrow_ErrorIsDeferredToExecution()
    {
        var manager = new GameManager(new IocScope());
        try
        {
            var interpreter = new CommandMessageInterpreter(manager, new TestCommandResolver());
            var message = CommandMessageSerializer.TryParse(
                "{\"command\":\"InterpreterTests.Unknown\",\"gameId\":\"g1\"}")!;

            interpreter.Interpret(message);

            Assert.Single(manager.Games);
        }
        finally
        {
            manager.Dispose();
        }
    }

    [Fact]
    public void ResolveAndExecuteCommand_UnknownKey_ThrowsOnExecute()
    {
        var resolver = new TestCommandResolver();
        var command = new ResolveAndExecuteCommand(
            resolver,
            "InterpreterTests.Unknown",
            new GameItem(),
            Array.Empty<object>());

        Assert.Throws<KeyNotFoundException>(command.Execute);
    }

    [Fact]
    public void ConvertArgs_Array_ConvertsAllKinds()
    {
        var json = "[42, \"hi\", 1.5, true, false, null, {\"k\":1}, [1,2]]";
        var args = JsonDocument.Parse(json).RootElement;

        var converted = CommandMessageInterpreter.ConvertArgs(args);

        Assert.Equal(8, converted.Length);
        Assert.Equal(42L, converted[0]);
        Assert.Equal("hi", converted[1]);
        Assert.Equal(1.5, converted[2]);
        Assert.Equal(true, converted[3]);
        Assert.Equal(false, converted[4]);
        Assert.Null(converted[5]);
        Assert.Equal("{\"k\":1}", converted[6]);
        Assert.Equal("[1,2]", converted[7]);
    }

    [Fact]
    public void ConvertArgs_UndefinedOrNull_ReturnsEmpty()
    {
        Assert.Empty(CommandMessageInterpreter.ConvertArgs(default));

        var nullArgs = JsonDocument.Parse("null").RootElement;
        Assert.Empty(CommandMessageInterpreter.ConvertArgs(nullArgs));
    }

    [Fact]
    public void ConvertArgs_NonArray_WrapsSingleValue()
    {
        var textArgs = JsonDocument.Parse("\"x\"").RootElement;
        var convertedText = CommandMessageInterpreter.ConvertArgs(textArgs);
        Assert.Single(convertedText);
        Assert.Equal("x", convertedText[0]);

        var numberArgs = JsonDocument.Parse("7").RootElement;
        var convertedNumber = CommandMessageInterpreter.ConvertArgs(numberArgs);
        Assert.Single(convertedNumber);
        Assert.Equal(7L, convertedNumber[0]);
    }
}
