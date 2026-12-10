using SanApp.Domain.Roles;
using SanApp.Domain.Specifications;

namespace SanApp.Application.Roles;

public sealed class RoleByNormalizedNameSpecification : Specification<Role>
{
    public RoleByNormalizedNameSpecification(string normalizedName, RoleId? excludedRoleId = null)
    {
        ApplyCriteria(role => role.NormalizedName == normalizedName
            && (excludedRoleId == null || role.Id != excludedRoleId.Value));
    }
}
