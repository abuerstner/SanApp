namespace SanApp.Domain.Permissions;

public sealed class Permission
{
    private Permission()
    {
    }

    public Permission(PermissionId id, PermissionKey key, string displayNameDe, string descriptionDe)
    {
        Id = id;
        Key = key;
        DisplayNameDe = displayNameDe;
        DescriptionDe = descriptionDe;
        IsActive = true;
    }

    public PermissionId Id { get; private set; }

    public PermissionKey Key { get; private set; } = null!;

    public string DisplayNameDe { get; private set; } = string.Empty;

    public string DescriptionDe { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }
}
