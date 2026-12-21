using System.Text.Json;
using SpaceBattle.Server.Application.Serialization;
using SpaceBattle.Server.Infrastructure;
using Xunit;

namespace SpaceBattle.Tests;

public class ConnectionHubTests
{
    private sealed class RecordingSink : IConnectionSink
    {
        public List<string> Messages { get; } = new();

        public void Send(string json)
        {
            Messages.Add(json);
        }
    }

    [Fact]
    public void Register_ReceivesLastKnownState_AndBroadcastReachesAllSinks()
    {
        var hub = new ConnectionHub();
        hub.PublishState("g1", "state-1");
        var first = new RecordingSink();
        var second = new RecordingSink();

        hub.Register("c1", first);
        hub.Register("c2", second);

        Assert.Equal(["state-1"], first.Messages);
        Assert.Equal(["state-1"], second.Messages);
        Assert.Equal(2, hub.ConnectedCount);

        var broadcaster = new ConnectionHubGameStateBroadcaster(hub);
        broadcaster.Broadcast("g1", 3, new Dictionary<string, object> { ["hp"] = 5 });

        Assert.Equal(2, first.Messages.Count);
        using var document = JsonDocument.Parse(first.Messages[^1]);
        var root = document.RootElement;
        Assert.Equal("state", root.GetProperty("type").GetString());
        Assert.Equal("g1", root.GetProperty("gameId").GetString());
        Assert.Equal(3, root.GetProperty("step").GetInt64());
        Assert.Equal(5, root.GetProperty("state").GetProperty("hp").GetInt32());
    }

    [Fact]
    public void Unregister_RemovesOnlySameSink_AndHandlesMissingClients()
    {
        var hub = new ConnectionHub();
        var first = new RecordingSink();
        var second = new RecordingSink();
        hub.Register("c1", first);
        hub.Register("c1", second);

        hub.Unregister("c1", first);
        Assert.Equal(1, hub.ConnectedCount);

        hub.Unregister("missing", first);
        Assert.Equal(1, hub.ConnectedCount);

        hub.Unregister("c1", second);
        Assert.Equal(0, hub.ConnectedCount);
    }
}
