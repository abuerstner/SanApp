using System.ComponentModel.DataAnnotations.Schema;
using SanApp.Domain.Common;
using SanApp.Domain.Permissions;
using SanApp.Domain.Roles.Events;

namespace SanApp.Domain.Roles;

public sealed class Role : AggregateRoot
{
    private readonly List<RolePermissionGrant> _permissionGrants = [];

    private Role()
    {
    }

    private Role(RoleId id, string name, bool isSystemProtected, DateTimeOffset createdAtUtc)
    {
        Id = id;
        Name = name.Trim();
        NormalizedName = Name.ToUpperInvariant();
        IsSystemProtected = isSystemProtected;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = createdAtUtc;
    }

    public RoleId Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string NormalizedName { get; private set; } = string.Empty;

    public bool IsSystemProtected { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public IReadOnlyCollection<RolePermissionGrant> PermissionGrants => _permissionGrants.AsReadOnly();

    [NotMapped]
    public string StableIdentity => IsSystemProtected ? "Administrator" : NormalizedName;

    public static bool TryCreate(
        RoleId id,
        string? name,
        bool isSystemProtected,
        DateTimeOffset createdAtUtc,
        out Role? role)
    {
        role = null;
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        role = new Role(id, name, isSystemProtected, createdAtUtc);
        return true;
    }

    public bool Rename(string? name, DateTimeOffset changedAtUtc)
    {
        if (IsSystemProtected || string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        Name = name.Trim();
        NormalizedName = Name.ToUpperInvariant();
        UpdatedAtUtc = changedAtUtc;
        return true;
    }

    public bool GrantPermission(PermissionKey permissionKey, DateTimeOffset grantedAtUtc)
    {
        if (_permissionGrants.Any(grant => grant.PermissionKey == permissionKey))
        {
            return false;
        }

        _permissionGrants.Add(new RolePermissionGrant(Id, permissionKey, grantedAtUtc));
        UpdatedAtUtc = grantedAtUtc;
        RaiseDomainEvent(new RolePermissionGrantedDomainEvent(Id, permissionKey));
        return true;
    }

    public bool RevokePermission(PermissionKey permissionKey, DateTimeOffset revokedAtUtc)
    {
        if (IsSystemProtected)
        {
            return false;
        }

        var grant = _permissionGrants.FirstOrDefault(item => item.PermissionKey == permissionKey);
        if (grant is null)
        {
            return false;
        }

        _permissionGrants.Remove(grant);
        UpdatedAtUtc = revokedAtUtc;
        RaiseDomainEvent(new RolePermissionRevokedDomainEvent(Id, permissionKey));
        return true;
    }

    public bool CanDelete(int assignedUserCount) => !IsSystemProtected && assignedUserCount == 0;
}
