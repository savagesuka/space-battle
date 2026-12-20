using System.Text.Json;
using SpaceBattle;
using SpaceBattle.Core;

namespace SpaceBattle.Server.Application.Serialization;

public class CommandMessageInterpreter
{
    private readonly GameManager _games;
    private readonly ICommandResolver _resolver;

    public CommandMessageInterpreter(GameManager games, ICommandResolver resolver)
    {
        _games = games;
        _resolver = resolver;
    }

    public void Interpret(CommandMessage message)
    {
        Interpret(message, null);
    }

    public void Interpret(CommandMessage message, IResponsePublisher? publisher)
    {
        if (message.GameId == null)
        {
            if (publisher != null)
            {
                publisher.Publish(new ResponseMessage
                {
                    Command = message.Command ?? string.Empty,
                    Status = "error",
                    Error = "missing gameId",
                });
            }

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
