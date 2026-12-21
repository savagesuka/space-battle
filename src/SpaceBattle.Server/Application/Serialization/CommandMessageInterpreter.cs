using System.Text.Json;
using SpaceBattle;
using SpaceBattle.Core;

namespace SpaceBattle.Server.Application.Serialization;

public class CommandMessageInterpreter
{
    private readonly GameManager _games;
    private readonly ICommandResolver _resolver;
    private readonly IGameStepCoordinator? _steps;

    public CommandMessageInterpreter(GameManager games, ICommandResolver resolver)
        : this(games, resolver, null)
    {
    }

    public CommandMessageInterpreter(GameManager games, ICommandResolver resolver, IGameStepCoordinator? steps)
    {
        _games = games;
        _resolver = resolver;
        _steps = steps;
    }

    public void Interpret(CommandMessage message)
    {
        Interpret(message, null);
    }

    public void Interpret(CommandMessage message, IResponsePublisher? publisher)
    {
        if (message.GameId == null)
        {
            PublishError(publisher, message, "missing gameId");
            return;
        }

        if (message.Command == "Game.Join")
        {
            if (_steps == null || string.IsNullOrEmpty(message.PlayerId))
            {
                PublishError(publisher, message, "Game.Join requires a step coordinator and playerId");
                return;
            }

            _steps.Join(message.GameId, message.PlayerId!);
            PublishOk(publisher, message);
            return;
        }

        Game game;

        try
        {
            game = _games.GetOrCreate(message.GameId);
        }
        catch (ObjectDisposedException)
        {
            return;
        }

        if (message.Step != null || message.PlayerId != null)
        {
            if (message.Step == null || string.IsNullOrEmpty(message.PlayerId))
            {
                PublishError(publisher, message, "step and playerId are required together");
                return;
            }

            if (_steps == null || !_steps.AcceptResponse(game.Id, message.PlayerId!, message.Step.Value))
            {
                PublishError(publisher, message, "stale, duplicate or unregistered step");
                return;
            }
        }

        var args = ConvertArgs(message.Args);
        ICommand command = game.InScope(new ResolveAndExecuteCommand(_resolver, message.Command, game.GameItem, args));

        if (publisher != null)
        {
            command = new RespondingCommand(command, publisher, message.Command, message.GameId);
        }

        OriginAwareQueue.ReceiveWithOrigin(game.Queue, command, message);
    }

    public static object[] ConvertArgs(JsonElement args)
    {
        if (args.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        {
            return Array.Empty<object>();
        }

        if (args.ValueKind == JsonValueKind.Array)
        {
            return args.EnumerateArray().Select(ConvertElement).ToArray();
        }

        return [ConvertElement(args)];
    }

    private static void PublishError(IResponsePublisher? publisher, CommandMessage message, string error)
    {
        publisher?.Publish(new ResponseMessage
        {
            Command = message.Command ?? string.Empty,
            GameId = message.GameId,
            Status = "error",
            Error = error,
        });
    }

    private static void PublishOk(IResponsePublisher? publisher, CommandMessage message)
    {
        publisher?.Publish(new ResponseMessage
        {
            Command = message.Command,
            GameId = message.GameId,
            Status = "ok",
        });
    }

    private static object ConvertElement(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString()!,
            JsonValueKind.Number => element.TryGetInt64(out var intValue) ? intValue : (object)element.GetDouble(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Object or JsonValueKind.Array => element.GetRawText(),
            _ => null!,
        };
    }
}
