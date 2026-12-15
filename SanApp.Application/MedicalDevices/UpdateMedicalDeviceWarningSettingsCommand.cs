using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.MedicalDevices;

public sealed record UpdateMedicalDeviceWarningSettingsCommand(
    int WarningMonths,
    int DefaultInspectionIntervalMonths) : ICommand<OperationResult<MedicalDeviceWarningSettingsResult>>;