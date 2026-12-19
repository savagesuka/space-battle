using System.Diagnostics;
using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Server.Application;
using SpaceBattle.Server.Application.Serialization;
using Xunit;
using Xunit.Abstractions;

namespace SpaceBattle.Tests;

public class ThroughputTests
{
    private readonly ITestOutputHelper _output;

    public ThroughputTests(ITestOutputHelper output)
    {
        _output = output;
    }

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
    public void Pipeline_ProcessesTensOfThousandsMessagesPerSecond()
    {
        const int total = 30_000;
        const int documentedFloorMessagesPerSecond = 10_000;

        var root = Ioc.Resolve<IocScope>("Scopes.Current");
        var manager = new GameManager(root);
        try
        {
            var executed = 0L;
            var resolver = new TestCommandResolver();
            resolver.Register("Load.Work", _ => new ActionCommand(() => Interlocked.Increment(ref executed)));

            var interpreter = new CommandMessageInterpreter(manager, resolver);
            var game = manager.GetOrCreate("g1");
            var json = "{\"command\":\"Load.Work\",\"gameId\":\"g1\"}";

            var stopwatch = Stopwatch.StartNew();

            for (var i = 0; i < total; i++)
            {
                var message = CommandMessageSerializer.TryParse(json);
                Assert.NotNull(message);
                interpreter.Interpret(message);
            }

            Assert.True(WaitUntil(() => Volatile.Read(ref executed) == total, 30_000));

            stopwatch.Stop();
            var messagesPerSecond = total / stopwatch.Elapsed.TotalSeconds;

            _output.WriteLine($"pipeline throughput: {messagesPerSecond:F0} msg/s over {total} messages");

            Assert.True(
                messagesPerSecond >= documentedFloorMessagesPerSecond,
                $"pipeline throughput {messagesPerSecond:F0} msg/s is below the documented floor of {documentedFloorMessagesPerSecond} msg/s");
        }
        finally
        {
            manager.Dispose();
        }
    }
}
