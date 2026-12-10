namespace SanApp.Application.Permissions;

public sealed record PermissionDefinition(string Key, string DisplayNameDe, string DescriptionDe);

public static class PermissionCatalog
{
    public const string UsersView = "Users.View";
    public const string UsersManage = "Users.Manage";
    public const string RolesView = "Roles.View";
    public const string RolesManage = "Roles.Manage";
    public const string PermissionsView = "Permissions.View";
    public const string PermissionsManage = "Permissions.Manage";

    private static readonly IReadOnlyList<PermissionDefinition> Definitions = Array.AsReadOnly<PermissionDefinition>(
    [
        new(UsersView, "Benutzer ansehen", "Benutzerkonten und Profile anzeigen."),
        new(UsersManage, "Benutzer verwalten", "Benutzerkonten anlegen, bearbeiten, sperren und löschen."),
        new(RolesView, "Rollen ansehen", "Rollen und ihre Berechtigungen anzeigen."),
        new(RolesManage, "Rollen verwalten", "Rollen anlegen, bearbeiten, löschen und zuweisen."),
        new(PermissionsView, "Rechte ansehen", "Den verfügbaren Rechtekatalog anzeigen."),
        new(PermissionsManage, "Rechte verwalten", "Berechtigungen zu Rollen hinzufügen oder daraus entfernen.")
    ]);

    public static IReadOnlyList<PermissionDefinition> All => Definitions;
}
