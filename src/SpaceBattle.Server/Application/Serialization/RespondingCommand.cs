using SpaceBattle;

namespace SpaceBattle.Server.Application.Serialization;

public sealed class RespondingCommand : ICommand
{
    private readonly ICommand _command;
    private readonly IResponsePublisher _publisher;
    private readonly string _commandKey;
    private readonly string _gameId;

    public RespondingCommand(ICommand command, IResponsePublisher publisher, string commandKey, string gameId)
    {
        _command = command;
        _publisher = publisher;
        _commandKey = commandKey;
        _gameId = gameId;
    }

    public void Execute()
    {
        try
        {
            _command.Execute();
        }
        catch (Exception ex)
        {
            _publisher.Publish(new ResponseMessage { Command = _commandKey, GameId = _gameId, Status = "error", Error = ex.Message });
            throw;
        }

        _publisher.Publish(new ResponseMessage { Command = _commandKey, GameId = _gameId, Status = "ok" });
    }
}
