using System.Collections.Concurrent;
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

    [Fact]
    public async Task GameItem_IsThreadSafe_UnderParallelAccess()
    {
        var item = new GameItem();
        var exceptions = new ConcurrentQueue<Exception>();

        const int stableCount = 10;
        const int writeCount = 50;
        const int churnCount = 10;

        for (var i = 0; i < stableCount; i++)
        {
            item.SetValue($"stable{i}", i);
        }

        for (var i = 0; i < writeCount; i++)
        {
            item.SetValue($"write{i}", i);
        }

        for (var i = 0; i < churnCount; i++)
        {
            item.SetValue($"churn{i}", i);
        }

        var writers = Enumerable.Range(0, 4).Select(_ => Task.Run(() =>
        {
            try
            {
                for (var i = 0; i < 10_000; i++)
                {
                    item.SetValue($"write{i % writeCount}", i);
                }
            }
            catch (Exception ex)
            {
                exceptions.Enqueue(ex);
            }
        })).ToArray();

        var readers = Enumerable.Range(0, 2).Select(_ => Task.Run(() =>
        {
            try
            {
                for (var i = 0; i < 10_000; i++)
                {
                    var stable = item.GetValue($"stable{i % stableCount}");
                    var written = item.GetValue($"write{i % writeCount}");

                    if (stable is not int || written is not int)
                    {
                        exceptions.Enqueue(new InvalidOperationException("corrupted value"));
                    }
                }
            }
            catch (Exception ex)
            {
                exceptions.Enqueue(ex);
            }
        })).ToArray();

        var removers = Enumerable.Range(0, 2).Select(_ => Task.Run(() =>
        {
            try
            {
                for (var i = 0; i < 10_000; i++)
                {
                    item.RemoveValue($"churn{i % churnCount}");
                }
            }
            catch (Exception ex)
            {
                exceptions.Enqueue(ex);
            }
        })).ToArray();

        var snapshotters = Enumerable.Range(0, 2).Select(_ => Task.Run(() =>
        {
            try
            {
                for (var i = 0; i < 5_000; i++)
                {
                    foreach (var pair in item.Snapshot())
                    {
                        if (pair.Value is not int)
                        {
                            exceptions.Enqueue(new InvalidOperationException("corrupted snapshot"));
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                exceptions.Enqueue(ex);
            }
        })).ToArray();

        await Task.WhenAll(writers.Concat(readers).Concat(removers).Concat(snapshotters));

        Assert.Empty(exceptions);

        for (var i = 0; i < stableCount; i++)
        {
            Assert.Equal(i, item.GetValue($"stable{i}"));
        }

        for (var i = 0; i < writeCount; i++)
        {
            item.SetValue($"write{i}", i);
            Assert.Equal(i, item.GetValue($"write{i}"));
        }

        for (var i = 0; i < churnCount; i++)
        {
            Assert.False(item.HasValue($"churn{i}"));
        }
    }
}
