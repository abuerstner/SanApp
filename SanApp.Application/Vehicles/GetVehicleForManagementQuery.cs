using Cortex.Mediator.Queries;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Vehicles;

public sealed record GetVehicleForManagementQuery(Guid VehicleId) : IQuery<OperationResult<VehicleResult>>;