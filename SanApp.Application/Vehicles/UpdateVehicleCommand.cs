using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Vehicles;

public sealed record UpdateVehicleCommand(
    Guid Id,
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
    bool RemoveImage = false,
    int? CurrentMileage = null) : ICommand<OperationResult<VehicleResult>>;