using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed record RecordVehicleMaintenanceCommand(
    Guid VehicleId,
    VehicleMaintenanceType Type,
    DateOnly PerformedDate,
    string Workshop,
    int MileageAtRecord,
    string OutcomeAndNotes,
    DateOnly? NextDueDate) : ICommand<OperationResult<VehicleMaintenanceResult>>;