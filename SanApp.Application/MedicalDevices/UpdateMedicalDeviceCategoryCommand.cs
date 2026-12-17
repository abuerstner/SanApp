using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.MedicalDevices;

public sealed record UpdateMedicalDeviceCategoryCommand(
    Guid Id,
    string Name,
    bool IsActive,
    byte[]? ImageData,
    string? ImageContentType)
    : ICommand<OperationResult<MedicalDeviceCategoryResult>>;