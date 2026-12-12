using System.Text.Json;
using SpaceBattle.Server.Application.Serialization;
using Xunit;

namespace SpaceBattle.Tests;

public class CommandMessageSerializerTests
{
    [Fact]
    public void Serialize_Parse_Roundtrip()
    {
        var message = new CommandMessage
        {
            Command = "Commands.Move",
            GameId = "game-1",
            Args = JsonDocument.Parse("[1, \"x\"]").RootElement.Clone(),
        };

        var json = CommandMessageSerializer.Serialize(message);
        var parsed = CommandMessageSerializer.TryParse(json);

        Assert.NotNull(parsed);
        Assert.Equal("Commands.Move", parsed!.Command);
        Assert.Equal("game-1", parsed.GameId);
        Assert.Equal(JsonValueKind.Array, parsed.Args.ValueKind);
        Assert.Equal("[1, \"x\"]", message.Args.GetRawText());
    }

    [Fact]
    public void TryParse_InvalidJson_ReturnsNull()
    {
        Assert.Null(CommandMessageSerializer.TryParse("not a json"));
    }

    [Fact]
    public void TryParse_CaseInsensitiveProperties_AreBound()
    {
        var parsed = CommandMessageSerializer.TryParse("{\"command\":\"Commands.Move\",\"gameId\":\"g1\",\"args\":[1]}");

        Assert.NotNull(parsed);
        Assert.Equal("Commands.Move", parsed!.Command);
        Assert.Equal("g1", parsed.GameId);
        Assert.Equal(JsonValueKind.Array, parsed.Args.ValueKind);
    }

    [Fact]
    public void Serialize_Defaults_ProducesJson()
    {
        var json = CommandMessageSerializer.Serialize(new CommandMessage());

        Assert.Contains("\"Command\":\"\"", json);
        Assert.Contains("\"Args\":null", json);
    }
}
