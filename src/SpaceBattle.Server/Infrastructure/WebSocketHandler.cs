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
    private readonly ConnectionHub _hub;
    private readonly string? _clientId;

    public WebSocketHandler(
        WebSocket socket,
        CommandMessageInterpreter interpreter,
        ConnectionHub? hub = null,
        string? clientId = null)
    {
        _socket = socket;
        _interpreter = interpreter;
        _hub = hub ?? new ConnectionHub();
        _clientId = clientId;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var channel = Channel.CreateUnbounded<string>();
        var publisher = new ChannelResponsePublisher(channel);
        var connectionKey = _clientId ?? $"anon-{Guid.NewGuid():N}";
        _hub.Register(connectionKey, publisher);
        using var sendFailure = new CancellationTokenSource();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, sendFailure.Token);
        var writer = Task.Run(() => WriteLoopAsync(channel, linked.Token, sendFailure));

        var buffer = new byte[BufferSize];

        try
        {
            while (_socket.State == WebSocketState.Open && !linked.IsCancellationRequested)
            {
                var result = await _socket.ReceiveAsync(new ArraySegment<byte>(buffer), linked.Token);

                switch (result.MessageType)
                {
                    case WebSocketMessageType.Close:
                        channel.Writer.TryComplete();
                        await writer;
                        await _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "Closing", linked.Token);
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
        catch (OperationCanceledException)
        {
        }
        finally
        {
            channel.Writer.TryComplete();
            await writer;
            _hub.Unregister(connectionKey, publisher);
        }
    }

    private async Task WriteLoopAsync(Channel<string> channel, CancellationToken cancellationToken, CancellationTokenSource sendFailure)
    {
        try
        {
            await foreach (var json in channel.Reader.ReadAllAsync(cancellationToken))
            {
                try
                {
                    await _socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)), WebSocketMessageType.Text, true, cancellationToken);
                }
                catch (Exception)
                {
                    sendFailure.Cancel();
                    return;
                }
            }
        }
        catch (Exception)
        {
        }
    }
}
