using Cortex.Mediator.Queries;
using SanApp.Application.Common.Results;
using SanApp.Application.MedicalDevices;

namespace SanApp.Application.Vehicles;

public sealed record GetAssignableMedicalDevicesQuery : IQuery<OperationResult<IReadOnlyList<MedicalDeviceResult>>>;