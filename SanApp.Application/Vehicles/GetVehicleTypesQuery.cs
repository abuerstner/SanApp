using Cortex.Mediator.Queries;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Vehicles;

public sealed record GetVehicleTypesQuery(bool IncludeInactive = false)
    : IQuery<OperationResult<IReadOnlyList<VehicleTypeResult>>>;