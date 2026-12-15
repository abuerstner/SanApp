using Cortex.Mediator.Queries;
using SanApp.Application.Common.Results;

namespace SanApp.Application.MedicalDevices;

public sealed record GetMedicalDeviceCategoriesQuery(
    bool IncludeInactive = false,
    Guid? SelectedCategoryId = null) : IQuery<OperationResult<MedicalDeviceCategoriesResult>>;

public sealed record MedicalDeviceCategoriesResult(IReadOnlyList<MedicalDeviceCategoryResult> Categories);