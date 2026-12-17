using Microsoft.Extensions.Hosting;
using SpaceBattle.Server.Application;

namespace SpaceBattle.Server.Infrastructure.Persistence;

public class GameStatePersistence
{
    private readonly GameManager _manager;
    private readonly GameStateStore _store;
    private readonly string _path;

    public GameStatePersistence(GameManager manager, GameStateStore store, string path)
    {
        _manager = manager;
        _store = store;
        _path = path;
    }

    public void Attach(IHostApplicationLifetime lifetime)
    {
        lifetime.ApplicationStarted.Register(Load);
        lifetime.ApplicationStopping.Register(Save);
    }

    public void Save()
    {
        var snapshots = _manager.Games.Select(game => new GameSnapshot
        {
            Id = game.Id,
            Values = game.GameItem.Snapshot()
                .ToDictionary(pair => pair.Key, pair => StoredValue.From(pair.Value)),
        });

        _store.Save(_path, snapshots);
    }

    public void Load()
    {
        foreach (var snapshot in _store.Load(_path))
        {
            var game = _manager.GetOrCreate(snapshot.Id);
            foreach (var pair in snapshot.Values)
            {
                game.GameItem.SetValue(pair.Key, pair.Value.ToObject());
            }
        }
    }
}
