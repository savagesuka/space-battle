using SpaceBattle;

namespace SpaceBattle.Game;

public interface IRotatingObject
{
    Angle Angle { get; set; }
    Angle AngularVelocity { get; }
}
