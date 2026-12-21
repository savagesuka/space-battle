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

    private sealed class ThrowingWebSocketFeature : IHttpWebSocketFeature
    {
        public bool IsWebSocketRequest => true;

        public Task<WebSocket> AcceptAsync(WebSocketAcceptContext context)
            => throw new InvalidOperationException("accept failed");
    }

    private sealed class FailingWriteStream : Stream
    {
        private readonly Channel<byte[]> _fromPeer;

        private byte[] _current = Array.Empty<byte>();
        private int _offset;

        public FailingWriteStream(Channel<byte[]> fromPeer)
        {
            _fromPeer = fromPeer;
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

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new InvalidOperationException("send failed");

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => throw new InvalidOperationException("send failed");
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
        Assert.Equal("ok", parsedOk.Status);
        Assert.Equal("g1", parsedOk.GameId);
        Assert.Null(parsedOk.Error);

        Assert.NotNull(parsedError);
        Assert.Equal("error", parsedError.Status);
        Assert.Equal("boom", parsedError.Error);

        Assert.Null(ResponseMessageSerializer.TryParse("no-json"));
    }

    [Fact]
    public void RespondingCommand_Success_PublishesOk()
    {
        var responses = new List<ResponseMessage>();
        var publisher = new CollectingPublisher(responses);
        var executed = false;

        new RespondingCommand(new ActionCommand(() => executed = true), publisher, "Cmd", "g1").Execute();

        Assert.True(executed);
        var response = Assert.Single(responses);
        Assert.Equal("ok", response.Status);
        Assert.Equal("Cmd", response.Command);
    }

    [Fact]
    public void RespondingCommand_Failure_PublishesErrorAndRethrows()
    {
        var responses = new List<ResponseMessage>();
        var publisher = new CollectingPublisher(responses);

        Assert.Throws<InvalidOperationException>(
            () => new RespondingCommand(new ActionCommand(() => throw new InvalidOperationException("boom")), publisher, "Cmd", "g1").Execute());

        var response = Assert.Single(responses);
        Assert.Equal("error", response.Status);
        Assert.Equal("boom", response.Error);
    }

    private sealed class CollectingPublisher(List<ResponseMessage> responses) : IResponsePublisher
    {
        public void Publish(ResponseMessage response)
        {
            responses.Add(response);
        }
    }

    [Fact]
    public void ConnectionRegistry_AnonymousUnlimited_PerClientLimit_ReleaseRemovesZeroKeys()
    {
        var registry = new ConnectionRegistry(maxConnectionsPerClient: 1);

        Assert.True(registry.TryRegister(null));
        Assert.True(registry.TryRegister(null));
        registry.Release(null);
        Assert.Equal(0, registry.TrackedClientCount);

        Assert.True(registry.TryRegister("p1"));
        Assert.False(registry.TryRegister("p1"));
        registry.Release("p1");
        Assert.Equal(0, registry.TrackedClientCount);
        Assert.True(registry.TryRegister("p1"));
        registry.Release("p1");
        Assert.Equal(0, registry.TrackedClientCount);
    }

    [Fact]
    public void ConnectionRegistry_Release_WhenMultipleConnections_DecrementsWithoutRemovingKey()
    {
        var registry = new ConnectionRegistry(maxConnectionsPerClient: 2);

        Assert.True(registry.TryRegister("p1"));
        Assert.True(registry.TryRegister("p1"));
        Assert.False(registry.TryRegister("p1"));
        Assert.Equal(1, registry.TrackedClientCount);

        registry.Release("p1");
        Assert.Equal(1, registry.TrackedClientCount);
        Assert.True(registry.TryRegister("p1"));

        registry.Release("p1");
        Assert.Equal(1, registry.TrackedClientCount);
        registry.Release("p1");
        Assert.Equal(0, registry.TrackedClientCount);
    }

    [Fact]
    public async Task ConnectionRegistry_ConcurrentRegisterRelease_NoLostSlotsNoExceptions()
    {
        var registry = new ConnectionRegistry(maxConnectionsPerClient: 4);
        var unexpected = new System.Collections.Concurrent.ConcurrentQueue<Exception>();

        var workers = Enumerable.Range(0, 8).Select(t => Task.Run(() =>
        {
            for (var i = 0; i < 500; i++)
            {
                try
                {
                    registry.TryRegister("shared");
                    registry.Release("shared");
                }
                catch (Exception ex)
                {
                    unexpected.Enqueue(ex);
                }
            }
        })).ToArray();

        await Task.WhenAll(workers);

        Assert.Empty(unexpected);
        registry.Release("shared");
        Assert.Equal(0, registry.TrackedClientCount);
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

                await SendTextAsync(client, "{\"command\":null}");
                var nullResponse = await ReceiveResponseAsync(client);

                Assert.NotNull(nullResponse);
                Assert.Equal("error", nullResponse.Status);
                Assert.Equal(string.Empty, nullResponse.Command);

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
    public async Task Endpoint_AcceptFailure_ReleasesClientSlot()
    {
        var manager = new GameManager(Ioc.Resolve<IocScope>("Scopes.Current"));
        try
        {
            var registry = new ConnectionRegistry(maxConnectionsPerClient: 1);
            using var services = new ServiceCollection()
                .AddSingleton(new CommandMessageInterpreter(manager, new TestCommandResolver()))
                .AddSingleton(registry)
                .BuildServiceProvider();

            var context = new DefaultHttpContext();
            context.Features.Set<IHttpWebSocketFeature>(new ThrowingWebSocketFeature());
            context.Request.QueryString = QueryString.Create("clientId", "p1");
            context.RequestServices = services;

            await Assert.ThrowsAsync<InvalidOperationException>(() => WebSocketEndpoint.HandleAsync(context));

            Assert.Equal(0, registry.TrackedClientCount);
            Assert.True(registry.TryRegister("p1"));
        }
        finally
        {
            manager.Dispose();
        }
    }

    [Fact]
    public async Task Handler_SendFailure_CancelsReceiveLoop_NoSilentHang()
    {
        var manager = new GameManager(Ioc.Resolve<IocScope>("Scopes.Current"));
        try
        {
            var clientToServer = Channel.CreateUnbounded<byte[]>();
            var serverToClient = Channel.CreateUnbounded<byte[]>();

            var server = WebSocket.CreateFromStream(
                new FailingWriteStream(clientToServer),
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

            using (server)
            using (client)
            {
                var handler = new WebSocketHandler(server, new CommandMessageInterpreter(manager, new TestCommandResolver()));
                var handlerTask = handler.RunAsync(CancellationToken.None);

                await client.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes("{\"command\":\"X\"}")), WebSocketMessageType.Text, true, CancellationToken.None);

                await handlerTask.WaitAsync(TimeSpan.FromSeconds(5));
            }
        }
        finally
        {
            manager.Dispose();
        }
    }
}
