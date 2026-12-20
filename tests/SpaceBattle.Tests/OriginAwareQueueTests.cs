using System.Net.WebSockets;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SpaceBattle;
using SpaceBattle.Core;
using SpaceBattle.Server.Application;
using SpaceBattle.Server.Application.Serialization;
using SpaceBattle.Server.Infrastructure;
using Xunit;

namespace SpaceBattle.Tests;

public class OriginAwareQueueTests
{
    [Fact]
    public void ReceiveWithOrigin_PlainQueue_FallsBackToReceive()
    {
        var queue = new Mock<ICommandQueue>();
        var command = new ActionCommand(() => { });

        OriginAwareQueue.ReceiveWithOrigin(queue.Object, command, "origin");

        queue.Verify(q => q.Receive(command), Times.Once);
        Assert.Empty(OriginAwareQueue.SnapshotOrigins(queue.Object));
    }

    [Fact]
    public void ReceiveWithOrigin_OriginAwareQueueWithNullOrigin_FallsBackToReceive()
    {
        var queue = new CommandQueue();
        var command = new ActionCommand(() => { });

        OriginAwareQueue.ReceiveWithOrigin(queue, command, null);

        Assert.Equal(1, queue.Count);
        Assert.True(queue.TryTake(out var taken));
        Assert.Same(command, taken);
    }

    [Fact]
    public void ReceiveWithOrigin_OriginAwareQueue_UsesOrigin()
    {
        var queue = new CommandQueue();
        var command = new ActionCommand(() => { });

        OriginAwareQueue.ReceiveWithOrigin(queue, command, "origin");

        Assert.Equal(["origin"], OriginAwareQueue.SnapshotOrigins(queue));
    }

    [Fact]
    public void SnapshotOrigins_PlainQueue_ReturnsEmpty()
    {
        var queue = new Mock<ICommandQueue>();

        Assert.Empty(OriginAwareQueue.SnapshotOrigins(queue.Object));
    }
}

public class ConnectionRegistryTests
{
    [Fact]
    public void Anonymous_Unlimited_PerClientLimit_ReleaseAllowsReconnect()
    {
        var registry = new ConnectionRegistry(maxConnectionsPerClient: 1);

        Assert.True(registry.TryRegister(null));
        Assert.True(registry.TryRegister(null));
        registry.Release(null);
        Assert.Equal(0, registry.TrackedClientCount);

        Assert.True(registry.TryRegister("p1"));
        Assert.False(registry.TryRegister("p1"));
        registry.Release("p1");
        Assert.True(registry.TryRegister("p1"));
        registry.Release("p1");
        Assert.Equal(0, registry.TrackedClientCount);
    }

    [Fact]
    public void Release_RemovesZeroCountKeys_NoKeyLeaks()
    {
        var registry = new ConnectionRegistry(maxConnectionsPerClient: 2);

        for (var i = 0; i < 100; i++)
        {
            Assert.True(registry.TryRegister($"p{i % 10}"));
            Assert.True(registry.TryRegister($"p{i % 10}"));
            registry.Release($"p{i % 10}");
            registry.Release($"p{i % 10}");
        }

        Assert.Equal(0, registry.TrackedClientCount);
    }

    [Fact]
    public async Task ConcurrentRegisterRelease_NoLostSlotsNoExceptions()
    {
        var registry = new ConnectionRegistry(maxConnectionsPerClient: 4);
        var unexpected = new System.Collections.Concurrent.ConcurrentQueue<Exception>();

        var workers = Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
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
            registry.Release("p1");
        }
        finally
        {
            manager.Dispose();
        }
    }

    private sealed class ThrowingWebSocketFeature : IHttpWebSocketFeature
    {
        public bool IsWebSocketRequest => true;

        public Task<WebSocket> AcceptAsync(WebSocketAcceptContext context)
            => throw new InvalidOperationException("accept failed");
    }
}

public class WebSocketSendFailureTests
{
    private sealed class PipeStream : Stream
    {
        private readonly System.Threading.Channels.Channel<byte[]> _fromPeer;
        private readonly System.Threading.Channels.Channel<byte[]> _toPeer;

        private byte[] _current = Array.Empty<byte>();
        private int _offset;

        public PipeStream(System.Threading.Channels.Channel<byte[]> fromPeer, System.Threading.Channels.Channel<byte[]> toPeer)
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

    private sealed class FailingWriteStream : Stream
    {
        private readonly System.Threading.Channels.Channel<byte[]> _fromPeer;

        private byte[] _current = Array.Empty<byte>();
        private int _offset;

        public FailingWriteStream(System.Threading.Channels.Channel<byte[]> fromPeer)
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

    [Fact]
    public async Task Handler_SendFailure_CancelsReceiveLoop_NoSilentHang()
    {
        var manager = new GameManager(Ioc.Resolve<IocScope>("Scopes.Current"));
        try
        {
            var clientToServer = System.Threading.Channels.Channel.CreateUnbounded<byte[]>();
            var serverToClient = System.Threading.Channels.Channel.CreateUnbounded<byte[]>();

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
