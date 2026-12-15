namespace SanApp.Domain.MedicalDevices;

public sealed record InventoryNumber
{
    private InventoryNumber(string value, string normalizedValue)
    {
        Value = value;
        NormalizedValue = normalizedValue;
    }

    public string Value { get; }

    public string NormalizedValue { get; }

    public static InventoryNumber FromStoredValue(string value) =>
        TryCreate(value, out var inventoryNumber) && inventoryNumber is not null
            ? inventoryNumber
            : throw new InvalidOperationException("The stored inventory number is invalid.");

    public static bool TryCreate(string? value, out InventoryNumber? inventoryNumber)
    {
        inventoryNumber = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var trimmedValue = string.Join(' ', value.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        inventoryNumber = new InventoryNumber(trimmedValue, trimmedValue.ToUpperInvariant());
        return true;
    }
}