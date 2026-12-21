using System.Threading.Channels;
using SpaceBattle.Server.Application.Serialization;

namespace SpaceBattle.Server.Infrastructure;

public sealed class ChannelResponsePublisher : IResponsePublisher, IConnectionSink
{
    private readonly Channel<string> _channel;

    public ChannelResponsePublisher(Channel<string> channel)
    {
        _channel = channel;
    }

    public void Publish(ResponseMessage response)
    {
        Send(ResponseMessageSerializer.Serialize(response));
    }

    public void Send(string json)
    {
        _channel.Writer.TryWrite(json);
    }
}
