using System.Text.Json;
using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Server.Application;
using SpaceBattle.Server.Application.Serialization;
using SpaceBattle.Server.Infrastructure.Persistence;
using Xunit;

namespace SpaceBattle.Tests;

public class GamePersistenceV3Tests
{
    [Fact]
    public void SaveAndLoad_V3_RestoresConfigAndUuidQueueOrder()
    {
        var path = Path.Combine(Path.GetTempPath(), $"v3-{Guid.NewGuid():N}.json");
        var root = Ioc.Resolve<IocScope>("Scopes.Current");

        try
        {
            var explicitId = Guid.NewGuid();
            var manager = new GameManager(root, startPerGameSchedulers: false);
            try
            {
                var resolver = new TestCommandResolver();
                var interpreter = new CommandMessageInterpreter(manager, resolver);
                var persistence = new GameStatePersistence(manager, new GameStateStore(), path, interpreter);

                var game = manager.GetOrCreate("g1");
                game.GameItem.SetValue("Level", 9);
                game.Configure("Config.Key", "value");

                interpreter.Interpret(new CommandMessage
                {
                    Id = explicitId,
                    Command = "Game.Work",
                    GameId = "g1",
                    Args = JsonSerializer.SerializeToElement(new[] { 5 }),
                });
                interpreter.Interpret(new CommandMessage { Command = "Game.Work", GameId = "g1" });
                interpreter.Interpret(new CommandMessage
                {
                    Command = "Commands.Macro",
                    GameId = "g1",
                    Args = JsonSerializer.SerializeToElement(new[] { "Commands.Move", "Commands.BurnFuel" }),
                });
                interpreter.Interpret(new CommandMessage
                {
                    Command = "Commands.Macro",
                    GameId = "g1",
                    Args = JsonSerializer.SerializeToElement(new[] { 1 }),
                });
                interpreter.Interpret(new CommandMessage
                {
                    Command = "Commands.Macro",
                    GameId = "g1",
                });

                var captured = GameStatePersistence.CaptureQueue(game);
                Assert.Equal(5, captured.Queue.Count);
                Assert.Equal(5 + 2, captured.Commands.Count);

                var first = captured.Commands[explicitId];
                Assert.Equal("Game.Work", first.Command);
                Assert.Equal("g1", first.ObjectId);
                Assert.Equal(1, first.Args.GetArrayLength());
                Assert.Equal(5, first.Args[0].GetInt64());
                Assert.Null(first.Commands);

                var macro = captured.Queue
                    .Select(id => captured.Commands[id])
                    .Single(command => command.Command == "Commands.Macro" && command.Commands?.Count == 2);
                Assert.NotNull(macro.Commands);
                Assert.All(macro.Commands!, childId =>
                {
                    var child = captured.Commands[childId];
                    Assert.Equal("g1", child.ObjectId);
                    Assert.Contains(child.Command, new[] { "Commands.Move", "Commands.BurnFuel" });
                });

                Assert.Equal(
                    2,
                    captured.Queue
                        .Select(id => captured.Commands[id])
                        .Count(command => command.Command == "Commands.Macro" && command.Commands == null));

                persistence.Save();

                using var document = JsonDocument.Parse(File.ReadAllText(path));
                var savedGame = document.RootElement.GetProperty("Games")[0];
                Assert.Equal(3, document.RootElement.GetProperty("Version").GetInt32());
                Assert.Equal("value", savedGame.GetProperty("Config").GetProperty("Config.Key").GetProperty("Data").GetString());
                Assert.Equal(JsonValueKind.Object, savedGame.GetProperty("Queue").GetProperty("Commands").ValueKind);
                Assert.Equal(5, savedGame.GetProperty("Queue").GetProperty("Queue").GetArrayLength());
            }
            finally
            {
                manager.Dispose();
            }

            var restoreManager = new GameManager(root, startPerGameSchedulers: false);
            try
            {
                var restoreResolver = new TestCommandResolver();
                var restoreInterpreter = new CommandMessageInterpreter(restoreManager, restoreResolver);
                new GameStatePersistence(restoreManager, new GameStateStore(), path, restoreInterpreter).Load();

                var restored = Assert.Single(restoreManager.Games);
                Assert.Equal(9, restored.GameItem.GetValue("Level"));
                var configuration = restored.ConfigurationSnapshot();
                Assert.Equal("value", configuration["Config.Key"]);

                var pending = OriginAwareQueue.SnapshotOrigins(restored.Queue)
                    .OfType<CommandMessage>()
                    .ToList();
                Assert.Equal(5, pending.Count);
                Assert.Equal(explicitId, pending[0].Id);
                Assert.NotEqual(Guid.Empty, pending[1].Id);
                Assert.Equal("Commands.Macro", pending[2].Command);
            }
            finally
            {
                restoreManager.Dispose();
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Save_MessageArrivedAfterSave_IsOutsideDeliveryWindow_AndEarlierQueueReplaysOnce()
    {
        var path = Path.Combine(Path.GetTempPath(), $"window-{Guid.NewGuid():N}.json");
        var root = Ioc.Resolve<IocScope>("Scopes.Current");

        try
        {
            var savedId = Guid.NewGuid();
            var manager = new GameManager(root, startPerGameSchedulers: false);
            try
            {
                var interpreter = new CommandMessageInterpreter(manager, new TestCommandResolver());
                var persistence = new GameStatePersistence(manager, new GameStateStore(), path, interpreter);
                var game = manager.GetOrCreate("g1");

                interpreter.Interpret(new CommandMessage { Id = savedId, Command = "Game.Work", GameId = "g1" });
                persistence.Save();
                interpreter.Interpret(new CommandMessage { Command = "Game.Work", GameId = "g1" });

                using var document = JsonDocument.Parse(File.ReadAllText(path));
                var savedQueue = document.RootElement.GetProperty("Games")[0].GetProperty("Queue");
                Assert.Equal(1, savedQueue.GetProperty("Queue").GetArrayLength());
            }
            finally
            {
                manager.Dispose();
            }

            var restoreManager = new GameManager(root, startPerGameSchedulers: false);
            try
            {
                var restoreInterpreter = new CommandMessageInterpreter(restoreManager, new TestCommandResolver());
                new GameStatePersistence(restoreManager, new GameStateStore(), path, restoreInterpreter).Load();

                var restored = Assert.Single(restoreManager.Games);
                var pending = OriginAwareQueue.SnapshotOrigins(restored.Queue)
                    .OfType<CommandMessage>()
                    .ToList();
                var message = Assert.Single(pending);
                Assert.Equal(savedId, message.Id);
            }
            finally
            {
                restoreManager.Dispose();
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Load_V2PendingWithInterpreter_ReplaysIntoQueue()
    {
        var path = Path.Combine(Path.GetTempPath(), $"v2pending-{Guid.NewGuid():N}.json");
        var root = Ioc.Resolve<IocScope>("Scopes.Current");

        try
        {
            File.WriteAllText(
                path,
                "{\"Version\":2,\"Games\":[{\"Id\":\"g1\",\"Values\":{\"Level\":{\"Type\":\"System.Int32, System.Private.CoreLib\",\"Data\":4}},\"Pending\":[{\"Command\":\"Game.Work\",\"GameId\":\"g1\",\"Args\":null}]}]}");

            var manager = new GameManager(root, startPerGameSchedulers: false);
            try
            {
                var resolver = new TestCommandResolver();
                var interpreter = new CommandMessageInterpreter(manager, resolver);
                new GameStatePersistence(manager, new GameStateStore(), path, interpreter).Load();

                var restored = Assert.Single(manager.Games);
                Assert.Equal(4, restored.GameItem.GetValue("Level"));
                var pending = OriginAwareQueue.SnapshotOrigins(restored.Queue)
                    .OfType<CommandMessage>()
                    .ToList();
                var message = Assert.Single(pending);
                Assert.Equal("Game.Work", message.Command);
                Assert.Equal("g1", message.GameId);
            }
            finally
            {
                manager.Dispose();
            }
        }
        finally
        {
            File.Delete(path);
        }
    }
}
