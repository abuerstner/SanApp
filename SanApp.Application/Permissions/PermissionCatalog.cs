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
    public const string MedicalDevicesView = "MedicalDevices.View";
    public const string MedicalDevicesManage = "MedicalDevices.Manage";
    public const string MedicalDevicesInspect = "MedicalDevices.Inspect";
    public const string MedicalDevicesConfigure = "MedicalDevices.Configure";
    public const string MedicalDevicesNotifications = "MedicalDevices.Notifications";
    public const string VehiclesView = "Vehicles.View";
    public const string VehiclesManage = "Vehicles.Manage";
    public const string VehiclesMaintain = "Vehicles.Maintain";
    public const string VehiclesConfigure = "Vehicles.Configure";
    public const string VehiclesNotifications = "Vehicles.Notifications";

    private static readonly IReadOnlyList<PermissionDefinition> Definitions = Array.AsReadOnly<PermissionDefinition>(
    [
        new(UsersView, "Benutzer ansehen", "Benutzerkonten und Profile anzeigen."),
        new(UsersManage, "Benutzer verwalten", "Benutzerkonten anlegen, bearbeiten, sperren und löschen."),
        new(RolesView, "Rollen ansehen", "Rollen und ihre Berechtigungen anzeigen."),
        new(RolesManage, "Rollen verwalten", "Rollen anlegen, bearbeiten, löschen und zuweisen."),
        new(PermissionsView, "Rechte ansehen", "Den verfügbaren Rechtekatalog anzeigen."),
        new(PermissionsManage, "Rechte verwalten", "Berechtigungen zu Rollen hinzufügen oder daraus entfernen."),
        new(MedicalDevicesView, "Medizinische Geräte ansehen", "Medizinische Geräte und ihre Prüfhistorien anzeigen."),
        new(MedicalDevicesManage, "Medizinische Geräte verwalten", "Medizinische Geräte anlegen, bearbeiten, sperren und ausmustern."),
        new(MedicalDevicesInspect, "Medizinische Geräte prüfen", "Prüfungen für medizinische Geräte erfassen."),
        new(MedicalDevicesConfigure, "Geräteeinstellungen verwalten", "Zentrale Prüf- und Vorwarneinstellungen ändern."),
        new(MedicalDevicesNotifications, "Gerätehinweise erhalten", "Fälligkeitshinweise für medizinische Geräte anzeigen und empfangen."),
        new(VehiclesView, "Fahrzeuge ansehen", "Fahrzeuge, Historien und verlastete Geräte anzeigen."),
        new(VehiclesManage, "Fahrzeuge verwalten", "Fahrzeuge und ihre Kilometerstände verwalten, sperren und ausmustern."),
        new(VehiclesMaintain, "Fahrzeuge warten", "Wartungen, Reparaturen und HU-Prüfungen dokumentieren."),
        new(VehiclesConfigure, "Fahrzeugeinstellungen verwalten", "Fahrzeugtypen und zentrale Vorwarneinstellungen verwalten."),
        new(VehiclesNotifications, "Fahrzeughinweise erhalten", "Fälligkeitshinweise für Wartungen und HU-Prüfungen anzeigen.")
    ]);

    public static IReadOnlyList<PermissionDefinition> All => Definitions;
}
