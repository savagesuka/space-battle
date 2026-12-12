using System.Net.WebSockets;
using System.Text;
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
        var buffer = new byte[BufferSize];

        while (_socket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
        {
            var result = await _socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);

            switch (result.MessageType)
            {
                case WebSocketMessageType.Close:
                    await _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "Closing", cancellationToken);
                    return;

                case WebSocketMessageType.Text:
                    var text = Encoding.UTF8.GetString(buffer, 0, result.Count);
                    var message = CommandMessageSerializer.TryParse(text);
                    if (message != null)
                    {
                        _interpreter.Interpret(message);
                    }

                    break;
            }
        }
    }
}
