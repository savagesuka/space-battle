using SpaceBattle.Game;
using SpaceBattle.Server.Infrastructure.Persistence;
using Xunit;

namespace SpaceBattle.Tests;

public class StoredValueTests
{
    [Fact]
    public void ToObject_Roundtrips_WithAssemblyQualifiedName()
    {
        var value = new[] { 1, 2, 3 };

        var stored = StoredValue.From(value);

        Assert.Equal(value, (int[])stored.ToObject());
    }

    [Fact]
    public void ToObject_TypeFromUnknownAssembly_ResolvesByFullNameFallback()
    {
        var stored = new StoredValue
        {
            Type = "SpaceBattle.Game.GameItem, Some.Renamed.Assembly",
            Data = System.Text.Json.JsonSerializer.SerializeToElement(new GameItem()),
        };

        var restored = Assert.IsType<GameItem>(stored.ToObject());

        Assert.NotNull(restored);
    }

    [Fact]
    public void ToObject_UnknownType_ThrowsWithClearMessage()
    {
        var stored = new StoredValue
        {
            Type = "Totally.Missing.Type, Nowhere",
            Data = System.Text.Json.JsonSerializer.SerializeToElement(0),
        };

        var error = Assert.Throws<InvalidOperationException>(stored.ToObject);

        Assert.Contains("Totally.Missing.Type", error.Message);
    }
}
