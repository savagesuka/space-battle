using System.Text.Json;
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
    public void Save_WritesVersionedDocument()
    {
        var path = Path.Combine(Path.GetTempPath(), $"versioned-{Guid.NewGuid():N}.json");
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

            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var root = document.RootElement;

            Assert.Equal(JsonValueKind.Object, root.ValueKind);
            Assert.Equal(2, root.GetProperty("Version").GetInt32());
            Assert.Equal(JsonValueKind.Array, root.GetProperty("Games").ValueKind);
            Assert.Equal("g1", root.GetProperty("Games")[0].GetProperty("Id").GetString());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Load_UnversionedArrayFile_IsMigratedAsLegacy()
    {
        var path = Path.Combine(Path.GetTempPath(), $"legacy-{Guid.NewGuid():N}.json");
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
            File.WriteAllText(path, JsonSerializer.Serialize(new[] { snapshot }));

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
    public void Load_UnknownFutureVersion_ThrowsWithClearMessage()
    {
        var path = Path.Combine(Path.GetTempPath(), $"future-{Guid.NewGuid():N}.json");
        var store = new GameStateStore();

        try
        {
            File.WriteAllText(path, "{\"Version\":99,\"Games\":[]}");

            var error = Assert.Throws<InvalidOperationException>(() => store.Load(path));

            Assert.Contains("99", error.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Load_ObjectWithoutVersion_Throws()
    {
        var path = Path.Combine(Path.GetTempPath(), $"noversion-{Guid.NewGuid():N}.json");
        var store = new GameStateStore();

        try
        {
            File.WriteAllText(path, "{\"Games\":[]}");

            Assert.Throws<InvalidOperationException>(() => store.Load(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Load_ScalarRoot_Throws()
    {
        var path = Path.Combine(Path.GetTempPath(), $"scalar-{Guid.NewGuid():N}.json");
        var store = new GameStateStore();

        try
        {
            File.WriteAllText(path, "5");

            Assert.Throws<InvalidOperationException>(() => store.Load(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Load_VersionedWithoutGames_Throws()
    {
        var path = Path.Combine(Path.GetTempPath(), $"nogames-{Guid.NewGuid():N}.json");
        var store = new GameStateStore();

        try
        {
            File.WriteAllText(path, "{\"Version\":1}");

            Assert.Throws<InvalidOperationException>(() => store.Load(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Load_GamesNotAnArray_Throws()
    {
        var path = Path.Combine(Path.GetTempPath(), $"notarray-{Guid.NewGuid():N}.json");
        var store = new GameStateStore();

        try
        {
            File.WriteAllText(path, "{\"Version\":1,\"Games\":{}}");

            var error = Assert.Throws<InvalidOperationException>(() => store.Load(path));

            Assert.Contains("Games", error.Message);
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
