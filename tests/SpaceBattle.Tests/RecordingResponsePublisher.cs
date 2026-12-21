using SpaceBattle.Server.Application.Serialization;

namespace SpaceBattle.Tests;

internal sealed class RecordingResponsePublisher : IResponsePublisher
{
    public List<ResponseMessage> Responses { get; } = new();

    public void Publish(ResponseMessage response)
    {
        Responses.Add(response);
    }
}
