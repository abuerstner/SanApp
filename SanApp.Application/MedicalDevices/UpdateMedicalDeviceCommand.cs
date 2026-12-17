using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;
using SanApp.Domain.MedicalDevices;

namespace SanApp.Application.MedicalDevices;

public sealed record UpdateMedicalDeviceCommand(
    Guid Id,
    string SerialNumber,
    string Manufacturer,
    string Model,
    Guid CategoryId,
    DateOnly AcquisitionOrCommissioningDate,
    DeviceAssignmentType AssignmentType,
    string LocationLabel,
    string? LocationReference,
    int InspectionIntervalMonths,
    DateOnly NextInspectionDueDate,
    byte[]? ImageData = null,
    string? ImageContentType = null,
    bool RemoveImage = false) : ICommand<OperationResult<MedicalDeviceResult>>;