using SanApp.Application.Common.Results;

namespace SanApp.Application.Vehicles;

internal static class VehicleOperationErrors
{
    public static OperationResult Failure(string code, string message, ResultErrorType type) =>
        OperationResult.Failure(new ResultError(code, message, type));

    public static OperationResult NotFound() =>
        Failure("Vehicles.NotFound", "Das Fahrzeug wurde nicht gefunden.", ResultErrorType.NotFound);

    public static OperationResult InvalidVehicle(string message = "Die Fahrzeugdaten sind ungültig.") =>
        Failure("Vehicles.InvalidVehicle", message, ResultErrorType.Validation);

    public static OperationResult TypeNotFound() =>
        Failure("Vehicles.TypeNotFound", "Der Fahrzeugtyp wurde nicht gefunden.", ResultErrorType.NotFound);

    public static OperationResult SettingsUnavailable() =>
        Failure("Vehicles.SettingsUnavailable", "Die zentralen Fahrzeugeinstellungen sind nicht verfügbar.", ResultErrorType.Unavailable);
}