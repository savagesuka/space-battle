using SpaceBattle;

namespace SpaceBattle.Server.Application;

public static class OriginAwareQueue
{
    public static void ReceiveWithOrigin(ICommandQueue queue, ICommand command, object? origin)
    {
        if (queue is IOriginAwareCommandQueue originAware && origin != null)
        {
            originAware.Receive(command, origin);
        }
        else
        {
            queue.Receive(command);
        }
    }

    public static IReadOnlyList<object> SnapshotOrigins(ICommandQueue queue)
    {
        return queue is IOriginAwareCommandQueue originAware
            ? originAware.SnapshotPendingOrigins()
            : Array.Empty<object>();
    }
}
