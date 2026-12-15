using Cortex.Mediator.Queries;
using SanApp.Application.Common.Results;

namespace SanApp.Application.MedicalDevices;

public sealed record GetMedicalDeviceForManagementQuery(Guid Id)
    : IQuery<OperationResult<MedicalDeviceManagementResult>>;