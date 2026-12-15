namespace SanApp.Domain.MedicalDevices;

public sealed class MedicalDeviceSettings
{
    private MedicalDeviceSettings()
    {
    }

    private MedicalDeviceSettings(int warningMonths, int defaultInspectionIntervalMonths)
    {
        Id = 1;
        WarningMonths = warningMonths;
        DefaultInspectionIntervalMonths = defaultInspectionIntervalMonths;
    }

    public int Id { get; private set; }

    public int WarningMonths { get; private set; }

    public int DefaultInspectionIntervalMonths { get; private set; }

    public static bool TryCreate(
        int warningMonths,
        int defaultInspectionIntervalMonths,
        out MedicalDeviceSettings? settings)
    {
        settings = null;
        if (warningMonths < 0 || defaultInspectionIntervalMonths <= 0)
        {
            return false;
        }

        settings = new MedicalDeviceSettings(warningMonths, defaultInspectionIntervalMonths);
        return true;
    }

    public static MedicalDeviceSettings CreateDefault() => new(2, 12);

    public bool Update(int warningMonths, int defaultInspectionIntervalMonths)
    {
        if (warningMonths < 0 || defaultInspectionIntervalMonths <= 0)
        {
            return false;
        }

        WarningMonths = warningMonths;
        DefaultInspectionIntervalMonths = defaultInspectionIntervalMonths;
        return true;
    }
}