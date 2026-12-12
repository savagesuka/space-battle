using SpaceBattle.Game;
using Xunit;

namespace SpaceBattle.Tests;

public class GameItemTests
{
    [Fact]
    public void GameItem_GetSetValue()
    {
        var item = new GameItem();
        item.SetValue("Location", new[] { 1, 2 });

        Assert.Equal(new[] { 1, 2 }, item.GetValue("Location"));
    }

    [Fact]
    public void GameItem_HasValue_ReturnsCorrectResult()
    {
        var item = new GameItem();
        Assert.False(item.HasValue("Velocity"));

        item.SetValue("Velocity", new[] { 1, 1 });
        Assert.True(item.HasValue("Velocity"));
    }

    [Fact]
    public void GameItem_RemoveValue_RemovesProperty()
    {
        var item = new GameItem();
        item.SetValue("Angle", 45);
        item.RemoveValue("Angle");

        Assert.False(item.HasValue("Angle"));
        Assert.Throws<InvalidOperationException>(() => item.GetValue("Angle"));
    }

    [Fact]
    public void GameItem_Snapshot_ReturnsIndependentCopy()
    {
        var item = new GameItem();
        item.SetValue("Level", 3);

        var snapshot = Assert.IsType<Dictionary<string, object>>(item.Snapshot());
        snapshot.Remove("Level");

        Assert.Equal(3, item.GetValue("Level"));
    }
}
