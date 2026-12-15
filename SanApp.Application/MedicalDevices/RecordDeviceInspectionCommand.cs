using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;
using SanApp.Domain.MedicalDevices;

namespace SanApp.Application.MedicalDevices;

public sealed record RecordDeviceInspectionCommand(
    Guid MedicalDeviceId,
    DateOnly InspectionDate,
    string InspectorOrOrganization,
    InspectionOutcome Outcome,
    string InspectionTypeAndNotes) : ICommand<OperationResult>;