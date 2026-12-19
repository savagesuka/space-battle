using System.Net.WebSockets;
using System.Text;
using System.Threading.Channels;
using SpaceBattle.Server.Application.Serialization;

namespace SpaceBattle.Server.Infrastructure;

public class WebSocketHandler
{
    private const int BufferSize = 8192;

    private readonly WebSocket _socket;
    private readonly CommandMessageInterpreter _interpreter;

    public WebSocketHandler(WebSocket socket, CommandMessageInterpreter interpreter)
    {
        _socket = socket;
        _interpreter = interpreter;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var channel = Channel.CreateUnbounded<string>();
        var publisher = new ChannelResponsePublisher(channel);
        var writer = Task.Run(() => WriteLoopAsync(channel, cancellationToken));

        var buffer = new byte[BufferSize];

        try
        {
            while (_socket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
            {
                var result = await _socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);

                switch (result.MessageType)
                {
                    case WebSocketMessageType.Close:
                        channel.Writer.TryComplete();
                        await writer;
                        await _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "Closing", cancellationToken);
                        return;

                    case WebSocketMessageType.Text:
                        var text = Encoding.UTF8.GetString(buffer, 0, result.Count);
                        var message = CommandMessageSerializer.TryParse(text);

                        if (message != null)
                        {
                            _interpreter.Interpret(message, publisher);
                        }
                        else
                        {
                            publisher.Publish(new ResponseMessage { Status = "error", Error = "invalid message format" });
                        }

                        break;
                }
            }
        }
        finally
        {
            channel.Writer.TryComplete();
            await writer;
        }
    }

    private async Task WriteLoopAsync(Channel<string> channel, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var json in channel.Reader.ReadAllAsync(cancellationToken))
            {
                await _socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)), WebSocketMessageType.Text, true, cancellationToken);
            }
        }
        catch (Exception)
        {
        }
    }
}
