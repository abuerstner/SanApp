using Bunit;
using BunitTestContext = Bunit.BunitContext;
using System.Reflection;
using Cortex.Mediator;
using Cortex.Mediator.Commands;
using Cortex.Mediator.Queries;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;
using Moq;
using SanApp.Application.Common.Results;
using SanApp.Application.MedicalDevices;
using SanApp.Application.Permissions;
using SanApp.Application.Vehicles;
using SanApp.Domain.Vehicles;
using SanApp.Web.Components.Layout;
using SanApp.Web.Components.Pages.Vehicles;
using VehiclesPage = SanApp.Web.Components.Pages.Vehicles.Vehicles;

namespace SanApp.Web.Tests.Vehicles;

public sealed class VehiclePagesTests
{
    private static readonly Guid VehicleTypeId = Guid.Parse("e8e95768-4f20-4b9d-9c46-0cb3c1108598");
    private static readonly Guid VehicleId = Guid.Parse("96016917-f6b2-4ee7-9491-0efedc36a1ec");

    [Fact]
    public async Task Vehicle_list_shows_german_status_and_due_date_fields()
    {
        await using var context = CreateContext();
        var queries = new List<GetVehiclesQuery>();
        context.Services.AddSingleton(CreateMediator(queries: queries).Object);

        var page = context.Render<VehiclesPage>();

        Assert.Contains("Fahrzeuge", page.Markup);
        Assert.Contains("src=\"/pictures/RTW.jpeg\"", page.Markup);
        var vehicleLinks = page.FindComponents<MudLink>();
        Assert.Equal(3, vehicleLinks.Count);
        Assert.Contains(vehicleLinks, link => link.Markup.Contains("B-1234", StringComparison.Ordinal));
        Assert.Contains(vehicleLinks, link => link.Markup.Contains("Rotkreuz 1/83-1", StringComparison.Ordinal));
        Assert.All(vehicleLinks, link => Assert.True(link.Instance.OnClick.HasDelegate));
        Assert.DoesNotContain(page.FindAll("a"), link => link.TextContent.Trim() == "Details");
        Assert.Contains("Bedingt einsatzbereit", page.Markup);
        Assert.Contains("HU fällig am", page.Markup);
        Assert.Contains("15.06.2027", page.Markup);
        Assert.Contains("Kilometerstand", page.Markup);
        Assert.Contains("12.345 km", page.Markup);
        Assert.Single(queries);
    }

    [Fact]
    public async Task Vehicle_grid_uses_column_filter_menus_and_integrated_paging()
    {
        await using var context = CreateContext();
        var queries = new List<GetVehiclesQuery>();
        context.Services.AddSingleton(CreateMediator(queries: queries).Object);

        var page = context.Render<VehiclesPage>();
        var grid = page.FindComponent<MudDataGrid<VehicleResult>>();
        var typeColumn = Assert.Single(page.FindComponents<PropertyColumn<VehicleResult, string>>(),
            column => column.Instance.Title == "Typ");
        var statusColumn = Assert.Single(page.FindComponents<PropertyColumn<VehicleResult, VehicleStatus>>(),
            column => column.Instance.Title == "Status");

        Assert.True(grid.Instance.Filterable);
        Assert.Equal(DataGridFilterMode.ColumnFilterMenu, grid.Instance.FilterMode);
        Assert.Equal("60vh", grid.Instance.Height);
        Assert.True(grid.Instance.FixedHeader);
        Assert.NotNull(typeColumn.Instance.FilterTemplate);
        Assert.NotNull(statusColumn.Instance.FilterTemplate);
        Assert.Single(page.FindComponents<MudDataGridPager<VehicleResult>>());
        Assert.DoesNotContain("Sortieren nach", page.Markup);

        var query = Assert.Single(queries);
        Assert.Null(query.SearchText);
        Assert.Null(query.Status);
        Assert.Null(query.VehicleTypeId);
        Assert.Null(query.SortBy);
        Assert.Equal(1, query.PageNumber);
        Assert.Equal(200, query.PageSize);
    }

    [Fact]
    public async Task Vehicle_grid_loads_all_result_pages_and_applies_quick_search_locally()
    {
        await using var context = CreateContext();
        var vehicles = Enumerable.Range(1, 201)
            .Select(index => CreateVehicleResult() with
            {
                Id = Guid.NewGuid(),
                LicensePlate = $"B-{index:0000}"
            })
            .ToArray();
        var queries = new List<GetVehiclesQuery>();
        context.Services.AddSingleton(CreateMediator(queries: queries, vehicles: vehicles).Object);

        var page = context.Render<VehiclesPage>();
        var grid = page.FindComponent<MudDataGrid<VehicleResult>>();

        Assert.Equal(new[] { 1, 2 }, queries.Select(query => query.PageNumber));
        Assert.All(queries, query =>
        {
            Assert.Null(query.SearchText);
            Assert.Null(query.Status);
            Assert.Null(query.VehicleTypeId);
            Assert.Null(query.SortBy);
            Assert.Equal(200, query.PageSize);
        });
        Assert.Equal(201, grid.Instance.Items!.Count());
        Assert.True(grid.Instance.QuickFilter!(vehicles[0]));

        var search = page.FindComponents<MudTextField<string>>().Single(field => field.Instance.Label == "Suche");
        await page.InvokeAsync(() => search.Instance.ValueChanged.InvokeAsync("not-found"));

        Assert.False(grid.Instance.QuickFilter!(vehicles[0]));
        Assert.Equal(2, queries.Count);
    }

    [Theory]
    [InlineData(VehicleStatus.Operational, Color.Success, "Einsatzbereit")]
    [InlineData(VehicleStatus.ConditionallyOperational, Color.Warning, "Bedingt einsatzbereit")]
    [InlineData(VehicleStatus.Locked, Color.Error, "In Werkstatt / Gesperrt")]
    [InlineData(VehicleStatus.Decommissioned, Color.Default, "Ausgemustert")]
    public async Task Vehicle_list_shows_status_icon_with_matching_color_and_tooltip(
        VehicleStatus status,
        Color expectedColor,
        string expectedStatusText)
    {
        await using var context = CreateContext();
        context.Services.AddSingleton(CreateMediator(vehicleStatus: status).Object);

        var page = context.Render<VehiclesPage>();

        var tooltip = Assert.Single(page.FindComponents<MudTooltip>());
        var icon = tooltip.FindComponent<MudIcon>();
        Assert.Equal(expectedStatusText, tooltip.Instance.Text);
        Assert.Equal(expectedColor, icon.Instance.Color);
    }

    [Fact]
    public async Task Vehicle_details_link_opens_a_dialog_without_navigating()
    {
        await using var context = CreateContext();
        context.Services.AddSingleton(CreateMediator().Object);

        var page = context.Render<VehiclesPage>();
        var provider = page.FindComponent<MudDialogProvider>();
        var detailsLink = page.FindComponents<MudLink>().First();
        var openTask = page.InvokeAsync(() => detailsLink.Instance.OnClick.InvokeAsync(new MouseEventArgs()));

        provider.WaitForAssertion(() =>
        {
            Assert.Contains("Fahrtenbuch", provider.Markup);
            Assert.Contains("Schließen", provider.Markup);
            Assert.DoesNotContain("Zur Übersicht", provider.Markup);
        });
        Assert.Equal("http://localhost/", context.Services.GetRequiredService<NavigationManager>().Uri);

        await provider.FindAll("button").Single(button => button.TextContent.Trim() == "Schließen").ClickAsync();
        await openTask;
        provider.WaitForAssertion(() => Assert.Empty(provider.FindAll(".mud-dialog")));
    }

    [Fact]
    public async Task Vehicle_edit_action_opens_a_dialog_that_can_be_cancelled_without_navigating()
    {
        await using var context = CreateContext(manage: true);
        context.Services.AddSingleton(CreateMediator().Object);

        var page = context.Render<VehiclesPage>();
        var provider = page.FindComponent<MudDialogProvider>();
        var editButton = page.FindComponents<MudIconButton>()
            .Single(button => button.Instance.Icon == Icons.Material.Filled.Edit);
        var openTask = page.InvokeAsync(() => editButton.Instance.OnClick.InvokeAsync(new MouseEventArgs()));

        provider.WaitForAssertion(() =>
        {
            Assert.Contains("Fahrzeug bearbeiten", provider.Markup);
            Assert.Contains("Speichern", provider.Markup);
        });
        Assert.Equal("http://localhost/", context.Services.GetRequiredService<NavigationManager>().Uri);

        await provider.FindAll("button").Single(button => button.TextContent.Trim() == "Abbrechen").ClickAsync();
        await openTask;
        provider.WaitForAssertion(() => Assert.Empty(provider.FindAll(".mud-dialog")));
        Assert.Equal("http://localhost/", context.Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public async Task Vehicle_trip_action_opens_the_trip_dialog_with_vehicle_and_current_mileage()
    {
        await using var context = CreateContext(manage: true);
        context.Services.AddSingleton(CreateMediator().Object);

        var page = context.Render<VehiclesPage>();
        var provider = page.FindComponent<MudDialogProvider>();
        var tripButton = page.FindComponents<MudIconButton>()
            .Single(button => button.Instance.Icon == Icons.Material.Filled.AddRoad);
        var openTask = page.InvokeAsync(() => tripButton.Instance.OnClick.InvokeAsync(new MouseEventArgs()));

        provider.WaitForAssertion(() => Assert.Contains("Fahrtgrund", provider.Markup));
        var tripDialog = provider.FindComponent<VehicleTripDialog>();
        Assert.Equal(VehicleId, tripDialog.Instance.VehicleId);
        Assert.Equal(12_345, tripDialog.Instance.CurrentMileage);
        Assert.Equal(12_345, tripDialog.Instance.Form.StartMileage);
        Assert.Equal(12_345, tripDialog.Instance.Form.EndMileage);

        await provider.FindAll("button").Single(button => button.TextContent.Trim() == "Abbrechen").ClickAsync();
        await openTask;
        provider.WaitForAssertion(() => Assert.Empty(provider.FindAll(".mud-dialog")));
    }

    [Fact]
    public async Task Edit_from_vehicle_details_dialog_replaces_it_with_edit_dialog()
    {
        await using var context = CreateContext(manage: true);
        context.Services.AddSingleton(CreateMediator().Object);

        var page = context.Render<VehiclesPage>();
        var provider = page.FindComponent<MudDialogProvider>();
        var detailsLink = page.FindComponents<MudLink>().First();
        var openTask = page.InvokeAsync(() => detailsLink.Instance.OnClick.InvokeAsync(new MouseEventArgs()));
        provider.WaitForAssertion(() => Assert.Contains("Fahrtenbuch", provider.Markup));

        await provider.FindAll("button").Single(button => button.TextContent.Trim() == "Bearbeiten").ClickAsync();

        provider.WaitForAssertion(() =>
        {
            Assert.Contains("Fahrzeug bearbeiten", provider.Markup);
            Assert.Contains("Speichern", provider.Markup);
            Assert.DoesNotContain("Fahrtenbuch", provider.Markup);
            Assert.Single(provider.FindAll(".mud-dialog"));
        });

        await provider.FindAll("button").Single(button => button.TextContent.Trim() == "Abbrechen").ClickAsync();
        await openTask;
        provider.WaitForAssertion(() => Assert.Empty(provider.FindAll(".mud-dialog")));
        Assert.Equal("http://localhost/", context.Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public async Task Vehicle_edit_dialog_closes_after_successful_save()
    {
        await using var context = CreateContext(manage: true);
        var mediator = CreateMediator();
        context.Services.AddSingleton(mediator.Object);

        var page = context.Render<VehiclesPage>();
        var provider = page.FindComponent<MudDialogProvider>();
        var editButton = page.FindComponents<MudIconButton>()
            .Single(button => button.Instance.Icon == Icons.Material.Filled.Edit);
        var openTask = page.InvokeAsync(() => editButton.Instance.OnClick.InvokeAsync(new MouseEventArgs()));
        provider.WaitForAssertion(() => Assert.Contains("Speichern", provider.Markup));

        await provider.FindComponent<VehicleForm>().Find("form").SubmitAsync();
        await openTask;

        provider.WaitForAssertion(() => Assert.Empty(provider.FindAll(".mud-dialog")));
        mediator.Verify(service => service.SendCommandAsync(
            It.Is<ICommand<OperationResult<VehicleResult>>>(command => command is UpdateVehicleCommand),
            It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal("http://localhost/", context.Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public async Task Vehicle_details_provide_a_popover_host_for_dropdowns_and_date_pickers()
    {
        await using var context = CreateContext(manage: true, maintain: true);
        context.Services.AddSingleton(CreateMediator().Object);

        var page = context.Render<VehicleDetails>(parameters => parameters.Add(component => component.Id, VehicleId));
        page.Instance.ActiveTabIndex = 1;
        page.Render();

        Assert.Single(page.FindComponents<MudPopoverProvider>());
        Assert.Contains("Fahrtenbuch", page.Markup);
        Assert.Contains("Fahrt erfassen", page.Markup);
        Assert.Contains("vehicle-detail-header", page.Markup);
        Assert.Contains("vehicle-detail-type", page.Markup);
        Assert.Contains("RTW", page.Markup);
        Assert.Contains("vehicle-properties", page.Markup);
        Assert.True(page.Markup.IndexOf("vehicle-detail-type", StringComparison.Ordinal) <
                    page.Markup.IndexOf("vehicle-detail-image", StringComparison.Ordinal));
        Assert.DoesNotContain("vehicle-detail-image-container", page.Markup);
    }

    [Theory]
    [InlineData(VehicleStatus.Operational, Severity.Success, "Einsatzbereit")]
    [InlineData(VehicleStatus.ConditionallyOperational, Severity.Warning, "Bedingt einsatzbereit")]
    [InlineData(VehicleStatus.Locked, Severity.Error, "In Werkstatt / Gesperrt")]
    [InlineData(VehicleStatus.Decommissioned, Severity.Normal, "Ausgemustert")]
    public async Task Vehicle_details_show_status_in_alert_with_matching_severity(
        VehicleStatus status,
        Severity expectedSeverity,
        string expectedStatusText)
    {
        await using var context = CreateContext();
        context.Services.AddSingleton(CreateMediator(vehicleStatus: status).Object);

        var page = context.Render<VehicleDetails>(parameters => parameters.Add(component => component.Id, VehicleId));
        page.Instance.ActiveTabIndex = 1;
        page.Render();

        var alert = Assert.Single(page.FindComponents<MudAlert>());
        Assert.Equal(expectedSeverity, alert.Instance.Severity);
        Assert.Contains($"Status: {expectedStatusText}", alert.Markup);
        Assert.DoesNotContain("Kilometerstände", page.Markup);
        Assert.Contains("Kilometerstand", page.Markup);
        Assert.Contains("12.345 km", page.Markup);
        Assert.Contains("Fahrtenbuch", page.Markup);
        Assert.Contains("Anfangskilometerstand", page.Markup);
        Assert.Contains("Endkilometerstand", page.Markup);
        Assert.Contains("Gefahrene Kilometer", page.Markup);
    }

    [Fact]
    public async Task Vehicle_details_opens_a_trip_dialog_and_saves_the_log_entry()
    {
        await using var context = CreateContext(manage: true);
        var mediator = CreateMediator();
        context.Services.AddSingleton(mediator.Object);
        var page = context.Render<VehicleDetails>(parameters => parameters.Add(component => component.Id, VehicleId));
        page.Instance.ActiveTabIndex = 1;
        page.Render();
        var provider = page.FindComponent<MudDialogProvider>();
        var openTask = page.InvokeAsync(() => ClickAsync(page, "Fahrt erfassen"));

        provider.WaitForAssertion(() => Assert.Contains("Fahrtgrund", provider.Markup));
        Assert.Contains("Anfangskilometerstand", provider.Markup);
        Assert.Contains("Gefahrene Kilometer", provider.Markup);
        var dialog = provider.FindComponent<VehicleTripDialog>();
        Assert.Equal(12_345, dialog.Instance.Form.StartMileage);
        dialog.Instance.Form = new VehicleTripDialog.TripFormModel
        {
            StartedAt = new DateTime(2026, 12, 15, 8, 0, 0),
            EndedAt = new DateTime(2026, 12, 15, 9, 0, 0),
            StartMileage = 12_345,
            EndMileage = 12_350,
            Driver = "Max Mustermann",
            Reason = "Patiententransport"
        };
        dialog.Render();
        Assert.Contains("Gefahrene Kilometer: 5 km", dialog.Markup);

        await ClickAsync(dialog, "Fahrt speichern");
        await openTask;

        mediator.Verify(service => service.SendCommandAsync(
            It.Is<ICommand<OperationResult<VehicleTripResult>>>(command =>
                command.GetType() == typeof(RecordVehicleTripCommand)
                && ((RecordVehicleTripCommand)command).VehicleId == VehicleId
                && ((RecordVehicleTripCommand)command).StartMileage == 12_345
                && ((RecordVehicleTripCommand)command).EndMileage == 12_350
                && ((RecordVehicleTripCommand)command).Driver == "Max Mustermann"
                && ((RecordVehicleTripCommand)command).Reason == "Patiententransport"),
            It.IsAny<CancellationToken>()), Times.Once);
        Assert.Contains("Die Fahrt wurde im Fahrtenbuch gespeichert.", page.Markup);
        provider.WaitForAssertion(() => Assert.Empty(provider.FindAll(".mud-dialog")));
    }

    [Fact]
    public async Task Trip_dialog_reports_start_mileage_below_current_vehicle_mileage()
    {
        await using var context = CreateContext(manage: true);
        var mediator = CreateMediator();
        context.Services.AddSingleton(mediator.Object);
        var page = context.Render<VehicleDetails>(parameters => parameters.Add(component => component.Id, VehicleId));
        page.Instance.ActiveTabIndex = 1;
        page.Render();
        var provider = page.FindComponent<MudDialogProvider>();
        var openTask = page.InvokeAsync(() => ClickAsync(page, "Fahrt erfassen"));

        provider.WaitForAssertion(() => Assert.Contains("Fahrtgrund", provider.Markup));
        var dialog = provider.FindComponent<VehicleTripDialog>();
        var startMileageField = dialog.FindComponents<MudNumericField<int?>>().First();
        Assert.NotEqual(12_345, startMileageField.Instance.Min);
        dialog.Instance.Form = new VehicleTripDialog.TripFormModel
        {
            StartedAt = new DateTime(2026, 12, 15, 8, 0, 0),
            EndedAt = new DateTime(2026, 12, 15, 9, 0, 0),
            StartMileage = 12_344,
            EndMileage = 12_350,
            Driver = "Max Mustermann",
            Reason = "Patiententransport"
        };
        dialog.Render();

        await ClickAsync(dialog, "Fahrt speichern");

        Assert.Contains("Der Anfangskilometerstand darf nicht unter dem aktuellen Fahrzeugkilometerstand liegen.", dialog.Markup);
        Assert.Equal(12_344, dialog.Instance.Form.StartMileage);
        mediator.Verify(service => service.SendCommandAsync(
            It.IsAny<ICommand<OperationResult<VehicleTripResult>>>(), It.IsAny<CancellationToken>()), Times.Never);

        await ClickAsync(dialog, "Abbrechen");
        await openTask;
    }

    [Fact]
    public async Task Restored_search_text_is_applied_locally_after_the_unfiltered_initial_query()
    {
        await using var context = CreateContext();
        var queries = new List<GetVehiclesQuery>();
        var vehicle = CreateVehicleResult();
        context.Services.AddSingleton(CreateMediator(queries: queries, vehicles: [vehicle]).Object);

        var page = context.Render<RestoredVehiclesPage>();

        var query = Assert.Single(queries);
        Assert.Null(query.SearchText);
        Assert.Null(query.Status);
        Assert.Null(query.VehicleTypeId);
        Assert.Null(query.SortBy);
        Assert.Equal(1, query.PageNumber);
        Assert.Equal(200, query.PageSize);
        Assert.True(page.FindComponent<MudDataGrid<VehicleResult>>().Instance.QuickFilter!(vehicle));
    }

    [Fact]
    public async Task Confirmed_lock_action_sends_command_and_refreshes_vehicle()
    {
        await using var context = CreateContext(manage: true);
        var mediator = CreateMediator();
        context.Services.AddSingleton(mediator.Object);
        var page = context.Render<VehicleDetails>(parameters => parameters.Add(component => component.Id, VehicleId));

        await ClickAsync(page, "Sperren");
        page.Instance.ActionReason = "Werkstatttermin";
        await ClickAsync(page, "Bestätigen");

        mediator.Verify(service => service.SendCommandAsync(
            It.Is<ICommand<OperationResult<VehicleResult>>>(command =>
                command.GetType() == typeof(LockVehicleCommand)
                && ((LockVehicleCommand)command).VehicleId == VehicleId
                && ((LockVehicleCommand)command).Reason == "Werkstatttermin"),
            It.IsAny<CancellationToken>()), Times.Once);
        mediator.Verify(service => service.SendQueryAsync<OperationResult<VehicleDetailResult>>(
            It.IsAny<IQuery<OperationResult<VehicleDetailResult>>>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
        Assert.Contains("Das Fahrzeug wurde gesperrt.", page.Markup);
    }

    [Fact]
    public async Task Cancelling_vehicle_action_does_not_send_a_command()
    {
        await using var context = CreateContext(manage: true);
        var mediator = CreateMediator();
        context.Services.AddSingleton(mediator.Object);
        var page = context.Render<VehicleDetails>(parameters => parameters.Add(component => component.Id, VehicleId));

        await ClickAsync(page, "Ausmustern");
        await ClickAsync(page, "Abbrechen");

        mediator.Verify(service => service.SendCommandAsync(
            It.IsAny<ICommand<OperationResult<VehicleResult>>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Vehicle_type_page_shows_types_and_deactivates_without_hard_delete()
    {
        await using var context = CreateContext(configure: true);
        var mediator = CreateMediator();
        context.Services.AddSingleton(mediator.Object);
        var page = context.Render<VehicleTypes>();

        Assert.Contains("Fahrzeugtypen", page.Markup);
        Assert.Contains("RTW", page.Markup);
        await ClickAsync(page, "Deaktivieren");

        mediator.Verify(service => service.SendCommandAsync(
            It.Is<ICommand<OperationResult<VehicleTypeResult>>>(command =>
                command.GetType() == typeof(DeactivateVehicleTypeCommand)
                && ((DeactivateVehicleTypeCommand)command).Id == VehicleTypeId),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Vehicle_type_edit_requires_a_default_image_upload_before_saving()
    {
        await using var context = CreateContext(configure: true);
        var mediator = CreateMediator();
        context.Services.AddSingleton(mediator.Object);
        var page = context.Render<VehicleTypes>();

        await ClickAsync(page, "Bearbeiten");
        await ClickAsync(page, "Speichern");

        Assert.Contains("Defaultbild", page.Markup);
        mediator.Verify(service => service.SendCommandAsync(
            It.Is<ICommand<OperationResult<VehicleTypeResult>>>(command =>
                command.GetType() == typeof(UpdateVehicleTypeCommand)),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Vehicle_type_edit_upload_passes_the_default_image_to_the_update_command()
    {
        await using var context = CreateContext(configure: true);
        var mediator = CreateMediator();
        context.Services.AddSingleton(mediator.Object);
        var page = context.Render<VehicleTypes>();

        await ClickAsync(page, "Bearbeiten");
        var imageData = new byte[] { 0xff, 0xd8, 0xff };
        var file = new Mock<IBrowserFile>();
        file.SetupGet(browserFile => browserFile.Size).Returns(imageData.Length);
        file.SetupGet(browserFile => browserFile.ContentType).Returns("image/jpeg");
        file.Setup(browserFile => browserFile.OpenReadStream(It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .Returns(() => new MemoryStream(imageData));
        var inputFile = page.FindComponent<InputFile>();
        await inputFile.InvokeAsync(() => inputFile.Instance.OnChange.InvokeAsync(
            new InputFileChangeEventArgs([file.Object])));
        await ClickAsync(page, "Speichern");

        mediator.Verify(service => service.SendCommandAsync(
            It.Is<ICommand<OperationResult<VehicleTypeResult>>>(command =>
                command.GetType() == typeof(UpdateVehicleTypeCommand)
                && ((UpdateVehicleTypeCommand)command).ImageContentType == "image/jpeg"
                && ((UpdateVehicleTypeCommand)command).ImageData!.SequenceEqual(imageData)),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Vehicle_form_exposes_required_german_master_data_fields()
    {
        await using var context = CreateContext(manage: true);
        context.Services.AddSingleton(CreateMediator().Object);

        var page = context.Render<VehicleForm>();

        Assert.Contains("Kennzeichen", page.Markup);
        Assert.Contains("Funkrufname", page.Markup);
        Assert.Contains("Fahrzeugtyp", page.Markup);
        Assert.Contains("Nächste HU / TÜV fällig am", page.Markup);
        Assert.Contains("Kilometerstand", page.Markup);
        Assert.Contains("vehicle-form-header", page.Markup);
        Assert.Contains("vehicle-form-properties", page.Markup);
    }

    [Fact]
    public async Task Vehicle_form_denies_users_without_management_permission()
    {
        await using var context = CreateContext();
        context.Services.AddSingleton(CreateMediator().Object);

        var page = context.Render<VehicleForm>();

        page.WaitForAssertion(() => Assert.Contains("Sie sind nicht berechtigt, dieses Formular zu öffnen.", page.Markup));
        Assert.DoesNotContain("Kennzeichen", page.Markup);
    }

    [Fact]
    public async Task Maintenance_form_opens_in_a_dialog_and_saves_historic_record()
    {
        await using var context = CreateContext(manage: true, maintain: true);
        var mediator = CreateMediator();
        context.Services.AddSingleton(mediator.Object);
        var page = context.Render<VehicleDetails>(parameters => parameters.Add(component => component.Id, VehicleId));
        var provider = page.FindComponent<MudDialogProvider>();
        var openTask = page.InvokeAsync(() => ClickAsync(page, "Eintrag erfassen"));

        provider.WaitForAssertion(() => Assert.Contains("Wartung / HU erfassen", provider.Markup));
        var dialog = provider.FindComponent<VehicleMaintenanceDialog>();
        Assert.DoesNotContain("Kilometerstand", dialog.Markup);
        dialog.Instance.Form.Type = VehicleMaintenanceType.TechnicalInspection;
        dialog.Instance.Form.PerformedDate = new DateTime(2026, 12, 15);
        dialog.Instance.Form.Workshop = "Prüfstelle Nord";
        dialog.Instance.Form.OutcomeAndNotes = "Bestanden";
        dialog.Instance.Form.NextDueDate = new DateTime(2028, 12, 15);
        dialog.Render();
        await ClickAsync(dialog, "Eintrag speichern");
        await openTask;

        mediator.Verify(service => service.SendCommandAsync(
            It.Is<ICommand<OperationResult<VehicleMaintenanceResult>>>(command =>
                command.GetType() == typeof(RecordVehicleMaintenanceCommand)
                && ((RecordVehicleMaintenanceCommand)command).VehicleId == VehicleId
                && ((RecordVehicleMaintenanceCommand)command).Type == VehicleMaintenanceType.TechnicalInspection),
            It.IsAny<CancellationToken>()), Times.Once);
        Assert.Contains("Der Wartungs- oder Prüfeintrag wurde gespeichert.", page.Markup);
        provider.WaitForAssertion(() => Assert.Empty(provider.FindAll(".mud-dialog")));
    }

    [Fact]
    public async Task Vehicle_detail_opens_device_assignment_in_a_dialog()
    {
        await using var context = CreateContext(manage: true);
        var device = CreateMedicalDeviceResult();
        var mediator = CreateMediator(assignableDevices: [device]);
        context.Services.AddSingleton(mediator.Object);
        var page = context.Render<VehicleDetails>(parameters => parameters.Add(component => component.Id, VehicleId));
        page.Instance.ActiveTabIndex = 2;
        page.Render();
        var provider = page.FindComponent<MudDialogProvider>();
        var openTask = page.InvokeAsync(() => ClickAsync(page, "Gerät zuweisen oder umhängen"));

        provider.WaitForAssertion(() => Assert.Contains("Verlastetes Gerät erfassen", provider.Markup));
        var dialog = provider.FindComponent<VehicleDeviceAssignmentDialog>();
        dialog.WaitForAssertion(() => Assert.NotNull(dialog.FindComponent<MudSelect<Guid?>>()));
        dialog.Instance.SelectedMedicalDeviceId = device.Id;
        dialog.Render();
        await ClickAsync(dialog, "Zuweisung speichern");
        await openTask;

        mediator.Verify(service => service.SendCommandAsync(
            It.Is<ICommand<OperationResult<VehicleResult>>>(command =>
                command.GetType() == typeof(AssignMedicalDeviceToVehicleCommand)
                && ((AssignMedicalDeviceToVehicleCommand)command).VehicleId == VehicleId
                && ((AssignMedicalDeviceToVehicleCommand)command).MedicalDeviceId == device.Id),
            It.IsAny<CancellationToken>()), Times.Once);
        Assert.Contains("Das Gerät wurde diesem Fahrzeug zugeordnet.", page.Markup);
        provider.WaitForAssertion(() => Assert.Empty(provider.FindAll(".mud-dialog")));
    }

    [Fact]
    public async Task Vehicle_warning_settings_update_the_persistent_warning_period()
    {
        await using var context = CreateContext(configure: true);
        var mediator = CreateMediator(warningMonths: 2);
        context.Services.AddSingleton(mediator.Object);
        var page = context.Render<VehicleWarningSettings>();

        Assert.Equal("2", page.Instance.WarningMonths);
        await page.Find("input").TriggerEventAsync("oninput", new ChangeEventArgs { Value = "5" });
        await page.Find("form").SubmitAsync();

        mediator.Verify(service => service.SendCommandAsync(
            It.Is<ICommand<OperationResult<VehicleWarningSettingsResult>>>(command =>
                command.GetType() == typeof(UpdateVehicleWarningSettingsCommand)
                && ((UpdateVehicleWarningSettingsCommand)command).WarningMonths == 5),
            It.IsAny<CancellationToken>()), Times.Once);
        Assert.Contains("Die Fahrzeugeinstellungen wurden gespeichert.", page.Markup);
    }

    [Fact]
    public async Task Vehicle_notification_banner_shows_due_counts_only_for_notification_permission()
    {
        await using var context = CreateContext(notifications: true);
        var mediator = CreateMediator();
        context.Services.AddSingleton(mediator.Object);

        var banner = context.Render<VehicleNotificationBanner>();

        banner.WaitForAssertion(() => Assert.Contains("Fahrzeugfristen: 1 bald fällig, 1 überfällig.", banner.Markup));
        mediator.Verify(service => service.SendQueryAsync<OperationResult<DueVehiclesNotificationResult>>(
            It.IsAny<IQuery<OperationResult<DueVehiclesNotificationResult>>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Due_vehicle_action_opens_details_in_a_dialog_without_navigating()
    {
        await using var context = CreateContext(notifications: true);
        context.Services.AddSingleton(CreateMediator().Object);

        var page = context.Render<DueVehicles>();
        var provider = page.FindComponent<MudDialogProvider>();
        var openTask = page.InvokeAsync(() =>
            page.FindAll("button").First(button => button.TextContent.Trim() == "Fahrzeug ansehen").ClickAsync());

        provider.WaitForAssertion(() =>
        {
            Assert.Contains("Fahrtenbuch", provider.Markup);
            Assert.Contains("Schließen", provider.Markup);
        });
        Assert.Equal("http://localhost/", context.Services.GetRequiredService<NavigationManager>().Uri);

        await provider.FindAll("button").Single(button => button.TextContent.Trim() == "Schließen").ClickAsync();
        await openTask;
        provider.WaitForAssertion(() => Assert.Empty(provider.FindAll(".mud-dialog")));
    }

    [Fact]
    public void Vehicle_pages_persist_filter_tab_and_action_state()
    {
        AssertPersistentState(typeof(VehiclesPage), nameof(VehiclesPage.SearchText));
        AssertPersistentState(typeof(VehicleDetails), nameof(VehicleDetails.ActiveTabIndex));
        AssertPersistentState(typeof(VehicleDetails), nameof(VehicleDetails.PendingActionValue));
        AssertPersistentState(typeof(VehicleWarningSettings), nameof(VehicleWarningSettings.WarningMonths));
    }

    private static BunitTestContext CreateContext(
        bool manage = false,
        bool configure = false,
        bool maintain = false,
        bool notifications = false)
    {
        var context = new BunitTestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test user");
        var policies = new List<string> { PermissionCatalog.VehiclesView };
        if (manage) policies.Add(PermissionCatalog.VehiclesManage);
        if (configure) policies.Add(PermissionCatalog.VehiclesConfigure);
        if (maintain) policies.Add(PermissionCatalog.VehiclesMaintain);
        if (notifications) policies.Add(PermissionCatalog.VehiclesNotifications);
        authorization.SetPolicies(policies.ToArray());
        return context;
    }

    private static Mock<IMediator> CreateMediator(
        List<GetVehiclesQuery>? queries = null,
        int? totalCount = null,
        IReadOnlyList<MedicalDeviceResult>? assignableDevices = null,
        int warningMonths = 2,
        VehicleStatus? vehicleStatus = null,
        IReadOnlyList<VehicleResult>? vehicles = null)
    {
        var mediator = new Mock<IMediator>();
        var vehicle = CreateVehicleResult(vehicleStatus);
        var vehicleResults = vehicles ?? [vehicle];
        var detail = new VehicleDetailResult(vehicle, [], [], []);
        var types = new[] { new VehicleTypeResult(VehicleTypeId, "RTW", true, "/pictures/RTW.jpeg") };
        mediator.Setup(service => service.SendQueryAsync<OperationResult<IReadOnlyList<VehicleTypeResult>>>(
                It.IsAny<IQuery<OperationResult<IReadOnlyList<VehicleTypeResult>>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<IReadOnlyList<VehicleTypeResult>>.Success(types));
        mediator.Setup(service => service.SendQueryAsync<OperationResult<VehicleListResult>>(
                It.IsAny<IQuery<OperationResult<VehicleListResult>>>(), It.IsAny<CancellationToken>()))
            .Returns((IQuery<OperationResult<VehicleListResult>> query, CancellationToken _) =>
            {
                var request = Assert.IsType<GetVehiclesQuery>(query);
                queries?.Add(request);
                return Task.FromResult(OperationResult<VehicleListResult>.Success(
                    new VehicleListResult(
                        vehicleResults.Skip((request.PageNumber - 1) * request.PageSize).Take(request.PageSize).ToArray(),
                        totalCount ?? vehicleResults.Count,
                        request.PageNumber,
                        request.PageSize)));
            });
        mediator.Setup(service => service.SendQueryAsync<OperationResult<VehicleDetailResult>>(
                It.IsAny<IQuery<OperationResult<VehicleDetailResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<VehicleDetailResult>.Success(detail));
        mediator.Setup(service => service.SendQueryAsync<OperationResult<VehicleResult>>(
                It.IsAny<IQuery<OperationResult<VehicleResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<VehicleResult>.Success(vehicle));
        mediator.Setup(service => service.SendQueryAsync<OperationResult<IReadOnlyList<MedicalDeviceResult>>>(
                It.IsAny<IQuery<OperationResult<IReadOnlyList<MedicalDeviceResult>>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<IReadOnlyList<MedicalDeviceResult>>.Success(assignableDevices ?? []));
        var dueNotice = new DueVehiclesNotificationResult([
            new DueVehicleNotificationResult(Guid.NewGuid(), "B-1000", "Rufname 1", VehicleStatus.Operational,
                new DateOnly(2027, 1, 15), null, false),
            new DueVehicleNotificationResult(Guid.NewGuid(), "B-2000", "Rufname 2", VehicleStatus.Locked,
                new DateOnly(2026, 12, 1), null, true)]);
        mediator.Setup(service => service.SendQueryAsync<OperationResult<DueVehiclesNotificationResult>>(
                It.IsAny<IQuery<OperationResult<DueVehiclesNotificationResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<DueVehiclesNotificationResult>.Success(dueNotice));
        mediator.Setup(service => service.SendQueryAsync<OperationResult<VehicleWarningSettingsResult>>(
                It.IsAny<IQuery<OperationResult<VehicleWarningSettingsResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<VehicleWarningSettingsResult>.Success(new VehicleWarningSettingsResult(warningMonths)));
        mediator.Setup(service => service.SendCommandAsync(
                It.IsAny<ICommand<OperationResult<VehicleResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<VehicleResult>.Success(vehicle));
        mediator.Setup(service => service.SendCommandAsync(
                It.IsAny<ICommand<OperationResult<VehicleTypeResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<VehicleTypeResult>.Success(types[0]));
        mediator.Setup(service => service.SendCommandAsync(
                It.IsAny<ICommand<OperationResult<VehicleMaintenanceResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<VehicleMaintenanceResult>.Success(new VehicleMaintenanceResult(
                Guid.NewGuid(), VehicleMaintenanceType.TechnicalInspection, new DateOnly(2026, 12, 15),
                "Prüfstelle Nord", "Bestanden", new DateOnly(2028, 12, 15))));
        mediator.Setup(service => service.SendCommandAsync(
                It.IsAny<ICommand<OperationResult<VehicleTripResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<VehicleTripResult>.Success(new VehicleTripResult(
                Guid.NewGuid(), new DateTime(2026, 12, 15, 8, 0, 0), new DateTime(2026, 12, 15, 9, 0, 0),
                12_345, 12_350, "Max Mustermann", "Patiententransport")));
        mediator.Setup(service => service.SendCommandAsync(
                It.IsAny<ICommand<OperationResult<VehicleWarningSettingsResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<VehicleWarningSettingsResult>.Success(new VehicleWarningSettingsResult(warningMonths)));
        return mediator;
    }

    private static MedicalDeviceResult CreateMedicalDeviceResult() => new(
        Guid.Parse("c7a6e611-9f4f-4ec1-b093-298fa35b5924"), "MED-000001", "SN-1", "Hersteller", "Modell", "Defibrillator",
        new DateOnly(2024, 1, 1), SanApp.Domain.MedicalDevices.DeviceAssignmentType.FreeText, "Lager", null,
        12, new DateOnly(2027, 1, 1), SanApp.Domain.MedicalDevices.DeviceStatus.Operational, true, false, false, false, []);

    private static void AssertPersistentState(Type componentType, string propertyName) =>
        Assert.NotNull(componentType.GetProperty(propertyName)?.GetCustomAttribute<PersistentStateAttribute>());

    private static VehicleResult CreateVehicleResult(VehicleStatus? status = null) => new(
        VehicleId,
        "B-1234",
        "Rotkreuz 1/83-1",
        VehicleTypeId,
        "RTW",
        "Hersteller",
        "Modell",
        2020,
        12345,
        new DateOnly(2027, 6, 15),
        new DateOnly(2027, 1, 15),
        status ?? VehicleStatus.ConditionallyOperational,
        true,
        false,
        null,
        false,
        null)
    {
        VehicleImagePath = "/pictures/RTW.jpeg"
    };

    private static Task ClickAsync<TComponent>(IRenderedComponent<TComponent> page, string text)
        where TComponent : IComponent =>
        page.FindAll("button").Single(button => button.TextContent.Trim() == text).ClickAsync();

    public sealed class RestoredVehiclesPage : VehiclesPage
    {
        public RestoredVehiclesPage()
        {
            SearchText = "RTW";
        }
    }
}