using System.Net.WebSockets;
using System.Text;
using System.Threading.Channels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Server.Application;
using SpaceBattle.Server.Application.Serialization;
using SpaceBattle.Server.Infrastructure;
using SpaceBattle.Server.Infrastructure.Persistence;
using Xunit;

namespace SpaceBattle.Tests;

public class ServerRestartE2ETests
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

    private sealed class FakeHostLifetime : IHostApplicationLifetime
    {
        private readonly CancellationTokenSource _started = new();
        private readonly CancellationTokenSource _stopping = new();
        private readonly CancellationTokenSource _stopped = new();

        public CancellationToken ApplicationStarted => _started.Token;

        public CancellationToken ApplicationStopping => _stopping.Token;

        public CancellationToken ApplicationStopped => _stopped.Token;

        public void StopApplication()
        {
        }

        public void FireStarted() => _started.Cancel();

        public void FireStopping() => _stopping.Cancel();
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

    private static DefaultHttpContext CreateContext(WebSocket socket, IServiceProvider services)
    {
        var context = new DefaultHttpContext();
        context.Features.Set<IHttpWebSocketFeature>(new FakeWebSocketFeature(socket));
        context.RequestServices = services;
        return context;
    }

    private static ServiceProvider CreateServices(CommandMessageInterpreter interpreter)
    {
        return new ServiceCollection()
            .AddSingleton(interpreter)
            .BuildServiceProvider();
    }

    private static TestCommandResolver CreateIncrementResolver()
    {
        var resolver = new TestCommandResolver();
        resolver.Register("Game.Increment", args =>
        {
            var item = (IGameItem)args[0];
            return new ActionCommand(() => item.SetValue("Counter", Convert.ToInt32(item.GetValue("Counter")) + 1));
        });
        return resolver;
    }

    private static async Task SendTextAsync(WebSocket client, string text)
    {
        await client.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(text)), WebSocketMessageType.Text, true, CancellationToken.None);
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
    public async Task ServerRestart_ContinuesGame_ThroughWebSocket()
    {
        var path = Path.Combine(Path.GetTempPath(), $"e2e-restart-{Guid.NewGuid():N}.json");
        var root = Ioc.Resolve<IocScope>("Scopes.Current");

        try
        {
            var firstManager = new GameManager(root);
            Task firstHandler;
            try
            {
                var firstResolver = CreateIncrementResolver();
                var firstInterpreter = new CommandMessageInterpreter(firstManager, firstResolver);
                var firstGame = firstManager.GetOrCreate("g1");
                firstGame.GameItem.SetValue("Counter", 0);

                var (firstServer, firstClient) = CreateSocketPair();
                using (firstServer)
                using (var firstClientScope = firstClient)
                {
                    using var services = CreateServices(firstInterpreter);
                    var firstContext = CreateContext(firstServer, services);
                    firstHandler = WebSocketEndpoint.HandleAsync(firstContext);

                    await SendTextAsync(firstClient, "{\"command\":\"Game.Increment\",\"gameId\":\"g1\"}");

                    Assert.True(WaitUntil(() => Convert.ToInt32(firstGame.GameItem.GetValue("Counter")) == 1, 2000));

                    await CloseClientAsync(firstClient);
                }

                var firstLifetime = new FakeHostLifetime();
                new GameStatePersistence(firstManager, new GameStateStore(), path).Attach(firstLifetime);
                firstLifetime.FireStopping();
            }
            finally
            {
                firstManager.Dispose();
            }

            await firstHandler;

            var secondManager = new GameManager(root);
            try
            {
                var secondResolver = CreateIncrementResolver();
                var secondInterpreter = new CommandMessageInterpreter(secondManager, secondResolver);
                new GameStatePersistence(secondManager, new GameStateStore(), path).Load();

                var secondGame = Assert.Single(secondManager.Games);

                var (secondServer, secondClient) = CreateSocketPair();
                using (secondServer)
                using (secondClient)
                {
                    using var services = CreateServices(secondInterpreter);
                    var secondContext = CreateContext(secondServer, services);
                    var secondHandler = WebSocketEndpoint.HandleAsync(secondContext);

                    await SendTextAsync(secondClient, "{\"command\":\"Game.Increment\",\"gameId\":\"g1\"}");

                    Assert.True(WaitUntil(() => Convert.ToInt32(secondGame.GameItem.GetValue("Counter")) == 2, 2000));

                    await CloseClientAsync(secondClient);
                    await secondHandler;
                }
            }
            finally
            {
                secondManager.Dispose();
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task TwoGamesTwoClients_DemoScenario_IndependentRouting()
    {
        var root = Ioc.Resolve<IocScope>("Scopes.Current");
        var manager = new GameManager(root);
        try
        {
            var resolver = CreateIncrementResolver();
            var interpreter = new CommandMessageInterpreter(manager, resolver);

            var first = manager.GetOrCreate("g1");
            var second = manager.GetOrCreate("g2");
            first.GameItem.SetValue("Counter", 0);
            second.GameItem.SetValue("Counter", 0);

            var (firstServer, firstClient) = CreateSocketPair();
            var (secondServer, secondClient) = CreateSocketPair();
            using (firstServer)
            using (secondServer)
            using (firstClient)
            using (secondClient)
            {
                using var services = CreateServices(interpreter);

                var firstHandler = WebSocketEndpoint.HandleAsync(CreateContext(firstServer, services));
                var secondHandler = WebSocketEndpoint.HandleAsync(CreateContext(secondServer, services));

                await SendTextAsync(firstClient, "{\"command\":\"Game.Increment\",\"gameId\":\"g1\"}");
                await SendTextAsync(firstClient, "{\"command\":\"Game.Increment\",\"gameId\":\"g2\"}");
                await SendTextAsync(secondClient, "{\"command\":\"Game.Increment\",\"gameId\":\"g2\"}");

                Assert.True(WaitUntil(() => Convert.ToInt32(first.GameItem.GetValue("Counter")) == 1, 2000));
                Assert.True(WaitUntil(() => Convert.ToInt32(second.GameItem.GetValue("Counter")) == 2, 2000));

                await CloseClientAsync(firstClient);
                await CloseClientAsync(secondClient);
                await firstHandler;
                await secondHandler;
            }
        }
        finally
        {
            manager.Dispose();
        }
    }
}
