using Bunit;
using BunitTestContext = Bunit.BunitContext;
using System.Reflection;
using Cortex.Mediator;
using Cortex.Mediator.Commands;
using Cortex.Mediator.Queries;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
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
        Assert.Contains("Bedingt einsatzbereit", page.Markup);
        Assert.Contains("HU fällig am", page.Markup);
        Assert.Contains("15.06.2027", page.Markup);
        Assert.Single(queries);
    }

    [Fact]
    public async Task Vehicle_details_provide_a_popover_host_for_dropdowns_and_date_pickers()
    {
        await using var context = CreateContext(manage: true, maintain: true);
        context.Services.AddSingleton(CreateMediator().Object);

        var page = context.Render<VehicleDetails>(parameters => parameters.Add(component => component.Id, VehicleId));
        page.Instance.ActiveTabIndex = 2;
        page.Render();

        Assert.Single(page.FindComponents<MudPopoverProvider>());
        Assert.Contains("Fahrtenbuch", page.Markup);
        Assert.Contains("Fahrt erfassen", page.Markup);
    }

    [Fact]
    public async Task Vehicle_details_can_submit_a_trip_log_entry()
    {
        await using var context = CreateContext(manage: true);
        var mediator = CreateMediator();
        context.Services.AddSingleton(mediator.Object);
        var page = context.Render<VehicleDetails>(parameters => parameters.Add(component => component.Id, VehicleId));
        page.Instance.ActiveTabIndex = 2;
        page.Instance.ShowTripForm = true;
        page.Instance.TripForm = new VehicleDetails.TripFormModel
        {
            StartedAt = new DateTime(2026, 12, 15, 8, 0, 0),
            EndedAt = new DateTime(2026, 12, 15, 9, 0, 0),
            EndMileage = 12_350,
            Driver = "Max Mustermann",
            Reason = "Patiententransport"
        };
        page.Render();

        await ClickAsync(page, "Fahrt speichern");

        mediator.Verify(service => service.SendCommandAsync(
            It.Is<ICommand<OperationResult<VehicleTripResult>>>(command =>
                command.GetType() == typeof(RecordVehicleTripCommand)
                && ((RecordVehicleTripCommand)command).VehicleId == VehicleId
                && ((RecordVehicleTripCommand)command).EndMileage == 12_350
                && ((RecordVehicleTripCommand)command).Driver == "Max Mustermann"
                && ((RecordVehicleTripCommand)command).Reason == "Patiententransport"),
            It.IsAny<CancellationToken>()), Times.Once);
        Assert.Contains("Die Fahrt wurde im Fahrtenbuch gespeichert.", page.Markup);
    }

    [Fact]
    public async Task Restored_list_filters_are_used_for_first_query()
    {
        await using var context = CreateContext();
        var queries = new List<GetVehiclesQuery>();
        context.Services.AddSingleton(CreateMediator(queries: queries, totalCount: 100).Object);

        context.Render<RestoredVehiclesPage>();

        var query = Assert.Single(queries);
        Assert.Equal("RTW", query.SearchText);
        Assert.Equal(VehicleStatus.Locked, query.Status);
        Assert.Equal(VehicleTypeId, query.VehicleTypeId);
        Assert.Equal("TYPE", query.SortBy);
        Assert.True(query.Descending);
        Assert.Equal(2, query.PageNumber);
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
        Assert.Contains("Aktueller Kilometerstand", page.Markup);
    }

    [Fact]
    public async Task Maintenance_form_sends_historic_record_and_refreshes_vehicle_detail()
    {
        await using var context = CreateContext(manage: true, maintain: true);
        var mediator = CreateMediator();
        context.Services.AddSingleton(mediator.Object);
        var page = context.Render<VehicleDetails>(parameters => parameters.Add(component => component.Id, VehicleId));

        await ClickAsync(page, "Eintrag erfassen");
        page.Instance.MaintenanceForm!.Type = VehicleMaintenanceType.TechnicalInspection;
        page.Instance.MaintenanceForm.PerformedDate = new DateTime(2026, 12, 15);
        page.Instance.MaintenanceForm.Workshop = "Prüfstelle Nord";
        page.Instance.MaintenanceForm.MileageAtRecord = 12345;
        page.Instance.MaintenanceForm.OutcomeAndNotes = "Bestanden";
        page.Instance.MaintenanceForm.NextDueDate = new DateTime(2028, 12, 15);
        await ClickAsync(page, "Eintrag speichern");

        mediator.Verify(service => service.SendCommandAsync(
            It.Is<ICommand<OperationResult<VehicleMaintenanceResult>>>(command =>
                command.GetType() == typeof(RecordVehicleMaintenanceCommand)
                && ((RecordVehicleMaintenanceCommand)command).VehicleId == VehicleId
                && ((RecordVehicleMaintenanceCommand)command).Type == VehicleMaintenanceType.TechnicalInspection
                && ((RecordVehicleMaintenanceCommand)command).MileageAtRecord == 12345),
            It.IsAny<CancellationToken>()), Times.Once);
        Assert.Contains("Der Wartungs- oder Prüfeintrag wurde gespeichert.", page.Markup);
    }

    [Fact]
    public async Task Vehicle_detail_can_assign_a_device_from_its_device_tab()
    {
        await using var context = CreateContext(manage: true);
        var device = CreateMedicalDeviceResult();
        var mediator = CreateMediator(assignableDevices: [device]);
        context.Services.AddSingleton(mediator.Object);
        var page = context.Render<VehicleDetails>(parameters => parameters.Add(component => component.Id, VehicleId));

        page.Instance.ActiveTabIndex = 3;
        page.Render();
        await ClickAsync(page, "Gerät zuweisen oder umhängen");
        page.Instance.SelectedMedicalDeviceId = device.Id;
        await ClickAsync(page, "Zuweisung speichern");

        mediator.Verify(service => service.SendCommandAsync(
            It.Is<ICommand<OperationResult<VehicleResult>>>(command =>
                command.GetType() == typeof(AssignMedicalDeviceToVehicleCommand)
                && ((AssignMedicalDeviceToVehicleCommand)command).VehicleId == VehicleId
                && ((AssignMedicalDeviceToVehicleCommand)command).MedicalDeviceId == device.Id),
            It.IsAny<CancellationToken>()), Times.Once);
        Assert.Contains("Das Gerät wurde diesem Fahrzeug zugeordnet.", page.Markup);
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
    public void Vehicle_pages_persist_filter_tab_action_and_history_form_state()
    {
        AssertPersistentState(typeof(VehiclesPage), nameof(VehiclesPage.SearchText));
        AssertPersistentState(typeof(VehicleDetails), nameof(VehicleDetails.ActiveTabIndex));
        AssertPersistentState(typeof(VehicleDetails), nameof(VehicleDetails.PendingActionValue));
        AssertPersistentState(typeof(VehicleDetails), nameof(VehicleDetails.MaintenanceForm));
        AssertPersistentState(typeof(VehicleDetails), nameof(VehicleDetails.MileageForm));
        AssertPersistentState(typeof(VehicleDetails), nameof(VehicleDetails.TripForm));
        AssertPersistentState(typeof(VehicleWarningSettings), nameof(VehicleWarningSettings.WarningMonths));
        var form = new VehicleDetails.MaintenanceFormModel { Workshop = "Entwurf", Type = VehicleMaintenanceType.Repair };
        var serialized = System.Text.Json.JsonSerializer.Serialize(form);
        Assert.Equal("Entwurf", System.Text.Json.JsonSerializer.Deserialize<VehicleDetails.MaintenanceFormModel>(serialized)!.Workshop);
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
        int totalCount = 1,
        IReadOnlyList<MedicalDeviceResult>? assignableDevices = null,
        int warningMonths = 2)
    {
        var mediator = new Mock<IMediator>();
        var vehicle = CreateVehicleResult();
        var detail = new VehicleDetailResult(vehicle, [], [], [], []);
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
                    new VehicleListResult([vehicle], totalCount, request.PageNumber, request.PageSize)));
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
                "Prüfstelle Nord", 12345, "Bestanden", new DateOnly(2028, 12, 15))));
        mediator.Setup(service => service.SendCommandAsync(
                It.IsAny<ICommand<OperationResult<VehicleTripResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<VehicleTripResult>.Success(new VehicleTripResult(
                Guid.NewGuid(), new DateTime(2026, 12, 15, 8, 0, 0), new DateTime(2026, 12, 15, 9, 0, 0),
                12_350, "Max Mustermann", "Patiententransport")));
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

    private static VehicleResult CreateVehicleResult() => new(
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
        VehicleStatus.ConditionallyOperational,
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
            Status = VehicleStatus.Locked;
            VehicleTypeId = VehiclePagesTests.VehicleTypeId;
            SortBy = "TYPE";
            Descending = true;
            PageNumber = 2;
        }
    }
}