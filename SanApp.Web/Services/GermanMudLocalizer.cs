using Microsoft.Extensions.Localization;
using MudBlazor;

namespace SanApp.Web.Services;

public sealed class GermanMudLocalizer : MudLocalizer
{
    private static readonly IReadOnlyDictionary<string, string> Translations = new Dictionary<string, string>
    {
        ["MudDataGrid_AddFilter"] = "Filter hinzufügen",
        ["MudDataGrid_Apply"] = "Anwenden",
        ["MudDataGrid_Cancel"] = "Abbrechen",
        ["MudDataGrid_Clear"] = "Zurücksetzen",
        ["MudDataGrid_Filter"] = "Filtern",
        ["MudDataGrid_FilterValue"] = "Filterwert",
        ["MudDataGrid_Operator"] = "Operator",
        ["MudDataGrid_Value"] = "Wert",
        ["MudDataGrid_Contains"] = "Enthält",
        ["MudDataGrid_NotContains"] = "Enthält nicht",
        ["MudDataGrid_Equals"] = "Ist gleich",
        ["MudDataGrid_NotEquals"] = "Ist nicht gleich",
        ["MudDataGrid_StartsWith"] = "Beginnt mit",
        ["MudDataGrid_EndsWith"] = "Endet mit",
        ["MudDataGrid_Is"] = "Ist",
        ["MudDataGrid_IsNot"] = "Ist nicht",
        ["MudDataGrid_IsEmpty"] = "Ist leer",
        ["MudDataGrid_IsNotEmpty"] = "Ist nicht leer",
        ["MudDataGrid_IsAfter"] = "Ist nach",
        ["MudDataGrid_IsOnOrAfter"] = "Ist am oder nach",
        ["MudDataGrid_IsBefore"] = "Ist vor",
        ["MudDataGrid_IsOnOrBefore"] = "Ist am oder vor",
        ["MudDataGrid_EqualSign"] = "Ist gleich",
        ["MudDataGrid_NotEqualSign"] = "Ist ungleich",
        ["MudDataGrid_LessThanSign"] = "Kleiner als",
        ["MudDataGrid_LessThanOrEqualSign"] = "Kleiner oder gleich",
        ["MudDataGrid_GreaterThanSign"] = "Größer als",
        ["MudDataGrid_GreaterThanOrEqualSign"] = "Größer oder gleich",
        ["MudDataGrid_True"] = "Wahr",
        ["MudDataGrid_False"] = "Falsch",
        ["MudDataGridPager_RowsPerPage"] = "Zeilen pro Seite:",
        ["MudDataGridPager_InfoFormat"] = "{0}-{1} von {2}",
        ["MudDataGridPager_AllItems"] = "Alle",
        ["MudDataGridPager_FirstPage"] = "Erste Seite",
        ["MudDataGridPager_PreviousPage"] = "Vorherige Seite",
        ["MudDataGridPager_NextPage"] = "Nächste Seite",
        ["MudDataGridPager_LastPage"] = "Letzte Seite"
    };

    public override LocalizedString this[string key] =>
        Translations.TryGetValue(key, out var translation)
            ? new LocalizedString(key, translation)
            : base[key];
}