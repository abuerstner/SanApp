using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Vehicles;

public sealed record RecordVehicleTripCommand(
    Guid VehicleId,
    DateTime StartedAt,
    DateTime EndedAt,
    int StartMileage,
    int EndMileage,
    string Driver,
    string Reason) : ICommand<OperationResult<VehicleTripResult>>;