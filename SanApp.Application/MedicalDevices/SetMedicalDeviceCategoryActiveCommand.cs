using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.MedicalDevices;

public sealed record SetMedicalDeviceCategoryActiveCommand(Guid Id, bool IsActive)
    : ICommand<OperationResult<MedicalDeviceCategoryResult>>;