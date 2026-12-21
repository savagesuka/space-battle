using System.Diagnostics;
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
using Xunit.Abstractions;

namespace SpaceBattle.Tests;

public class ThroughputTests
{
    private const int WsTotal = 1_000;
    private const int WsDocumentedFloorMessagesPerSecond = 500;
    private const int CoreTotal = 30_000;
    private const int CoreDocumentedFloorMessagesPerSecond = 10_000;

    private readonly ITestOutputHelper _output;

    public ThroughputTests(ITestOutputHelper output)
    {
        _output = output;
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
    public void Pipeline_ProcessesTensOfThousandsMessagesPerSecond()
    {
        var root = Ioc.Resolve<IocScope>("Scopes.Current");
        var manager = new GameManager(root);
        try
        {
            var executed = 0L;
            var resolver = new TestCommandResolver();
            resolver.Register("Load.Work", _ => new ActionCommand(() => Interlocked.Increment(ref executed)));

            var interpreter = new CommandMessageInterpreter(manager, resolver);
            var game = manager.GetOrCreate("g1");
            var json = "{\"command\":\"Load.Work\",\"gameId\":\"g1\"}";

            var stopwatch = Stopwatch.StartNew();

            for (var i = 0; i < CoreTotal; i++)
            {
                var message = CommandMessageSerializer.TryParse(json);
                Assert.NotNull(message);
                interpreter.Interpret(message);
            }

            Assert.True(WaitUntil(() => Volatile.Read(ref executed) == CoreTotal, 30_000));

            stopwatch.Stop();
            var messagesPerSecond = CoreTotal / stopwatch.Elapsed.TotalSeconds;

            _output.WriteLine($"pipeline core throughput: {messagesPerSecond:F0} msg/s over {CoreTotal} messages");

            Assert.True(
                messagesPerSecond >= CoreDocumentedFloorMessagesPerSecond,
                $"pipeline throughput {messagesPerSecond:F0} msg/s is below the documented floor of {CoreDocumentedFloorMessagesPerSecond} msg/s");
        }
        finally
        {
            manager.Dispose();
        }
    }

    [Fact]
    public async Task WebSocketTransport_Throughput_WithResponses()
    {
        var root = Ioc.Resolve<IocScope>("Scopes.Current");
        var manager = new GameManager(root);
        try
        {
            var executed = 0L;
            var resolver = new TestCommandResolver();
            resolver.Register("Load.Work", _ => new ActionCommand(() => Interlocked.Increment(ref executed)));

            var interpreter = new CommandMessageInterpreter(manager, resolver);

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

            using (server)
            using (client)
            {
                var context = new DefaultHttpContext();
                context.Features.Set<IHttpWebSocketFeature>(new FakeWebSocketFeature(server));
                using var services = new ServiceCollection()
                    .AddSingleton(interpreter)
                    .BuildServiceProvider();
                context.RequestServices = services;

                var handlerTask = WebSocketEndpoint.HandleAsync(context);
                var stopwatch = Stopwatch.StartNew();

                for (var i = 0; i < WsTotal; i++)
                {
                    await client.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes("{\"command\":\"Load.Work\",\"gameId\":\"g1\"}")), WebSocketMessageType.Text, true, CancellationToken.None);
                }

                var buffer = new byte[65536];
                var responses = 0;
                while (responses < WsTotal)
                {
                    var result = await client.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        break;
                    }

                    var response = ResponseMessageSerializer.TryParse(Encoding.UTF8.GetString(buffer, 0, result.Count));
                    Assert.NotNull(response);
                    Assert.Equal("ok", response.Status);
                    responses++;
                }

                stopwatch.Stop();

                Assert.Equal(WsTotal, responses);
                Assert.True(WaitUntil(() => Volatile.Read(ref executed) == WsTotal, 5000));

                await client.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "client-done", CancellationToken.None);
                while (true)
                {
                    var result = await client.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        break;
                    }
                }

                await handlerTask;

                var messagesPerSecond = WsTotal / stopwatch.Elapsed.TotalSeconds;
                _output.WriteLine($"websocket transport throughput: {messagesPerSecond:F0} msg/s over {WsTotal} messages (send + ok-response round trip)");

                Assert.True(
                    messagesPerSecond >= WsDocumentedFloorMessagesPerSecond,
                    $"websocket transport throughput {messagesPerSecond:F0} msg/s is below the documented floor of {WsDocumentedFloorMessagesPerSecond} msg/s");
            }
        }
        finally
        {
            manager.Dispose();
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
}
