using SpaceBattle;

namespace SpaceBattle.Game;

public interface IMovingObject
{
    NVector Position { get; set; }
    NVector Velocity { get; }
}
