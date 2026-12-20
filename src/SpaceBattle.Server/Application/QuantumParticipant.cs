namespace SpaceBattle.Server.Application;

public sealed class QuantumParticipant
{
    public QuantumParticipant(
        string id,
        ICommandQueue queue,
        Func<ICommand?>? idleCommandFactory = null,
        Func<bool>? isRunnable = null)
    {
        Id = id;
        Queue = queue;
        IdleCommandFactory = idleCommandFactory;
        IsRunnable = isRunnable ?? (() => true);
    }

    public string Id { get; }

    public ICommandQueue Queue { get; }

    public Func<ICommand?>? IdleCommandFactory { get; }

    public Func<bool> IsRunnable { get; }
}
