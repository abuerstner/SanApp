namespace SanApp.Domain.MedicalDevices;

public readonly record struct InspectionInterval
{
    public int Months { get; }

    public InspectionInterval(int months)
    {
        if (months <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(months), "Das Prüfintervall muss mindestens einen Monat betragen.");
        }

        Months = months;
    }

    public DateOnly CalculateNextDueDate(DateOnly inspectionDate) => inspectionDate.AddMonths(Months);
}