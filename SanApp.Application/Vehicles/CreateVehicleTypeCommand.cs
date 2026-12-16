using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Vehicles;

public sealed record CreateVehicleTypeCommand(string Name) : ICommand<OperationResult<VehicleTypeResult>>;