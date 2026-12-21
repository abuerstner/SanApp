using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Vehicles;

public sealed record CreateVehicleCommand(
    string LicensePlate,
    string RadioCallSign,
    Guid VehicleTypeId,
    string Manufacturer,
    string Model,
    int YearOfManufactureOrRegistration,
    DateOnly NextTechnicalInspectionDueDate,
    DateOnly? NextMaintenanceDueDate,
    byte[]? ImageData = null,
    string? ImageContentType = null,
    int CurrentMileage = 0) : ICommand<OperationResult<VehicleResult>>;