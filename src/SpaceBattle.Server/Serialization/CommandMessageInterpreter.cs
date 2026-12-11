using System.Text.Json;
using SpaceBattle;
using SpaceBattle.Core;

namespace SpaceBattle.Server.Serialization;

public class CommandMessageInterpreter
{
    private readonly ICommandReceiver _receiver;

    public CommandMessageInterpreter(ICommandReceiver receiver)
    {
        _receiver = receiver;
    }

    public void Interpret(CommandMessage message)
    {
        var command = Ioc.Resolve<ICommand>(message.Command, ConvertArgs(message.Args));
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
