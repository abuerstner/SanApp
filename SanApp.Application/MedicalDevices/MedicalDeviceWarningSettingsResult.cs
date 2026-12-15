namespace SanApp.Application.MedicalDevices;

public sealed record MedicalDeviceWarningSettingsResult(
    int WarningMonths,
    int DefaultInspectionIntervalMonths);