using Cortex.Mediator.Queries;
using SanApp.Application.Common.Results;
using SanApp.Domain.MedicalDevices;

namespace SanApp.Application.MedicalDevices;

public sealed record GetMedicalDevicesQuery(
    string? SearchText = null,
    DeviceStatus? Status = null,
    Guid? CategoryId = null,
    string? Location = null,
    string? SortBy = null,
    bool Descending = false,
    int PageNumber = 1,
    int PageSize = 50) : IQuery<OperationResult<MedicalDeviceListResult>>;

public sealed record MedicalDeviceListResult(
    IReadOnlyList<MedicalDeviceResult> Devices,
    int TotalCount,
    int PageNumber,
    int PageSize);