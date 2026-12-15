using Cortex.Mediator.Commands;
using SanApp.Application.Common.Results;

namespace SanApp.Application.MedicalDevices;

public sealed record CreateMedicalDeviceCategoryCommand(string Name)
    : ICommand<OperationResult<MedicalDeviceCategoryResult>>;