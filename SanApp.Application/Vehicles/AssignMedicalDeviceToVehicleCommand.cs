using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Vehicles;

public sealed record AssignMedicalDeviceToVehicleCommand(Guid VehicleId, Guid MedicalDeviceId)
    : ICommand<OperationResult<VehicleResult>>;