using Cortex.Mediator.Queries;
using SanApp.Application.Common.Images;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Vehicles;

public sealed record GetVehicleTypeImageQuery(Guid VehicleTypeId)
    : IQuery<OperationResult<ImageFileResult>>;