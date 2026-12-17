using SpaceBattle;
using SpaceBattle.Core;

namespace SpaceBattle.Game.Rules;

public static class MacroCommandFactory
{
    public static ICommand Create(IGameItem gameItem, string macroName)
    {
        var configKey = $"{macroName}.config";
        var commandNames = Ioc.Resolve<string[]>(configKey);

        var commands = commandNames
            .Select(name => Ioc.Resolve<ICommand>(name, gameItem))
            .ToArray();

        var macro = Ioc.Resolve<ICommand>("Commands.Macro", (object)commands);

        return new TransactionalCommand(macro, gameItem);
    }
}
