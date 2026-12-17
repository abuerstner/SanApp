using Cortex.Mediator.Queries;
using SanApp.Application.Common.Results;
using SanApp.Domain.Vehicles;

namespace SanApp.Application.Vehicles;

public sealed record GetVehiclesQuery(
    string? SearchText = null,
    VehicleStatus? Status = null,
    Guid? VehicleTypeId = null,
    string? SortBy = null,
    bool Descending = false,
    int PageNumber = 1,
    int PageSize = 50) : IQuery<OperationResult<VehicleListResult>>;

public sealed record VehicleListResult(
    IReadOnlyList<VehicleResult> Vehicles,
    int TotalCount,
    int PageNumber,
    int PageSize);