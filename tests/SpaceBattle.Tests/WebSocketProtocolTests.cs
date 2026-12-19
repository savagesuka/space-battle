using System.Net.WebSockets;
using System.Text;
using System.Threading.Channels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Core;
using SpaceBattle.Server.Application;
using SpaceBattle.Server.Application.Serialization;
using SpaceBattle.Server.Infrastructure;
using Xunit;

namespace SpaceBattle.Tests;

public class WebSocketProtocolTests
{
    private sealed class CollectingPublisher : IResponsePublisher
    {
        public List<ResponseMessage> Published { get; } = new();

        public void Publish(ResponseMessage response)
        {
            Published.Add(response);
        }
    }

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
        WebSocket socket,
        IServiceProvider services,
        string? clientId = null)
    {
        var context = new DefaultHttpContext();
        context.Features.Set<IHttpWebSocketFeature>(new FakeWebSocketFeature(socket));

        if (clientId != null)
        {
            context.Request.QueryString = QueryString.Create("clientId", clientId);
        }

        context.RequestServices = services;
        return context;
    }

    private static ServiceProvider CreateServices(CommandMessageInterpreter interpreter, ConnectionRegistry? registry = null)
    {
        var services = new ServiceCollection().AddSingleton(interpreter);

        if (registry != null)
        {
            services.AddSingleton(registry);
        }

        return services.BuildServiceProvider();
    }

    private static async Task SendTextAsync(WebSocket client, string text)
    {
        await client.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(text)), WebSocketMessageType.Text, true, CancellationToken.None);
    }

    private static async Task<ResponseMessage?> ReceiveResponseAsync(WebSocket client)
    {
        var buffer = new byte[65536];
        var result = await client.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);

        Assert.Equal(WebSocketMessageType.Text, result.MessageType);
        return ResponseMessageSerializer.TryParse(Encoding.UTF8.GetString(buffer, 0, result.Count));
    }

    private static async Task CloseClientAsync(WebSocket client)
    {
        await client.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "client-done", CancellationToken.None);

        var buffer = new byte[65536];
        while (true)
        {
            var result = await client.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);

            if (result.MessageType == WebSocketMessageType.Close)
            {
                return;
            }
        }
    }

    [Fact]
    public void ResponseMessageSerializer_Roundtrip_OkAndError()
    {
        var ok = new ResponseMessage { Command = "Commands.Move", GameId = "g1", Status = "ok" };
        var error = new ResponseMessage { Command = "Commands.Move", Status = "error", Error = "boom" };

        var parsedOk = ResponseMessageSerializer.TryParse(ResponseMessageSerializer.Serialize(ok));
        var parsedError = ResponseMessageSerializer.TryParse(ResponseMessageSerializer.Serialize(error));

        Assert.NotNull(parsedOk);
        Assert.Equal("Commands.Move", parsedOk.Command);
        Assert.Equal("g1", parsedOk.GameId);
        Assert.Equal("ok", parsedOk.Status);
        Assert.Null(parsedOk.Error);

        Assert.NotNull(parsedError);
        Assert.Equal("error", parsedError.Status);
        Assert.Equal("boom", parsedError.Error);
        Assert.Null(parsedError.GameId);

        Assert.Null(ResponseMessageSerializer.TryParse("no-json"));
    }

    [Fact]
    public void RespondingCommand_Success_PublishesOk()
    {
        var publisher = new CollectingPublisher();
        var executed = false;

        new RespondingCommand(new ActionCommand(() => executed = true), publisher, "Cmd", "g1").Execute();

        Assert.True(executed);
        var response = Assert.Single(publisher.Published);
        Assert.Equal("ok", response.Status);
        Assert.Equal("Cmd", response.Command);
        Assert.Equal("g1", response.GameId);
    }

    [Fact]
    public void RespondingCommand_Failure_PublishesErrorAndRethrows()
    {
        var publisher = new CollectingPublisher();

        Assert.Throws<InvalidOperationException>(
            () => new RespondingCommand(new ActionCommand(() => throw new InvalidOperationException("boom")), publisher, "Cmd", "g1").Execute());

        var response = Assert.Single(publisher.Published);
        Assert.Equal("error", response.Status);
        Assert.Equal("boom", response.Error);
        Assert.Equal("Cmd", response.Command);
        Assert.Equal("g1", response.GameId);
    }

    [Fact]
    public async Task ChannelResponsePublisher_PublishesSerializedJson()
    {
        var channel = Channel.CreateUnbounded<string>();
        var publisher = new ChannelResponsePublisher(channel);

        publisher.Publish(new ResponseMessage { Command = "Cmd", GameId = "g1", Status = "ok" });

        var json = await channel.Reader.ReadAsync(CancellationToken.None);

        var parsed = ResponseMessageSerializer.TryParse(json);
        Assert.NotNull(parsed);
        Assert.Equal("ok", parsed.Status);
    }

    [Fact]
    public void ConnectionRegistry_AnonymousUnlimited_PerClientLimit_ReleaseAllowsReconnect()
    {
        var registry = new ConnectionRegistry(maxConnectionsPerClient: 1);

        Assert.True(registry.TryRegister(null));
        Assert.True(registry.TryRegister(null));
        registry.Release(null);

        Assert.True(registry.TryRegister("p1"));
        Assert.False(registry.TryRegister("p1"));
        registry.Release("p1");
        Assert.True(registry.TryRegister("p1"));
        registry.Release("p1");
    }

    [Fact]
    public void Interpret_WithPublisher_MissingGameId_PublishesError()
    {
        var manager = new GameManager(Ioc.Resolve<IocScope>("Scopes.Current"));
        try
        {
            var publisher = new CollectingPublisher();
            var interpreter = new CommandMessageInterpreter(manager, new TestCommandResolver());

            interpreter.Interpret(CommandMessageSerializer.TryParse("{\"command\":\"Cmd\"}")!, publisher);
            interpreter.Interpret(CommandMessageSerializer.TryParse("{\"command\":null}")!, publisher);

            Assert.Empty(manager.Games);

            Assert.Equal(2, publisher.Published.Count);
            Assert.All(publisher.Published, response => Assert.Equal("error", response.Status));
            Assert.All(publisher.Published, response => Assert.Equal("missing gameId", response.Error));
            Assert.Equal("Cmd", publisher.Published[0].Command);
            Assert.Equal(string.Empty, publisher.Published[1].Command);
        }
        finally
        {
            manager.Dispose();
        }
    }

    [Fact]
    public async Task Endpoint_ValidMessage_ClientReceivesOkResponse()
    {
        var manager = new GameManager(Ioc.Resolve<IocScope>("Scopes.Current"));
        try
        {
            var resolver = new TestCommandResolver();
            resolver.Register("Ws.Command", _ => new ActionCommand(() => { }));

            using var services = CreateServices(new CommandMessageInterpreter(manager, resolver));
            var (server, client) = CreateSocketPair();
            using (server)
            using (client)
            {
                var context = CreateContext(server, services);
                var handlerTask = WebSocketEndpoint.HandleAsync(context);

                await SendTextAsync(client, "{\"command\":\"Ws.Command\",\"gameId\":\"g1\"}");
                var response = await ReceiveResponseAsync(client);

                Assert.NotNull(response);
                Assert.Equal("ok", response.Status);
                Assert.Equal("Ws.Command", response.Command);
                Assert.Equal("g1", response.GameId);
                Assert.Equal("Ws.Command", response.Command);
                Assert.Equal("g1", response.GameId);

                await CloseClientAsync(client);
                await handlerTask;
            }
        }
        finally
        {
            manager.Dispose();
        }
    }

    [Fact]
    public async Task Endpoint_FailingCommand_ClientReceivesError_ConnectionStaysOpen()
    {
        var manager = new GameManager(Ioc.Resolve<IocScope>("Scopes.Current"));
        try
        {
            var resolver = new TestCommandResolver();
            resolver.Register("Ws.Bad", _ => new ActionCommand(() => throw new InvalidOperationException("boom")));
            resolver.Register("Ws.Good", _ => new ActionCommand(() => { }));

            using var services = CreateServices(new CommandMessageInterpreter(manager, resolver));
            var (server, client) = CreateSocketPair();
            using (server)
            using (client)
            {
                var context = CreateContext(server, services);
                var handlerTask = WebSocketEndpoint.HandleAsync(context);

                await SendTextAsync(client, "{\"command\":\"Ws.Bad\",\"gameId\":\"g1\"}");
                var error = await ReceiveResponseAsync(client);

                Assert.NotNull(error);
                Assert.Equal("error", error.Status);
                Assert.Equal("boom", error.Error);

                await SendTextAsync(client, "{\"command\":\"Ws.Good\",\"gameId\":\"g1\"}");
                var ok = await ReceiveResponseAsync(client);

                Assert.NotNull(ok);
                Assert.Equal("ok", ok.Status);

                await CloseClientAsync(client);
                await handlerTask;
            }
        }
        finally
        {
            manager.Dispose();
        }
    }

    [Fact]
    public async Task Endpoint_UnknownCommand_ClientReceivesErrorResponse()
    {
        var manager = new GameManager(Ioc.Resolve<IocScope>("Scopes.Current"));
        try
        {
            using var services = CreateServices(new CommandMessageInterpreter(manager, new TestCommandResolver()));
            var (server, client) = CreateSocketPair();
            using (server)
            using (client)
            {
                var context = CreateContext(server, services);
                var handlerTask = WebSocketEndpoint.HandleAsync(context);

                await SendTextAsync(client, "{\"command\":\"Ws.Missing\",\"gameId\":\"g1\"}");
                var response = await ReceiveResponseAsync(client);

                Assert.NotNull(response);
                Assert.Equal("error", response.Status);
                Assert.Equal("Ws.Missing", response.Command);
                Assert.False(string.IsNullOrEmpty(response.Error));

                await CloseClientAsync(client);
                await handlerTask;
            }
        }
        finally
        {
            manager.Dispose();
        }
    }

    [Fact]
    public async Task Endpoint_InvalidJson_ClientReceivesError_ConnectionStaysOpen()
    {
        var manager = new GameManager(Ioc.Resolve<IocScope>("Scopes.Current"));
        try
        {
            var resolver = new TestCommandResolver();
            resolver.Register("Ws.Good", _ => new ActionCommand(() => { }));

            using var services = CreateServices(new CommandMessageInterpreter(manager, resolver));
            var (server, client) = CreateSocketPair();
            using (server)
            using (client)
            {
                var context = CreateContext(server, services);
                var handlerTask = WebSocketEndpoint.HandleAsync(context);

                await SendTextAsync(client, "no-json");
                var error = await ReceiveResponseAsync(client);

                Assert.NotNull(error);
                Assert.Equal("error", error.Status);
                Assert.Equal("invalid message format", error.Error);

                await SendTextAsync(client, "{\"command\":\"Ws.Good\",\"gameId\":\"g1\"}");
                var ok = await ReceiveResponseAsync(client);

                Assert.NotNull(ok);
                Assert.Equal("ok", ok.Status);

                await CloseClientAsync(client);
                await handlerTask;
            }
        }
        finally
        {
            manager.Dispose();
        }
    }

    [Fact]
    public async Task Endpoint_MissingGameId_ClientReceivesError()
    {
        var manager = new GameManager(Ioc.Resolve<IocScope>("Scopes.Current"));
        try
        {
            using var services = CreateServices(new CommandMessageInterpreter(manager, new TestCommandResolver()));
            var (server, client) = CreateSocketPair();
            using (server)
            using (client)
            {
                var context = CreateContext(server, services);
                var handlerTask = WebSocketEndpoint.HandleAsync(context);

                await SendTextAsync(client, "{\"command\":\"Ws.Command\"}");
                var response = await ReceiveResponseAsync(client);

                Assert.NotNull(response);
                Assert.Equal("error", response.Status);
                Assert.Equal("missing gameId", response.Error);
                Assert.Equal("Ws.Command", response.Command);

                await CloseClientAsync(client);
                await handlerTask;
            }
        }
        finally
        {
            manager.Dispose();
        }
    }

    [Fact]
    public async Task Endpoint_FiftyMessages_AllOkResponsesDelivered()
    {
        var manager = new GameManager(Ioc.Resolve<IocScope>("Scopes.Current"));
        try
        {
            var resolver = new TestCommandResolver();
            resolver.Register("Ws.Command", _ => new ActionCommand(() => { }));

            using var services = CreateServices(new CommandMessageInterpreter(manager, resolver));
            var (server, client) = CreateSocketPair();
            using (server)
            using (client)
            {
                var context = CreateContext(server, services);
                var handlerTask = WebSocketEndpoint.HandleAsync(context);

                for (var i = 0; i < 50; i++)
                {
                    await SendTextAsync(client, "{\"command\":\"Ws.Command\",\"gameId\":\"g1\"}");
                }

                var responses = new List<ResponseMessage>();
                for (var i = 0; i < 50; i++)
                {
                    var parsed = await ReceiveResponseAsync(client);
                    Assert.NotNull(parsed);
                    responses.Add(parsed);
                }

                await CloseClientAsync(client);
                await handlerTask;

                Assert.Equal(50, responses.Count);
                Assert.All(responses, response => Assert.Equal("ok", response.Status));
                Assert.All(responses, response => Assert.Equal("g1", response.GameId));
            }
        }
        finally
        {
            manager.Dispose();
        }
    }

    [Fact]
    public async Task Endpoint_ConnectionLimitExceeded_Returns429()
    {
        var manager = new GameManager(Ioc.Resolve<IocScope>("Scopes.Current"));
        try
        {
            var registry = new ConnectionRegistry(maxConnectionsPerClient: 1);
            Assert.True(registry.TryRegister("p1"));

            using var services = CreateServices(new CommandMessageInterpreter(manager, new TestCommandResolver()), registry);
            var (server, client) = CreateSocketPair();
            using (server)
            using (client)
            {
                var context = CreateContext(server, services, clientId: "p1");

                await WebSocketEndpoint.HandleAsync(context);

                Assert.Equal(StatusCodes.Status429TooManyRequests, context.Response.StatusCode);
            }
        }
        finally
        {
            manager.Dispose();
        }
    }

    [Fact]
    public async Task Endpoint_ReconnectAfterRelease_IsAllowed()
    {
        var manager = new GameManager(Ioc.Resolve<IocScope>("Scopes.Current"));
        try
        {
            var resolver = new TestCommandResolver();
            resolver.Register("Ws.Command", _ => new ActionCommand(() => { }));

            var registry = new ConnectionRegistry(maxConnectionsPerClient: 1);

            using var services = CreateServices(new CommandMessageInterpreter(manager, resolver), registry);

            var (firstServer, firstClient) = CreateSocketPair();
            using (firstServer)
            using (firstClient)
            {
                var firstContext = CreateContext(firstServer, services, clientId: "p1");
                var firstHandler = WebSocketEndpoint.HandleAsync(firstContext);

                await CloseClientAsync(firstClient);
                await firstHandler;
            }

            var (secondServer, secondClient) = CreateSocketPair();
            using (secondServer)
            using (secondClient)
            {
                var secondContext = CreateContext(secondServer, services, clientId: "p1");
                var secondHandler = WebSocketEndpoint.HandleAsync(secondContext);

                await SendTextAsync(secondClient, "{\"command\":\"Ws.Command\",\"gameId\":\"g1\"}");
                var response = await ReceiveResponseAsync(secondClient);

                Assert.NotNull(response);
                Assert.Equal("ok", response.Status);

                await CloseClientAsync(secondClient);
                await secondHandler;

                Assert.Equal(StatusCodes.Status200OK, secondContext.Response.StatusCode);
            }
        }
        finally
        {
            manager.Dispose();
        }
    }
}
