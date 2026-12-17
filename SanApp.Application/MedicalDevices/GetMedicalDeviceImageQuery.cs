using Cortex.Mediator.Queries;
using SanApp.Application.Common.Images;
using SanApp.Application.Common.Results;

namespace SanApp.Application.MedicalDevices;

public sealed record GetMedicalDeviceImageQuery(Guid MedicalDeviceId) : IQuery<OperationResult<ImageFileResult>>;