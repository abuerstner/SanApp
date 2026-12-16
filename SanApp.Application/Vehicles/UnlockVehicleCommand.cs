using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Vehicles;

public sealed record UnlockVehicleCommand(Guid VehicleId) : ICommand<OperationResult<VehicleResult>>;