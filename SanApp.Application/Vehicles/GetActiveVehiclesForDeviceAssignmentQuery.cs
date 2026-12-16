using Cortex.Mediator.Queries;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Vehicles;

public sealed record GetActiveVehiclesForDeviceAssignmentQuery
    : IQuery<OperationResult<IReadOnlyList<VehicleAssignmentOption>>>;

public sealed record VehicleAssignmentOption(Guid Id, string LicensePlate, string RadioCallSign);