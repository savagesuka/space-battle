namespace SpaceBattle;

public interface ICommandQueue : ICommandReceiver
{
    int Count { get; }

    void Remove(ICommand command);

    bool TryTake(out ICommand command);

    ICommand Take(CancellationToken cancellationToken);
}
