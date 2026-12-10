namespace SanApp.Domain.Users;

public sealed class AdministratorAccessPolicy
{
    public bool CanRemoveAdministratorAccess(int activeAdministratorCount, bool targetIsActiveAdministrator)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(activeAdministratorCount);
        return !targetIsActiveAdministrator || activeAdministratorCount > 1;
    }
}
