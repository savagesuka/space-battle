using System.Net.WebSockets;
using System.Text;
using System.Threading.Channels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Server.Application;
using SpaceBattle.Server.Application.Serialization;
using SpaceBattle.Server.Infrastructure;
using Xunit;

namespace SpaceBattle.Tests;

public class WebSocketEndpointTests
{
    private sealed class PipeStream : Stream
    {
        private readonly Channel<byte[]> _fromPeer;
        private readonly Channel<byte[]> _toPeer;

        private byte[] _current = Array.Empty<byte>();
        private int _offset;

        public PipeStream(Channel<byte[]> fromPeer, Channel<byte[]> toPeer)
        {
            _fromPeer = fromPeer;
            _toPeer = toPeer;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            while (_offset >= _current.Length)
            {
                _current = _fromPeer.Reader.ReadAsync().AsTask().GetAwaiter().GetResult();
                _offset = 0;
            }

            var available = _current.Length - _offset;
            var copied = Math.Min(count, available);
            Buffer.BlockCopy(_current, _offset, buffer, offset, copied);
            _offset += copied;
            return copied;
        }

        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            while (_offset >= _current.Length)
            {
                _current = await _fromPeer.Reader.ReadAsync(cancellationToken);
                _offset = 0;
            }

            var available = _current.Length - _offset;
            var copied = Math.Min(count, available);
            Buffer.BlockCopy(_current, _offset, buffer, offset, copied);
            _offset += copied;
            return copied;
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count)
        {
            var chunk = new byte[count];
            Buffer.BlockCopy(buffer, offset, chunk, 0, count);
            _toPeer.Writer.TryWrite(chunk);
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            Write(buffer, offset, count);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeWebSocketFeature(WebSocket? socket) : IHttpWebSocketFeature
    {
        public bool IsWebSocketRequest => socket != null;

        public Task<WebSocket> AcceptAsync(WebSocketAcceptContext context)
            => Task.FromResult(socket ?? throw new InvalidOperationException("No socket"));
    }

    private static (WebSocket server, WebSocket client) CreateSocketPair()
    {
        var clientToServer = Channel.CreateUnbounded<byte[]>();
        var serverToClient = Channel.CreateUnbounded<byte[]>();

        var server = WebSocket.CreateFromStream(
            new PipeStream(clientToServer, serverToClient),
            isServer: true,
            subProtocol: null,
            keepAliveInterval: TimeSpan.FromSeconds(10));

        var client = WebSocket.CreateClientWebSocket(
            new PipeStream(serverToClient, clientToServer),
            subProtocol: null,
            receiveBufferSize: 65536,
            sendBufferSize: 65536,
            keepAliveInterval: TimeSpan.FromSeconds(10),
            useZeroMaskingKey: false,
            internalBuffer: new ArraySegment<byte>(new byte[65536]));

        return (server, client);
    }

    private static DefaultHttpContext CreateContext(
        WebSocket? socket,
        CancellationToken? aborted = null,
        IServiceProvider? services = null)
    {
        var context = new DefaultHttpContext();
        context.Features.Set<IHttpWebSocketFeature>(new FakeWebSocketFeature(socket));
        if (aborted != null)
        {
            context.RequestAborted = aborted.Value;
        }

        if (services != null)
        {
            context.RequestServices = services;
        }

        return context;
    }

    private static ServiceProvider CreateServices(CommandMessageInterpreter interpreter)
    {
        return new ServiceCollection()
            .AddSingleton(interpreter)
            .BuildServiceProvider();
    }

    private static async Task ClientSendAndCloseAsync(WebSocket client, byte[] payload, WebSocketMessageType type)
    {
        await client.SendAsync(new ArraySegment<byte>(payload), type, true, CancellationToken.None);
        await client.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "client-done", CancellationToken.None);

        var buffer = new byte[128];
        var result = await client.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
        if (result.MessageType == WebSocketMessageType.Close && client.State == WebSocketState.CloseSent)
        {
            await client.CloseAsync(
                result.CloseStatus ?? WebSocketCloseStatus.NormalClosure,
                result.CloseStatusDescription,
                CancellationToken.None);
        }
    }

    private static bool WaitUntil(Func<bool> condition, int timeoutMs)
    {
        var deadline = Environment.TickCount64 + timeoutMs;
        while (Environment.TickCount64 < deadline)
        {
            if (condition())
            {
                return true;
            }

            Thread.Sleep(10);
        }

        return false;
    }

    [Fact]
    public async Task HandleAsync_NonWebSocketRequest_Returns400()
    {
        var context = CreateContext(null);

        await WebSocketEndpoint.HandleAsync(context);

        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
    }

    [Fact]
    public async Task HandleAsync_WebSocket_ProcessesCommandMessage()
    {
        var manager = new GameManager(Ioc.Resolve<IocScope>("Scopes.Current"));
        try
        {
            var executed = false;
            object[]? receivedArgs = null;

            var resolver = new TestCommandResolver();
            resolver.Register("Ws.Command", args =>
            {
                receivedArgs = args;
                return new ActionCommand(() => executed = true);
            });

            using var services = CreateServices(new CommandMessageInterpreter(manager, resolver));

            var (server, client) = CreateSocketPair();
            using (server)
            using (client)
            {
                var context = CreateContext(server, services: services);
                var handlerTask = WebSocketEndpoint.HandleAsync(context);

                await ClientSendAndCloseAsync(
                    client,
                    Encoding.UTF8.GetBytes("{\"command\":\"Ws.Command\",\"gameId\":\"g1\",\"args\":[7]}"),
                    WebSocketMessageType.Text);
                await handlerTask;
            }

            Assert.True(WaitUntil(() => executed, 2000));
            var game = Assert.Single(manager.Games);
            Assert.Same(game.GameItem, receivedArgs![0]);
            Assert.Equal(7L, receivedArgs[1]);
        }
        finally
        {
            manager.Dispose();
        }
    }

    [Fact]
    public async Task HandleAsync_InvalidJson_IgnoresMessage()
    {
        var manager = new GameManager(Ioc.Resolve<IocScope>("Scopes.Current"));
        try
        {
            using var services = CreateServices(new CommandMessageInterpreter(manager, new TestCommandResolver()));

            var (server, client) = CreateSocketPair();
            using (server)
            using (client)
            {
                var context = CreateContext(server, services: services);
                var handlerTask = WebSocketEndpoint.HandleAsync(context);

                await ClientSendAndCloseAsync(client, Encoding.UTF8.GetBytes("no-json"), WebSocketMessageType.Text);
                await handlerTask;
            }

            Assert.Empty(manager.Games);
        }
        finally
        {
            manager.Dispose();
        }
    }

    [Fact]
    public async Task HandleAsync_BinaryMessage_Ignored()
    {
        var manager = new GameManager(Ioc.Resolve<IocScope>("Scopes.Current"));
        try
        {
            using var services = CreateServices(new CommandMessageInterpreter(manager, new TestCommandResolver()));

            var (server, client) = CreateSocketPair();
            using (server)
            using (client)
            {
                var context = CreateContext(server, services: services);
                var handlerTask = WebSocketEndpoint.HandleAsync(context);

                await ClientSendAndCloseAsync(client, [1, 2, 3], WebSocketMessageType.Binary);
                await handlerTask;
            }

            Assert.Empty(manager.Games);
        }
        finally
        {
            manager.Dispose();
        }
    }

    [Fact]
    public async Task HandleAsync_CancelledToken_ReturnsImmediately()
    {
        var manager = new GameManager(Ioc.Resolve<IocScope>("Scopes.Current"));
        try
        {
            using var services = CreateServices(new CommandMessageInterpreter(manager, new TestCommandResolver()));
            var (server, client) = CreateSocketPair();
            using (server)
            using (client)
            {
                var context = CreateContext(server, new CancellationToken(true), services);

                await WebSocketEndpoint.HandleAsync(context);
            }
        }
        finally
        {
            manager.Dispose();
        }
    }

    [Fact]
    public async Task HandleAsync_AbortedSocket_ReturnsImmediately()
    {
        var manager = new GameManager(Ioc.Resolve<IocScope>("Scopes.Current"));
        try
        {
            using var services = CreateServices(new CommandMessageInterpreter(manager, new TestCommandResolver()));
            var (server, client) = CreateSocketPair();
            using (server)
            using (client)
            {
                server.Abort();
                var context = CreateContext(server, services: services);

                await WebSocketEndpoint.HandleAsync(context);
            }
        }
        finally
        {
            manager.Dispose();
        }
    }

    [Fact]
    public async Task HandleAsync_WithHub_RegistersConnection_ReceivesStateBroadcast_AndUnregistersOnClose()
    {
        var hub = new ConnectionHub();
        using var manager = new GameManager(new IocScope(), startPerGameSchedulers: false);
        using var services = new ServiceCollection()
            .AddSingleton(new CommandMessageInterpreter(manager, new TestCommandResolver()))
            .AddSingleton(hub)
            .BuildServiceProvider();
        var (server, client) = CreateSocketPair();

        using (server)
        using (client)
        {
            var context = CreateContext(server, services: services);
            context.Request.QueryString = new QueryString("?clientId=client-1");
            var handlerTask = WebSocketEndpoint.HandleAsync(context);

            Assert.True(WaitUntil(() => hub.ConnectedCount == 1, 2000));

            var broadcaster = new ConnectionHubGameStateBroadcaster(hub);
            broadcaster.Broadcast("g1", 0, new Dictionary<string, object> { ["hp"] = 5 });

            var buffer = new byte[4096];
            var received = await client.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
            var text = Encoding.UTF8.GetString(buffer, 0, received.Count);
            Assert.Contains("\"type\":\"state\"", text);

            await client.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "done", CancellationToken.None);
            while (true)
            {
                var closeResult = await client.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
                if (closeResult.MessageType == WebSocketMessageType.Close)
                {
                    break;
                }
            }

            await handlerTask;
        }

        Assert.Equal(0, hub.ConnectedCount);
    }

    [Fact]
    public async Task Handler_WhenInterpreterThrows_PropagatesException_AndUnregistersHub()
    {
        var hub = new ConnectionHub();
        using var manager = new GameManager(Ioc.Resolve<IocScope>("Scopes.Current"), startPerGameSchedulers: false);
        var game = manager.GetOrCreate("g1");
        Assert.IsType<CommandQueue>(game.Queue).Complete();
        var interpreter = new CommandMessageInterpreter(manager, new TestCommandResolver());
        var (server, client) = CreateSocketPair();

        using (server)
        using (client)
        {
            var handler = new WebSocketHandler(server, interpreter, hub, "client-1");
            var handlerTask = handler.RunAsync(CancellationToken.None);
            Assert.True(WaitUntil(() => hub.ConnectedCount == 1, 2000));

            await client.SendAsync(
                new ArraySegment<byte>(Encoding.UTF8.GetBytes("{\"command\":\"Test.Command\",\"gameId\":\"g1\"}")),
                WebSocketMessageType.Text,
                true,
                CancellationToken.None);

            await Assert.ThrowsAsync<InvalidOperationException>(() => handlerTask);
        }

        Assert.Equal(0, hub.ConnectedCount);
    }

    [Fact]
    public async Task CreateApplication_BuildsServer()
    {
        await using var app = WebSocketServerHost.CreateApplication();
        Assert.NotNull(app);
    }

    [Fact]
    public async Task CreateApplication_WithArgs_BuildsServer()
    {
        await using var app = WebSocketServerHost.CreateApplication(["SpaceBattle.Server"]);
        Assert.NotNull(app);
    }

    [Fact]
    public async Task CreateApplication_WithStatePath_BuildsServer()
    {
        var path = Path.Combine(Path.GetTempPath(), $"host-{Guid.NewGuid():N}.json");
        await using var app = WebSocketServerHost.CreateApplication(null, path);
        Assert.NotNull(app);
    }
}
