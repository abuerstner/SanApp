using Cortex.Mediator.Queries;
using SanApp.Application.Common.Results;

namespace SanApp.Application.MedicalDevices;

public sealed record GetDueAndOverdueMedicalDevicesQuery
    : IQuery<OperationResult<DueDevicesNotificationResult>>;