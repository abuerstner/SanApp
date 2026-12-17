using System.Threading;
using System.Threading.Tasks;
using Cortex.Mediator.Queries;
using SanApp.Application.Authorization;
using SanApp.Application.Common.Persistence;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Domain.MedicalDevices;

namespace SanApp.Application.MedicalDevices;

public sealed class GetMedicalDeviceCategoriesQueryHandler(
    ICurrentUserAuthorization authorization,
    IRepository<MedicalDeviceCategory> categories)
    : IQueryHandler<GetMedicalDeviceCategoriesQuery, OperationResult<MedicalDeviceCategoriesResult>>
{
    public async Task<OperationResult<MedicalDeviceCategoriesResult>> Handle(
        GetMedicalDeviceCategoriesQuery query,
        CancellationToken cancellationToken)
    {
        var permission = await EnsurePermissionAsync(query, cancellationToken).ConfigureAwait(false);
        if (!permission.IsSuccess)
        {
            return OperationResult<MedicalDeviceCategoriesResult>.Failure(permission.Errors.ToArray());
        }

        var matches = await categories.ListAsync(
                new MedicalDeviceCategoriesSpecification(query.IncludeInactive, query.SelectedCategoryId), cancellationToken)
            .ConfigureAwait(false);
        return OperationResult<MedicalDeviceCategoriesResult>.Success(new MedicalDeviceCategoriesResult(
            matches.Select(MedicalDeviceCategoryResult.From).ToArray()));
    }

    private async Task<OperationResult> EnsurePermissionAsync(
        GetMedicalDeviceCategoriesQuery query,
        CancellationToken cancellationToken)
    {
        var view = await authorization.EnsurePermissionAsync(PermissionCatalog.MedicalDevicesView, cancellationToken)
            .ConfigureAwait(false);
        if (view.IsSuccess)
        {
            return view;
        }

        var manage = await authorization.EnsurePermissionAsync(PermissionCatalog.MedicalDevicesManage, cancellationToken)
            .ConfigureAwait(false);
        if (manage.IsSuccess)
        {
            return manage;
        }

        return await authorization.EnsurePermissionAsync(PermissionCatalog.MedicalDevicesConfigure, cancellationToken)
            .ConfigureAwait(false);
    }
}