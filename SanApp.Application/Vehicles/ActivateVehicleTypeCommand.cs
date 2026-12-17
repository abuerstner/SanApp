using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Vehicles;

public sealed record ActivateVehicleTypeCommand(Guid Id)
    : ICommand<OperationResult<VehicleTypeResult>>;