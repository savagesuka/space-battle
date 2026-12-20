using SpaceBattle;

namespace SpaceBattle.Server.Application;

public interface IOriginAwareCommandQueue : ICommandQueue
{
    void Receive(ICommand command, object origin);

    IReadOnlyList<object> SnapshotPendingOrigins();
}
