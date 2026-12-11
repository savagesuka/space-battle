using SpaceBattle;

namespace SpaceBattle.Game;

public class BurnFuelCommand : ICommand
{
    private readonly IFuelPowered _fuelPowered;

    public BurnFuelCommand(IFuelPowered fuelPowered)
    {
        _fuelPowered = fuelPowered;
    }

    public void Execute()
    {
        _fuelPowered.FuelLevel -= _fuelPowered.FuelConsumption;
    }
}
