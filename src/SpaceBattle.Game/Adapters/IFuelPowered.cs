using SpaceBattle;

namespace SpaceBattle.Game;

public interface IFuelPowered
{
    int FuelLevel { get; set; }
    int FuelConsumption { get; }
}
