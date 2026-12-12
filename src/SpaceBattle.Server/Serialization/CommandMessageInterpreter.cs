using System.Text.Json;
using SpaceBattle;
using SpaceBattle.Core;

namespace SpaceBattle.Server.Serialization;

public class CommandMessageInterpreter
{
    private readonly ICommandReceiver _receiver;
    private readonly GameManager _games;

    public CommandMessageInterpreter(ICommandReceiver receiver, GameManager games)
    {
        _receiver = receiver;
        _games = games;
    }

    public void Interpret(CommandMessage message)
    {
        var args = ConvertArgs(message.Args);
        ICommand command;

        if (message.GameId != null)
        {
            var game = _games.GetOrCreate(message.GameId);
            command = game.InScope(Ioc.Resolve<ICommand>(message.Command, [game.GameItem, .. args]));
        }
        else
        {
            command = Ioc.Resolve<ICommand>(message.Command, args);
        }

        new SendCommand(command, _receiver).Execute();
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
