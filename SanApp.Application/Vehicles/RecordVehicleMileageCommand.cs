using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Vehicles;

public sealed record RecordVehicleMileageCommand(Guid VehicleId, DateOnly RecordedDate, int Mileage)
    : ICommand<OperationResult<VehicleMileageResult>>;