using System.Text.Json;
using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Server;
using SpaceBattle.Server.Serialization;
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
    public void Interpret_WithGameId_CreatesGame_AndRunsCommandInItsScope()
    {
        var parent = Ioc.Resolve<IocScope>("Scopes.Current");
        var child = Ioc.Resolve<IocScope>("Scopes.New");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", child).Execute();

        var manager = new GameManager();
        try
        {
            var executed = false;
            object[]? receivedArgs = null;
            IocScope? executedScope = null;

            Ioc.Resolve<ICommand>(
                "IoC.Register",
                "InterpreterTests.GameCommand",
                (Func<object[], object>)(args =>
                {
                    receivedArgs = args;
                    return new ActionCommand(() =>
                    {
                        executed = true;
                        executedScope = Ioc.Resolve<IocScope>("Scopes.Current");
                    });
                })
            ).Execute();

            var interpreter = new CommandMessageInterpreter(manager);
            var message = CommandMessageSerializer.TryParse(
                "{\"command\":\"InterpreterTests.GameCommand\",\"gameId\":\"g1\",\"args\":[5]}")!;

            interpreter.Interpret(message);

            var game = Assert.Single(manager.Games);
            Assert.True(WaitUntil(() => executed, 2000));
            Assert.Equal("g1", game.Id);
            Assert.Same(game.GameItem, receivedArgs![0]);
            Assert.Equal(5L, receivedArgs[1]);
            Assert.Same(game.Scope, executedScope);
        }
        finally
        {
            manager.Dispose();
            Ioc.Resolve<ICommand>("Scopes.Current.Set", parent).Execute();
        }
    }

    [Fact]
    public void Interpret_WithoutGameId_DoesNothing()
    {
        var manager = new GameManager();
        try
        {
            var interpreter = new CommandMessageInterpreter(manager);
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
    public void Interpret_UnknownCommand_Throws()
    {
        var parent = Ioc.Resolve<IocScope>("Scopes.Current");
        var child = Ioc.Resolve<IocScope>("Scopes.New");
        Ioc.Resolve<ICommand>("Scopes.Current.Set", child).Execute();

        var manager = new GameManager();
        try
        {
            var interpreter = new CommandMessageInterpreter(manager);
            var message = CommandMessageSerializer.TryParse(
                "{\"command\":\"InterpreterTests.Unknown\",\"gameId\":\"g1\"}")!;

            Assert.Throws<InvalidOperationException>(() => interpreter.Interpret(message));
        }
        finally
        {
            manager.Dispose();
            Ioc.Resolve<ICommand>("Scopes.Current.Set", parent).Execute();
        }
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
