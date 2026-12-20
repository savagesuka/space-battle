using System.Threading.Channels;
using SpaceBattle.Server.Application.Serialization;

namespace SpaceBattle.Server.Infrastructure;

public sealed class ChannelResponsePublisher : IResponsePublisher
{
    private readonly Channel<string> _channel;

    public ChannelResponsePublisher(Channel<string> channel)
    {
        _channel = channel;
    }

    public void Publish(ResponseMessage response)
    {
        _channel.Writer.TryWrite(ResponseMessageSerializer.Serialize(response));
    }
}
