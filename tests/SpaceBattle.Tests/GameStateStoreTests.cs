using SpaceBattle.Server.Infrastructure.Persistence;
using Xunit;

namespace SpaceBattle.Tests;

public class GameStateStoreTests
{
    [Fact]
    public void Save_Load_Roundtrip()
    {
        var path = Path.Combine(Path.GetTempPath(), $"store-{Guid.NewGuid():N}.json");
        var store = new GameStateStore();
        var snapshot = new GameSnapshot
        {
            Id = "g1",
            Values = new Dictionary<string, StoredValue>
            {
                ["Level"] = StoredValue.From(3),
            },
        };

        try
        {
            store.Save(path, [snapshot]);

            var loaded = store.Load(path);

            var restored = Assert.Single(loaded);
            Assert.Equal("g1", restored.Id);
            Assert.Equal(3, restored.Values["Level"].ToObject());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Load_MissingFile_ReturnsEmpty()
    {
        var path = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.json");
        var store = new GameStateStore();

        Assert.Empty(store.Load(path));
    }

    [Fact]
    public void Load_NullJson_ReturnsEmpty()
    {
        var path = Path.Combine(Path.GetTempPath(), $"null-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, "null");
        var store = new GameStateStore();

        try
        {
            Assert.Empty(store.Load(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
