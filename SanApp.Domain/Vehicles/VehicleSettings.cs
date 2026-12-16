namespace SanApp.Domain.Vehicles;

public sealed class VehicleSettings
{
    private VehicleSettings()
    {
    }

    private VehicleSettings(int warningMonths)
    {
        Id = 1;
        WarningMonths = warningMonths;
    }

    public int Id { get; private set; }

    public int WarningMonths { get; private set; }

    public static bool TryCreate(int warningMonths, out VehicleSettings? settings)
    {
        settings = null;
        if (warningMonths < 0)
        {
            return false;
        }

        settings = new VehicleSettings(warningMonths);
        return true;
    }

    public static VehicleSettings CreateDefault() => new(2);

    public bool Update(int warningMonths)
    {
        if (warningMonths < 0)
        {
            return false;
        }

        WarningMonths = warningMonths;
        return true;
    }
}