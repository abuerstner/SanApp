using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Vehicles;

public sealed record DecommissionVehicleCommand(Guid VehicleId, string Reason) : ICommand<OperationResult<VehicleResult>>;