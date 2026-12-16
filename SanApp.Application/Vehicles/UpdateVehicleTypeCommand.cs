using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Vehicles;

public sealed record UpdateVehicleTypeCommand(Guid Id, string Name, bool IsActive)
    : ICommand<OperationResult<VehicleTypeResult>>;