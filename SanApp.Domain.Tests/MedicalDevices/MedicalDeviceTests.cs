using SanApp.Domain.MedicalDevices;

namespace SanApp.Domain.Tests.MedicalDevices;

public sealed class MedicalDeviceTests
{
    private static readonly DateOnly CurrentDate = new(2026, 12, 10);

    [Fact]
    public void Status_uses_decommissioning_and_lock_reasons_before_due_dates()
    {
        var device = CreateDevice(CurrentDate.AddDays(-1));

        Assert.Equal(DeviceStatus.Overdue, device.Status);
        Assert.True(device.Lock(CurrentDate, 2));
        Assert.Equal(DeviceStatus.Defective, device.Status);
        Assert.True(device.Decommission(CurrentDate, 2));
        Assert.Equal(DeviceStatus.Decommissioned, device.Status);
        Assert.False(device.IsOperational);
        Assert.False(device.Unlock(CurrentDate, 2));
    }

    [Fact]
    public void Only_operational_and_due_soon_devices_are_operational()
    {
        var operational = CreateDevice(CurrentDate.AddYears(1));
        var dueSoon = CreateDevice(CurrentDate.AddMonths(1));
        var overdue = CreateDevice(CurrentDate);
        var defective = CreateDevice(CurrentDate.AddYears(1));
        var decommissioned = CreateDevice(CurrentDate.AddYears(1));
        Assert.True(defective.Lock(CurrentDate, 2));
        Assert.True(decommissioned.Decommission(CurrentDate, 2));

        Assert.True(operational.IsOperational);
        Assert.True(dueSoon.IsOperational);
        Assert.False(overdue.IsOperational);
        Assert.False(defective.IsOperational);
        Assert.False(decommissioned.IsOperational);
    }

    [Fact]
    public void Status_uses_calendar_months_for_warning_boundaries()
    {
        var today = new DateOnly(2026, 1, 31);
        var dueIn45Days = CreateDevice(today.AddDays(45), today);
        var dueIn75DaysWithTwoMonthWarning = CreateDevice(today.AddDays(75), today);
        var dueIn75DaysWithThreeMonthWarning = CreateDevice(today.AddDays(75), today, warningMonths: 3);
        var onTwoMonthBoundary = CreateDevice(today.AddMonths(2), today);

        Assert.Equal(DeviceStatus.DueSoon, dueIn45Days.Status);
        Assert.Equal(DeviceStatus.Operational, dueIn75DaysWithTwoMonthWarning.Status);
        Assert.Equal(DeviceStatus.DueSoon, dueIn75DaysWithThreeMonthWarning.Status);
        Assert.Equal(DeviceStatus.DueSoon, onTwoMonthBoundary.Status);
    }

    [Fact]
    public void Zero_warning_months_does_not_warn_until_due_date()
    {
        var dueTomorrow = CreateDevice(CurrentDate.AddDays(1), warningMonths: 0);
        var dueToday = CreateDevice(CurrentDate, warningMonths: 0);

        Assert.Equal(DeviceStatus.Operational, dueTomorrow.Status);
        Assert.Equal(DeviceStatus.Overdue, dueToday.Status);
    }

    [Fact]
    public void Warning_period_beyond_the_maximum_date_does_not_overflow()
    {
        var today = new DateOnly(9999, 12, 1);
        var device = CreateDevice(DateOnly.MaxValue, today, warningMonths: int.MaxValue);

        Assert.Equal(DeviceStatus.DueSoon, device.Status);
    }

    [Fact]
    public void Inspection_outside_supported_date_range_is_rejected_without_mutation()
    {
        var device = CreateDevice(CurrentDate.AddYears(1), intervalMonths: int.MaxValue);

        var result = device.TryRecordInspection(
            CurrentDate, "Prüfstelle", InspectionOutcome.Passed, "Prüfung", CurrentDate, 2,
            out var inspection, out var error);

        Assert.False(result);
        Assert.Null(inspection);
        Assert.Equal("Das nächste Prüfdatum liegt außerhalb des gültigen Datumsbereichs.", error);
        Assert.Empty(device.Inspections);
        Assert.Equal(CurrentDate.AddYears(1), device.NextInspectionDueDate);
    }

    [Fact]
    public void Manual_and_inspection_locks_are_independent()
    {
        var device = CreateDevice(CurrentDate.AddYears(1));
        Assert.True(device.Lock(CurrentDate, 2));
        Assert.True(device.TryRecordInspection(
            CurrentDate,
            "Prüfstelle",
            InspectionOutcome.Failed,
            "Sichtprüfung",
            CurrentDate,
            2,
            out _,
            out _));
        Assert.True(device.Unlock(CurrentDate, 2));
        Assert.Equal(DeviceStatus.Defective, device.Status);
        Assert.True(device.Lock(CurrentDate, 2));

        Assert.True(device.TryRecordInspection(
            CurrentDate.AddDays(1),
            "Prüfstelle",
            InspectionOutcome.PassedWithDeficiencies,
            "Nachprüfung",
            CurrentDate,
            2,
            out _,
            out _));
        Assert.Equal(DeviceStatus.Defective, device.Status);

        Assert.True(device.Unlock(CurrentDate, 2));
        Assert.Equal(DeviceStatus.Operational, device.Status);
    }

    [Fact]
    public void Same_day_inspections_are_accepted_and_applied_in_recording_order()
    {
        var device = CreateDevice(CurrentDate.AddYears(1));

        Assert.True(device.TryRecordInspection(
            CurrentDate,
            "Prüfstelle",
            InspectionOutcome.Failed,
            "Erstprüfung",
            CurrentDate,
            2,
            out _,
            out _));
        Assert.True(device.TryRecordInspection(
            CurrentDate,
            "Prüfstelle",
            InspectionOutcome.Passed,
            "Nachprüfung",
            CurrentDate,
            2,
            out _,
            out _));

        Assert.Equal(2, device.Inspections.Count);
        Assert.Equal(DeviceStatus.Operational, device.Status);
        Assert.False(device.IsInspectionLocked);
    }

    [Fact]
    public void Older_inspection_is_rejected_without_changing_history_or_due_date()
    {
        var device = CreateDevice(CurrentDate.AddYears(1));
        var lastInspectionDate = CurrentDate.AddDays(-2);
        Assert.True(device.TryRecordInspection(
            lastInspectionDate,
            "Prüfstelle",
            InspectionOutcome.Passed,
            "Sichtprüfung",
            CurrentDate,
            2,
            out _,
            out _));
        var dueDateBeforeRejectedInspection = device.NextInspectionDueDate;

        var result = device.TryRecordInspection(
            lastInspectionDate.AddDays(-1),
            "Prüfstelle",
            InspectionOutcome.Passed,
            "Ältere Prüfung",
            CurrentDate,
            2,
            out var inspection,
            out var error);

        Assert.False(result);
        Assert.Null(inspection);
        Assert.Equal("Das Prüfdatum darf nicht vor dem Datum der zuletzt erfassten Prüfung liegen.", error);
        Assert.Single(device.Inspections);
        Assert.Equal(dueDateBeforeRejectedInspection, device.NextInspectionDueDate);
    }

    [Theory]
    [InlineData(2024, 2, 29, 12, 2025, 2, 28)]
    [InlineData(2026, 1, 31, 1, 2026, 2, 28)]
    [InlineData(2026, 1, 31, 2, 2026, 3, 31)]
    public void Inspection_interval_calculates_month_end_and_leap_year_dates(
        int year,
        int month,
        int day,
        int intervalMonths,
        int expectedYear,
        int expectedMonth,
        int expectedDay)
    {
        var interval = new InspectionInterval(intervalMonths);

        var nextDueDate = interval.CalculateNextDueDate(new DateOnly(year, month, day));

        Assert.Equal(new DateOnly(expectedYear, expectedMonth, expectedDay), nextDueDate);
    }

    [Fact]
    public void Recording_inspection_saves_calculated_due_date_on_history_and_device()
    {
        var device = CreateDevice(CurrentDate.AddYears(1), intervalMonths: 12);
        var inspectionDate = new DateOnly(2024, 2, 29);

        Assert.True(device.TryRecordInspection(
            inspectionDate,
            "Prüfstelle",
            InspectionOutcome.Passed,
            "Sichtprüfung",
            CurrentDate,
            2,
            out var inspection,
            out _));

        var expectedDueDate = new DateOnly(2025, 2, 28);
        Assert.NotNull(inspection);
        Assert.Equal(expectedDueDate, inspection.NextInspectionDueDate);
        Assert.Equal(expectedDueDate, device.NextInspectionDueDate);
        Assert.Equal(DeviceStatus.Overdue, device.Status);
    }

    [Fact]
    public void Settings_default_to_two_warning_months_and_twelve_month_interval()
    {
        var settings = MedicalDeviceSettings.CreateDefault();

        Assert.Equal(1, settings.Id);
        Assert.Equal(2, settings.WarningMonths);
        Assert.Equal(12, settings.DefaultInspectionIntervalMonths);
        Assert.False(settings.Update(-1, 12));
        Assert.False(settings.Update(2, 0));
        Assert.Equal(2, settings.WarningMonths);
        Assert.Equal(12, settings.DefaultInspectionIntervalMonths);
    }

    [Fact]
    public void Inventory_number_normalizes_whitespace_and_case_for_uniqueness()
    {
        Assert.True(InventoryNumber.TryCreate("  med   123  ", out var first));
        Assert.True(InventoryNumber.TryCreate("MED 123", out var second));

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal("med 123", first.Value);
        Assert.Equal(first.NormalizedValue, second.NormalizedValue);
        Assert.False(InventoryNumber.TryCreate(" ", out _));
    }

    [Theory]
    [InlineData("id")]
    [InlineData("inventory")]
    [InlineData("serial")]
    [InlineData("manufacturer")]
    [InlineData("model")]
    [InlineData("category")]
    [InlineData("assignment")]
    [InlineData("interval")]
    [InlineData("warning")]
    public void Medical_device_creation_rejects_each_invalid_value(string invalidValue)
    {
        var id = invalidValue == "id" ? default : MedicalDeviceId.New();
        InventoryNumber? inventoryNumber = invalidValue == "inventory" ? null : CreateInventoryNumber();
        DeviceLocationAssignment? assignment = invalidValue == "assignment" ? null : CreateAssignment();
        var serialNumber = invalidValue == "serial" ? " " : "SN-001";
        var manufacturer = invalidValue == "manufacturer" ? " " : "Hersteller";
        var model = invalidValue == "model" ? " " : "Modell";
        var category = invalidValue == "category" ? null : CreateCategory();
        var interval = invalidValue == "interval" ? default : new InspectionInterval(12);
        var warningMonths = invalidValue == "warning" ? -1 : 2;

        var result = MedicalDevice.TryCreate(
            id,
            inventoryNumber,
            serialNumber,
            manufacturer,
            model,
            category,
            new DateOnly(2024, 1, 1),
            assignment,
            interval,
            CurrentDate.AddYears(1),
            CurrentDate,
            warningMonths,
            out var device);

        Assert.False(result);
        Assert.Null(device);
    }

    [Fact]
    public void Updating_details_changes_searchable_fields_and_preserves_inspection_history()
    {
        var device = CreateDevice(CurrentDate.AddYears(1));
        Assert.True(device.TryRecordInspection(
            CurrentDate,
            "Prüfstelle",
            InspectionOutcome.Passed,
            "Sichtprüfung",
            CurrentDate,
            2,
            out var inspection,
            out _));
        var inspectionDueDate = inspection!.NextInspectionDueDate;
        var inventoryNumber = CreateInventoryNumber("MED-002");
        var assignment = CreateAssignment(DeviceAssignmentType.Vehicle, " RTW ", "  123  ");
        var nextDueDate = new DateOnly(2027, 1, 15);

        var result = device.UpdateDetails(
            inventoryNumber,
            " SN-002 ",
            " Hersteller Neu ",
            " Modell Neu ",
            CreateCategory(" Kategorie Neu "),
            new DateOnly(2025, 2, 1),
            assignment,
            new InspectionInterval(6),
            nextDueDate,
            CurrentDate,
            2);

        Assert.True(result);
        Assert.Equal("MED-002", device.InventoryNumber.Value);
        Assert.Equal("SN-002", device.SerialNumber);
        Assert.Equal("Hersteller Neu", device.Manufacturer);
        Assert.Equal("Modell Neu", device.Model);
        Assert.Equal("Kategorie Neu", device.Category.Name);
        Assert.Equal(new DateOnly(2025, 2, 1), device.AcquisitionOrCommissioningDate);
        Assert.Equal("RTW", device.LocationOrAssignment.Label);
        Assert.Equal("123", device.LocationOrAssignment.Reference);
        Assert.Equal(6, device.InspectionInterval.Months);
        Assert.Equal(nextDueDate, device.NextInspectionDueDate);
        Assert.Equal(DeviceStatus.DueSoon, device.Status);
        Assert.Single(device.Inspections);
        Assert.Equal(inspectionDueDate, device.Inspections.Single().NextInspectionDueDate);
    }

    [Theory]
    [InlineData("decommissioned")]
    [InlineData("inventory")]
    [InlineData("serial")]
    [InlineData("manufacturer")]
    [InlineData("model")]
    [InlineData("category")]
    [InlineData("assignment")]
    [InlineData("interval")]
    [InlineData("warning")]
    public void Updating_details_rejects_invalid_values_without_changing_details(string invalidValue)
    {
        var device = CreateDevice(CurrentDate.AddYears(1));
        var originalDueDate = device.NextInspectionDueDate;
        var inventoryNumber = invalidValue == "inventory" ? null : CreateInventoryNumber("MED-002");
        var assignment = invalidValue == "assignment" ? null : CreateAssignment();
        var serialNumber = invalidValue == "serial" ? " " : "SN-002";
        var manufacturer = invalidValue == "manufacturer" ? " " : "Hersteller Neu";
        var model = invalidValue == "model" ? " " : "Modell Neu";
        var category = invalidValue == "category" ? null : CreateCategory("Kategorie Neu");
        var interval = invalidValue == "interval" ? default : new InspectionInterval(6);
        var warningMonths = invalidValue == "warning" ? -1 : 2;
        if (invalidValue == "decommissioned")
        {
            Assert.True(device.Decommission(CurrentDate, 2));
        }

        var result = device.UpdateDetails(
            inventoryNumber,
            serialNumber,
            manufacturer,
            model,
            category,
            new DateOnly(2025, 2, 1),
            assignment,
            interval,
            new DateOnly(2027, 1, 15),
            CurrentDate,
            warningMonths);

        Assert.False(result);
        Assert.Equal("MED-001", device.InventoryNumber.Value);
        Assert.Equal("Hersteller", device.Manufacturer);
        Assert.Equal(originalDueDate, device.NextInspectionDueDate);
    }

    [Theory]
    [InlineData("inspector")]
    [InlineData("notes")]
    [InlineData("outcome")]
    [InlineData("warning")]
    public void Inspection_rejects_invalid_metadata_without_mutating_device(string invalidValue)
    {
        var device = CreateDevice(CurrentDate.AddYears(1));
        var inspector = invalidValue == "inspector" ? " " : "Prüfstelle";
        var notes = invalidValue == "notes" ? " " : "Sichtprüfung";
        var outcome = invalidValue == "outcome" ? (InspectionOutcome)999 : InspectionOutcome.Passed;
        var warningMonths = invalidValue == "warning" ? -1 : 2;

        var result = device.TryRecordInspection(
            CurrentDate,
            inspector,
            outcome,
            notes,
            CurrentDate,
            warningMonths,
            out var inspection,
            out var error);

        Assert.False(result);
        Assert.Null(inspection);
        Assert.Equal("Die Prüfungsangaben sind ungültig.", error);
        Assert.Empty(device.Inspections);
        Assert.Equal(CurrentDate.AddYears(1), device.NextInspectionDueDate);
    }

    [Fact]
    public void Decommissioned_device_rejects_inspection_and_all_further_transitions()
    {
        var device = CreateDevice(CurrentDate.AddYears(1));
        Assert.True(device.Decommission(CurrentDate, 2));

        var inspectionResult = device.TryRecordInspection(
            CurrentDate,
            "Prüfstelle",
            InspectionOutcome.Passed,
            "Sichtprüfung",
            CurrentDate,
            2,
            out var inspection,
            out var error);

        Assert.False(inspectionResult);
        Assert.Null(inspection);
        Assert.Equal("Ausgemusterte Geräte können nicht mehr geändert werden.", error);
        Assert.Empty(device.Inspections);
        Assert.False(device.Lock(CurrentDate, 2));
        Assert.False(device.Unlock(CurrentDate, 2));
        Assert.False(device.Decommission(CurrentDate, 2));
    }

    [Fact]
    public void Lock_unlock_and_decommission_reject_invalid_transitions_and_warning_values()
    {
        var device = CreateDevice(CurrentDate.AddYears(1));
        Assert.False(device.Unlock(CurrentDate, 2));
        Assert.False(device.Lock(CurrentDate, -1));
        Assert.True(device.Lock(CurrentDate, 2));
        Assert.False(device.Lock(CurrentDate, 2));
        Assert.False(device.Unlock(CurrentDate, -1));
        Assert.True(device.Unlock(CurrentDate, 2));
        Assert.True(device.Decommission(CurrentDate, 2));
        Assert.False(device.Decommission(CurrentDate, 2));

        var activeDevice = CreateDevice(CurrentDate.AddYears(1));
        Assert.False(activeDevice.Decommission(CurrentDate, -1));
    }

    [Fact]
    public void Status_cache_refresh_reports_changes_and_rejects_negative_warning_periods()
    {
        var device = CreateDevice(CurrentDate.AddMonths(3));

        Assert.False(device.RefreshStatusCache(CurrentDate, 2));
        Assert.Equal(DeviceStatus.Operational, device.CalculateStatus(CurrentDate, 2));
        Assert.True(device.RefreshStatusCache(CurrentDate.AddMonths(4), 2));
        Assert.Equal(DeviceStatus.Overdue, device.Status);
        Assert.Throws<ArgumentOutOfRangeException>(() => device.RefreshStatusCache(CurrentDate, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => device.CalculateStatus(CurrentDate, -1));
    }

    [Fact]
    public void Location_assignment_rejects_unknown_types_and_blank_labels_and_normalizes_reference()
    {
        Assert.False(DeviceLocationAssignment.TryCreate((DeviceAssignmentType)999, "RTW", null, out var unknownType));
        Assert.Null(unknownType);
        Assert.False(DeviceLocationAssignment.TryCreate(DeviceAssignmentType.FreeText, "  ", null, out var blankLabel));
        Assert.Null(blankLabel);

        Assert.True(DeviceLocationAssignment.TryCreate(
            DeviceAssignmentType.Vehicle, "  RTW  ", "  F-123  ", out var assignment));
        Assert.NotNull(assignment);
        Assert.Equal("RTW", assignment.Label);
        Assert.Equal("F-123", assignment.Reference);
        Assert.True(DeviceLocationAssignment.TryCreate(
            DeviceAssignmentType.FreeText, "Sanitätsraum", "  ", out var noReference));
        Assert.Null(noReference!.Reference);
    }

    [Fact]
    public void Value_objects_reject_invalid_intervals_and_device_ids_and_restore_inventory_values()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new InspectionInterval(0));
        Assert.Throws<ArgumentException>(() => new MedicalDeviceId(Guid.Empty));
        Assert.NotEqual(Guid.Empty, MedicalDeviceId.New().Value);

        var restored = InventoryNumber.FromStoredValue("  med   123  ");
        Assert.Equal("med 123", restored.Value);
        Assert.Equal("MED 123", restored.NormalizedValue);
        Assert.Throws<InvalidOperationException>(() => InventoryNumber.FromStoredValue(" "));
    }

    [Fact]
    public void Medical_device_settings_validate_creation_and_update_values()
    {
        Assert.False(MedicalDeviceSettings.TryCreate(-1, 12, out var negativeWarning));
        Assert.Null(negativeWarning);
        Assert.False(MedicalDeviceSettings.TryCreate(2, 0, out var invalidInterval));
        Assert.Null(invalidInterval);
        Assert.True(MedicalDeviceSettings.TryCreate(0, 6, out var settings));
        Assert.NotNull(settings);
        Assert.True(settings.Update(3, 24));
        Assert.Equal(3, settings.WarningMonths);
        Assert.Equal(24, settings.DefaultInspectionIntervalMonths);
        Assert.False(settings.Update(-1, 24));
        Assert.False(settings.Update(3, 0));
        Assert.Equal(3, settings.WarningMonths);
        Assert.Equal(24, settings.DefaultInspectionIntervalMonths);
    }

    [Fact]
    public void Medical_device_categories_normalize_names_and_can_be_deactivated_without_deleting_the_record()
    {
        Assert.True(MedicalDeviceCategory.TryCreate(MedicalDeviceCategoryId.New(), "  Defibrillator  ", out var category));
        Assert.NotNull(category);
        Assert.Equal("Defibrillator", category.Name);
        Assert.Equal("DEFIBRILLATOR", category.NormalizedName);
        Assert.True(category.TryUpdate("  AED  ", false));
        Assert.Equal("AED", category.Name);
        Assert.Equal("AED", category.NormalizedName);
        Assert.False(category.IsActive);
        Assert.False(category.TryUpdate(" ", true));
        Assert.Equal("AED", category.Name);
        Assert.False(category.IsActive);
        Assert.False(MedicalDeviceCategory.TryCreate(MedicalDeviceCategoryId.New(), new string('x', 101), out _));
    }

    private static MedicalDevice CreateDevice(
        DateOnly dueDate,
        DateOnly? currentDate = null,
        int warningMonths = 2,
        int intervalMonths = 12)
    {
        Assert.True(InventoryNumber.TryCreate("MED-001", out var inventoryNumber));
        Assert.True(DeviceLocationAssignment.TryCreate(
            DeviceAssignmentType.FreeText,
            "Sanitätsraum",
            null,
            out var assignment));
        Assert.True(MedicalDevice.TryCreate(
            MedicalDeviceId.New(),
            inventoryNumber,
            "SN-001",
            "Hersteller",
            "Modell",
            CreateCategory(),
            new DateOnly(2024, 1, 1),
            assignment,
            new InspectionInterval(intervalMonths),
            dueDate,
            currentDate ?? CurrentDate,
            warningMonths,
            out var device));
        Assert.NotNull(device);
        return device;
    }

    private static MedicalDeviceCategory CreateCategory(string name = "Defibrillator")
    {
        Assert.True(MedicalDeviceCategory.TryCreate(MedicalDeviceCategoryId.New(), name, out var category));
        return category!;
    }

    private static InventoryNumber CreateInventoryNumber(string value = "MED-001")
    {
        Assert.True(InventoryNumber.TryCreate(value, out var inventoryNumber));
        return inventoryNumber!;
    }

    private static DeviceLocationAssignment CreateAssignment(
        DeviceAssignmentType type = DeviceAssignmentType.FreeText,
        string label = "Sanitätsraum",
        string? reference = null)
    {
        Assert.True(DeviceLocationAssignment.TryCreate(type, label, reference, out var assignment));
        return assignment!;
    }
}