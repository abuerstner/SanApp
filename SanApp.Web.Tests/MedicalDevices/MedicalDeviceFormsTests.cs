using System.Reflection;
using System.Text.Json;
using Bunit;
using BunitTestContext = Bunit.BunitContext;
using Cortex.Mediator;
using Cortex.Mediator.Commands;
using Cortex.Mediator.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using MudBlazor;
using MudBlazor.Services;
using SanApp.Application.Common.Results;
using SanApp.Application.MedicalDevices;
using SanApp.Application.Permissions;
using SanApp.Application.Vehicles;
using SanApp.Domain.MedicalDevices;
using SanApp.Web.Components.Pages.MedicalDevices;
using Xunit;

namespace SanApp.Web.Tests.MedicalDevices;

public sealed class MedicalDeviceFormsTests
{
    private static readonly Guid DeviceId = Guid.Parse("e58a68fb-56b8-4fb9-93d6-34e101790658");
    private static readonly Guid CategoryId = Guid.Parse("46afc2fd-a1d4-47b6-9a9f-bbc06d4824dc");
    private static readonly Guid VehicleId = Guid.Parse("a2e1034f-cc99-44d0-960d-c962d7f0d7b8");

    [Fact]
    public async Task Create_without_view_loads_separate_defaults_and_sends_all_fields()
    {
        var mediator = CreateMediator();
        await using var context = CreateContext(mediator, PermissionCatalog.MedicalDevicesManage);
        var page = context.Render<MedicalDeviceForm>();
        Assert.Contains("Gerät erfassen", page.Markup);
        Assert.Contains("Wird beim Speichern automatisch im Format MED-000001 vergeben.", page.Markup);
        Assert.Equal(12, page.Instance.Form!.InspectionIntervalMonths);
        FillDevice(page.Instance.Form);

        await page.Find("form").SubmitAsync();

        mediator.Verify(service => service.SendQueryAsync<OperationResult<MedicalDeviceCreationDefaultsResult>>(
            It.IsAny<GetMedicalDeviceCreationDefaultsQuery>(), It.IsAny<CancellationToken>()), Times.Once);
        mediator.Verify(service => service.SendQueryAsync<OperationResult<MedicalDeviceResult>>(
            It.IsAny<IQuery<OperationResult<MedicalDeviceResult>>>(), It.IsAny<CancellationToken>()), Times.Never);
        mediator.Verify(service => service.SendCommandAsync(
            It.Is<ICommand<OperationResult<MedicalDeviceResult>>>(command => command is CreateMedicalDeviceCommand &&
                ((CreateMedicalDeviceCommand)command).SerialNumber == "SN-1" &&
                ((CreateMedicalDeviceCommand)command).Manufacturer == "Hersteller" &&
                ((CreateMedicalDeviceCommand)command).Model == "Modell" &&
                ((CreateMedicalDeviceCommand)command).CategoryId == CategoryId &&
                ((CreateMedicalDeviceCommand)command).AcquisitionOrCommissioningDate == new DateOnly(2024, 1, 2) &&
                ((CreateMedicalDeviceCommand)command).AssignmentType == DeviceAssignmentType.Vehicle &&
                ((CreateMedicalDeviceCommand)command).LocationLabel == "B-1234 – RTW" &&
                ((CreateMedicalDeviceCommand)command).LocationReference == VehicleId.ToString("D") &&
                ((CreateMedicalDeviceCommand)command).InspectionIntervalMonths == 12 &&
                ((CreateMedicalDeviceCommand)command).NextInspectionDueDate == new DateOnly(2027, 3, 4)),
            It.IsAny<CancellationToken>()), Times.Once);
        Assert.Contains("erfolgreich mit der Inventarnummer INV-1 erfasst", page.Markup);
        Assert.Empty(page.FindAll("form"));
    }

    [Fact]
    public async Task Create_category_select_opens_with_its_page_popover_provider()
    {
        var mediator = CreateMediator();
        await using var context = CreateContext(mediator, PermissionCatalog.MedicalDevicesManage);
        var page = context.Render<MedicalDeviceForm>();

        await page.Find(".mud-select .mud-input-control").TriggerEventAsync("onmousedown", new MouseEventArgs());

        page.WaitForAssertion(() => Assert.Contains("Kategorie", page.FindAll(".mud-list-item").Select(item => item.TextContent)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Edit_uses_management_query_without_view_and_inspection_does_not_load_details(bool edit)
    {
        var mediator = CreateMediator();
        await using var context = CreateContext(mediator, edit ? PermissionCatalog.MedicalDevicesManage : PermissionCatalog.MedicalDevicesInspect);
        var markup = edit
            ? context.Render<MedicalDeviceForm>(parameters => parameters.Add(page => page.Id, DeviceId)).Markup
            : context.Render<MedicalDeviceInspection>(parameters => parameters.Add(page => page.Id, DeviceId)).Markup;

        if (edit)
        {
            Assert.Contains("<form", markup);
            mediator.Verify(service => service.SendQueryAsync<OperationResult<MedicalDeviceManagementResult>>(
                It.IsAny<IQuery<OperationResult<MedicalDeviceManagementResult>>>(), It.IsAny<CancellationToken>()), Times.Once);
        }
        else
        {
            Assert.Contains("<form", markup);
            Assert.DoesNotContain("INV-1", markup);
        }
        mediator.Verify(service => service.SendQueryAsync<OperationResult<MedicalDeviceResult>>(
            It.IsAny<IQuery<OperationResult<MedicalDeviceResult>>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Inspection_without_view_can_be_recorded_without_loading_device_details()
    {
        var mediator = CreateMediator();
        await using var context = CreateContext(mediator, PermissionCatalog.MedicalDevicesInspect);
        var page = context.Render<MedicalDeviceInspection>(parameters => parameters.Add(component => component.Id, DeviceId));
        page.Instance.Form!.InspectionDate = new DateTime(2026, 2, 3);
        page.Instance.Form.InspectorOrOrganization = "Prüfdienst";
        page.Instance.Form.Outcome = InspectionOutcome.Passed;
        page.Instance.Form.InspectionTypeAndNotes = "Sichtprüfung";

        await page.Find("form").SubmitAsync();

        mediator.Verify(service => service.SendQueryAsync<OperationResult<MedicalDeviceResult>>(
            It.IsAny<IQuery<OperationResult<MedicalDeviceResult>>>(), It.IsAny<CancellationToken>()), Times.Never);
        mediator.Verify(service => service.SendCommandAsync(
            It.Is<ICommand<OperationResult>>(command => command is RecordDeviceInspectionCommand
                && ((RecordDeviceInspectionCommand)command).MedicalDeviceId == DeviceId),
            It.IsAny<CancellationToken>()), Times.Once);
        Assert.Contains("Prüfung wurde gespeichert", page.Markup);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task View_alone_cannot_open_forms_or_load_details(bool edit)
    {
        var mediator = CreateMediator();
        await using var context = CreateContext(mediator, PermissionCatalog.MedicalDevicesView);
        var markup = edit
            ? context.Render<MedicalDeviceForm>(parameters => parameters.Add(page => page.Id, DeviceId)).Markup
            : context.Render<MedicalDeviceInspection>(parameters => parameters.Add(page => page.Id, DeviceId)).Markup;

        Assert.Contains("nicht berechtigt", markup);
        mediator.Verify(service => service.SendQueryAsync<OperationResult<MedicalDeviceResult>>(
            It.IsAny<IQuery<OperationResult<MedicalDeviceResult>>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Edit_prefills_details_and_sends_update()
    {
        var mediator = CreateMediator();
        await using var context = CreateContext(mediator, PermissionCatalog.MedicalDevicesManage);
        var page = context.Render<MedicalDeviceForm>(parameters => parameters.Add(component => component.Id, DeviceId));
        Assert.Equal("INV-1", page.Instance.Form!.InventoryNumber);
        Assert.Equal(new DateTime(2024, 1, 2), page.Instance.Form.AcquisitionOrCommissioningDate);
        page.Instance.Form.Manufacturer = "Neu";

        await page.Find("form").SubmitAsync();

        mediator.Verify(service => service.SendCommandAsync(
            It.Is<ICommand<OperationResult<MedicalDeviceResult>>>(command => command is UpdateMedicalDeviceCommand &&
                ((UpdateMedicalDeviceCommand)command).Id == DeviceId && ((UpdateMedicalDeviceCommand)command).Manufacturer == "Neu" &&
                ((UpdateMedicalDeviceCommand)command).LocationReference == VehicleId.ToString("D")),
            It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal("http://localhost/", context.Services.GetRequiredService<NavigationManager>().Uri);
        Assert.Contains("erfolgreich gespeichert", page.Markup);
    }

    [Fact]
    public async Task Inspection_sends_date_outcome_and_notes()
    {
        var mediator = CreateMediator();
        await using var context = CreateContext(mediator, PermissionCatalog.MedicalDevicesInspect, PermissionCatalog.MedicalDevicesView);
        var page = context.Render<MedicalDeviceInspection>(parameters => parameters.Add(component => component.Id, DeviceId));
        var form = page.Instance.Form!;
        form.InspectionDate = new DateTime(2026, 2, 3);
        form.InspectorOrOrganization = "Prüfdienst";
        form.Outcome = InspectionOutcome.Failed;
        form.InspectionTypeAndNotes = "Sichtprüfung: Mangel";

        await page.Find("form").SubmitAsync();

        mediator.Verify(service => service.SendCommandAsync(
            It.Is<ICommand<OperationResult>>(command => command is RecordDeviceInspectionCommand &&
                ((RecordDeviceInspectionCommand)command).MedicalDeviceId == DeviceId &&
                ((RecordDeviceInspectionCommand)command).InspectionDate == new DateOnly(2026, 2, 3) &&
                ((RecordDeviceInspectionCommand)command).InspectorOrOrganization == "Prüfdienst" &&
                ((RecordDeviceInspectionCommand)command).Outcome == InspectionOutcome.Failed &&
                ((RecordDeviceInspectionCommand)command).InspectionTypeAndNotes == "Sichtprüfung: Mangel"),
            It.IsAny<CancellationToken>()), Times.Once);
        Assert.EndsWith($"/medical-devices/{DeviceId}", context.Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public async Task Invalid_device_fields_and_missing_dates_are_not_sent()
    {
        var mediator = CreateMediator();
        await using var context = CreateContext(mediator, PermissionCatalog.MedicalDevicesManage);
        var page = context.Render<MedicalDeviceForm>();
        await page.Find("form").SubmitAsync();
        Assert.Contains("Prüfdatum", page.Markup);
        FillDevice(page.Instance.Form!);
        page.Instance.Form!.InventoryNumber = "";
        page.Instance.Form.InspectionIntervalMonths = 0;
        await page.Find("form").SubmitAsync();
        Assert.Contains("Inventarnummer", page.Markup);
        Assert.Contains("Prüfintervall in Monaten", page.Markup);
        mediator.Verify(service => service.SendCommandAsync(
            It.IsAny<ICommand<OperationResult<MedicalDeviceResult>>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Invalid_inspection_is_not_sent()
    {
        var mediator = CreateMediator();
        await using var context = CreateContext(mediator, PermissionCatalog.MedicalDevicesInspect, PermissionCatalog.MedicalDevicesView);
        var page = context.Render<MedicalDeviceInspection>(parameters => parameters.Add(component => component.Id, DeviceId));
        await page.Find("form").SubmitAsync();
        Assert.Contains("Bitte geben Sie das Prüfdatum", page.Markup);
        page.Instance.Form!.InspectionDate = new DateTime(2026, 1, 1);
        page.Instance.Form.Outcome = (InspectionOutcome)99;
        await page.Find("form").SubmitAsync();
        Assert.Contains("Prüfer oder Organisation", page.Markup);
        Assert.Contains("Prüfergebnis", page.Markup);
        mediator.Verify(service => service.SendCommandAsync(
            It.IsAny<ICommand<OperationResult>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("")]
    [InlineData("99999999999999999999")]
    public async Task Invalid_interval_input_never_reuses_previous_valid_value(string input)
    {
        var mediator = CreateMediator();
        await using var context = CreateContext(mediator, PermissionCatalog.MedicalDevicesManage);
        var page = context.Render<MedicalDeviceForm>();
        FillDevice(page.Instance.Form!);
        page.FindComponent<MudNumericField<int>>().Find("input").Change(input);

        await page.Find("form").SubmitAsync();

        Assert.Contains("Prüfintervall", page.Markup);
        mediator.Verify(service => service.SendCommandAsync(
            It.IsAny<ICommand<OperationResult<MedicalDeviceResult>>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("")]
    [InlineData("32.13.2026")]
    public async Task Invalid_date_input_never_reuses_previous_valid_value(string input)
    {
        var mediator = CreateMediator();
        await using var context = CreateContext(mediator, PermissionCatalog.MedicalDevicesManage, PermissionCatalog.MedicalDevicesView);
        var page = context.Render<MedicalDeviceForm>(parameters => parameters.Add(component => component.Id, DeviceId));
        page.FindComponents<MudDatePicker>()
            .Single(field => field.Instance.Label == "Nächste Prüfung fällig am").Find("input").Change(input);

        await page.Find("form").SubmitAsync();

        mediator.Verify(service => service.SendCommandAsync(
            It.IsAny<ICommand<OperationResult<MedicalDeviceResult>>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Inspection_requires_an_explicit_outcome()
    {
        var mediator = CreateMediator();
        await using var context = CreateContext(mediator, PermissionCatalog.MedicalDevicesInspect, PermissionCatalog.MedicalDevicesView);
        var page = context.Render<MedicalDeviceInspection>(parameters => parameters.Add(component => component.Id, DeviceId));
        page.Instance.Form!.InspectionDate = new DateTime(2026, 1, 1);
        page.Instance.Form.InspectorOrOrganization = "Prüfdienst";
        page.Instance.Form.InspectionTypeAndNotes = "Sichtprüfung";

        await page.Find("form").SubmitAsync();

        Assert.Contains("Prüfergebnis", page.Markup);
        mediator.Verify(service => service.SendCommandAsync(
            It.IsAny<ICommand<OperationResult>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task User_input_is_bound_to_the_device_form()
    {
        var mediator = CreateMediator();
        await using var context = CreateContext(mediator, PermissionCatalog.MedicalDevicesManage);
        var page = context.Render<MedicalDeviceForm>();
        var fields = page.FindComponents<MudTextField<string>>();
        Assert.True(fields.Single(field => field.Instance.Label == "Inventarnummer").Instance.ReadOnly);
        fields.Single(field => field.Instance.Label == "Seriennummer").Find("input").Change("SN-2");
        fields.Single(field => field.Instance.Label == "Hersteller").Find("input").Change("Test GmbH");
        fields.Single(field => field.Instance.Label == "Modell").Find("input").Change("Testgerät");
        await page.InvokeAsync(() => page.FindComponent<MudSelect<Guid?>>().Instance.ValueChanged.InvokeAsync(CategoryId));
        fields.Single(field => field.Instance.Label == "Standort oder Zuordnung").Find("input").Change("Lager");
        page.FindComponent<MudNumericField<int>>().Find("input").Change("24");
        var dates = page.FindComponents<MudDatePicker>();
        dates.Single(field => field.Instance.Label == "Anschaffungs- oder Inbetriebnahmedatum").Find("input").Change("02.01.2024");
        dates.Single(field => field.Instance.Label == "Nächste Prüfung fällig am").Find("input").Change("04.03.2027");

        await page.Find("form").SubmitAsync();

        mediator.Verify(service => service.SendCommandAsync(
            It.Is<ICommand<OperationResult<MedicalDeviceResult>>>(command => command is CreateMedicalDeviceCommand &&
                ((CreateMedicalDeviceCommand)command).CategoryId == CategoryId &&
                ((CreateMedicalDeviceCommand)command).InspectionIntervalMonths == 24 &&
                ((CreateMedicalDeviceCommand)command).AcquisitionOrCommissioningDate == new DateOnly(2024, 1, 2) &&
                ((CreateMedicalDeviceCommand)command).NextInspectionDueDate == new DateOnly(2027, 3, 4)),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Pending_save_cannot_be_submitted_twice_or_navigate_from_a_different_device()
    {
        var pending = new TaskCompletionSource<OperationResult<MedicalDeviceResult>>();
        var mediator = CreateMediator();
        mediator.Setup(service => service.SendCommandAsync(
                It.IsAny<ICommand<OperationResult<MedicalDeviceResult>>>(), It.IsAny<CancellationToken>()))
            .Returns(pending.Task);
        await using var context = CreateContext(mediator, PermissionCatalog.MedicalDevicesManage, PermissionCatalog.MedicalDevicesView);
        var page = context.Render<MedicalDeviceForm>(parameters => parameters.Add(component => component.Id, DeviceId));
        var save = page.Find("form").SubmitAsync();
        page.WaitForAssertion(() => Assert.True(page.Find("button[type=submit]").HasAttribute("disabled")));
        await page.Find("form").SubmitAsync();
        mediator.Verify(service => service.SendCommandAsync(
            It.IsAny<ICommand<OperationResult<MedicalDeviceResult>>>(), It.IsAny<CancellationToken>()), Times.Once);

        var other = Guid.NewGuid();
        page.Render(parameters => parameters.Add(component => component.Id, other));
        pending.SetResult(OperationResult<MedicalDeviceResult>.Success(Device(DeviceId)));
        await save;

        Assert.Equal(other, page.Instance.Form!.DeviceId);
        Assert.Equal("http://localhost/", context.Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Revoked_action_permission_prevents_saving_and_hides_details(bool edit)
    {
        var mediator = CreateMediator();
        await using var context = new BunitTestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        context.Services.AddSingleton(mediator.Object);
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Testbenutzer");
        var actionPolicy = edit ? PermissionCatalog.MedicalDevicesManage : PermissionCatalog.MedicalDevicesInspect;
        if (edit)
        {
            authorization.SetPolicies(actionPolicy);
        }
        else
        {
            authorization.SetPolicies(actionPolicy, PermissionCatalog.MedicalDevicesView);
        }

        if (edit)
        {
            var page = context.Render<MedicalDeviceForm>(parameters => parameters.Add(component => component.Id, DeviceId));
            authorization.SetPolicies();
            await page.Find("form").SubmitAsync();
            Assert.Empty(page.FindAll("form"));
            Assert.Contains("nicht berechtigt", page.Markup);
        }
        else
        {
            var page = context.Render<MedicalDeviceInspection>(parameters => parameters.Add(component => component.Id, DeviceId));
            authorization.SetPolicies(PermissionCatalog.MedicalDevicesView);
            await page.Find("form").SubmitAsync();
            Assert.Empty(page.FindAll("form"));
            Assert.DoesNotContain("INV-1", page.Markup);
            Assert.Contains("nicht berechtigt", page.Markup);
        }

        mediator.Verify(service => service.SendCommandAsync(
            It.IsAny<ICommand<OperationResult<MedicalDeviceResult>>>(), It.IsAny<CancellationToken>()), Times.Never);
        mediator.Verify(service => service.SendCommandAsync(
            It.IsAny<ICommand<OperationResult>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Detail_loading_failure_does_not_expose_an_editable_form(bool edit)
    {
        var mediator = CreateMediator();
        mediator.Setup(service => service.SendQueryAsync<OperationResult<MedicalDeviceResult>>(
                It.IsAny<IQuery<OperationResult<MedicalDeviceResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<MedicalDeviceResult>.Failure(Error("Gerät nicht verfügbar.")));
        mediator.Setup(service => service.SendQueryAsync<OperationResult<MedicalDeviceManagementResult>>(
                It.IsAny<IQuery<OperationResult<MedicalDeviceManagementResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<MedicalDeviceManagementResult>.Failure(Error("Gerät nicht verfügbar.")));
        await using var context = CreateContext(mediator, PermissionCatalog.MedicalDevicesManage,
            PermissionCatalog.MedicalDevicesInspect, PermissionCatalog.MedicalDevicesView);
        var markup = edit
            ? context.Render<RestoredEditForm>(parameters => parameters.Add(component => component.Id, DeviceId)).Markup
            : context.Render<RestoredInspection>(parameters => parameters.Add(component => component.Id, DeviceId)).Markup;

        Assert.Contains("Gerät nicht verfügbar.", markup);
        Assert.DoesNotContain("Entwurf", markup);
        Assert.DoesNotContain("<form", markup);
    }

    [Fact]
    public async Task Loading_and_saving_failures_are_visible_and_do_not_discard_input()
    {
        var mediator = CreateMediator();
        mediator.Setup(service => service.SendQueryAsync<OperationResult<MedicalDeviceCreationDefaultsResult>>(
                It.IsAny<IQuery<OperationResult<MedicalDeviceCreationDefaultsResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<MedicalDeviceCreationDefaultsResult>.Failure(Error("Laden fehlgeschlagen.")));
        await using (var context = CreateContext(mediator, PermissionCatalog.MedicalDevicesManage))
        {
            var page = context.Render<MedicalDeviceForm>();
            Assert.Contains("Laden fehlgeschlagen.", page.Markup);
            Assert.Empty(page.FindAll("form"));
        }

        mediator = CreateMediator();
        mediator.Setup(service => service.SendCommandAsync(
                It.IsAny<ICommand<OperationResult>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Failure(Error("Speichern fehlgeschlagen.")));
        await using var inspectionContext = CreateContext(mediator, PermissionCatalog.MedicalDevicesInspect, PermissionCatalog.MedicalDevicesView);
        var inspection = inspectionContext.Render<MedicalDeviceInspection>(parameters => parameters.Add(component => component.Id, DeviceId));
        inspection.Instance.Form!.InspectionDate = new DateTime(2026, 1, 1);
        inspection.Instance.Form.InspectorOrOrganization = "Test";
        inspection.Instance.Form.InspectionTypeAndNotes = "Prüfung";
        inspection.Instance.Form.Outcome = InspectionOutcome.Passed;
        await inspection.Find("form").SubmitAsync();
        Assert.Contains("Speichern fehlgeschlagen.", inspection.Markup);
        Assert.Equal("Test", inspection.Instance.Form.InspectorOrOrganization);
    }

    [Fact]
    public async Task Restored_forms_are_preserved_only_for_the_matching_device()
    {
        var mediator = CreateMediator();
        var other = Guid.NewGuid();
        await using (var context = CreateContext(mediator, PermissionCatalog.MedicalDevicesManage))
        {
            var create = context.Render<RestoredCreateForm>();
            Assert.Equal("Entwurf", create.Instance.Form!.InventoryNumber);
            Assert.Equal(36, create.Instance.Form.InspectionIntervalMonths);
            mediator.Verify(service => service.SendQueryAsync<OperationResult<MedicalDeviceCreationDefaultsResult>>(
                It.IsAny<IQuery<OperationResult<MedicalDeviceCreationDefaultsResult>>>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        await using (var context = CreateContext(mediator, PermissionCatalog.MedicalDevicesManage))
        {
            var edit = context.Render<RestoredEditForm>(parameters => parameters.Add(component => component.Id, DeviceId));
            Assert.Equal("Entwurf", edit.Instance.Form!.InventoryNumber);
        }

        await using (var context = CreateContext(mediator, PermissionCatalog.MedicalDevicesInspect))
        {
            var inspection = context.Render<RestoredInspection>(parameters => parameters.Add(component => component.Id, DeviceId));
            Assert.Equal("Entwurf", inspection.Instance.Form!.InspectorOrOrganization);
        }

        await using (var context = CreateContext(mediator, PermissionCatalog.MedicalDevicesManage))
        {
            var mismatched = context.Render<RestoredEditForm>(parameters => parameters.Add(component => component.Id, other));
            Assert.Equal("INV-1", mismatched.Instance.Form!.InventoryNumber);
            Assert.Equal(other, mismatched.Instance.Form.DeviceId);
        }

        await using (var context = CreateContext(mediator, PermissionCatalog.MedicalDevicesInspect))
        {
            var mismatchedInspection = context.Render<RestoredInspection>(parameters => parameters.Add(component => component.Id, other));
            Assert.Equal("", mismatchedInspection.Instance.Form!.InspectorOrOrganization);
            Assert.Equal(other, mismatchedInspection.Instance.Form.DeviceId);
        }
    }

    [Fact]
    public void Pages_declare_routes_policies_and_serializable_persistent_models()
    {
        var type = typeof(MedicalDeviceForm);
        Assert.Equal(PermissionCatalog.MedicalDevicesManage, type.GetCustomAttribute<AuthorizeAttribute>()?.Policy);
        Assert.Contains(type.GetCustomAttributes<RouteAttribute>(), route => route.Template == "/medical-devices/create");
        Assert.Contains(type.GetCustomAttributes<RouteAttribute>(), route => route.Template == "/medical-devices/{Id:guid}/edit");
        Assert.NotNull(type.GetProperty(nameof(MedicalDeviceForm.Form))!.GetCustomAttribute<PersistentStateAttribute>());
        type = typeof(MedicalDeviceInspection);
        Assert.Equal(PermissionCatalog.MedicalDevicesInspect, type.GetCustomAttribute<AuthorizeAttribute>()?.Policy);
        Assert.Contains(type.GetCustomAttributes<RouteAttribute>(), route => route.Template == "/medical-devices/{Id:guid}/inspect");
        Assert.NotNull(type.GetProperty(nameof(MedicalDeviceInspection.Form))!.GetCustomAttribute<PersistentStateAttribute>());
        var model = new MedicalDeviceForm.MedicalDeviceFormModel { DeviceId = DeviceId, InventoryNumber = "Entwurf", CategoryId = CategoryId };
        Assert.Equal("Entwurf", JsonSerializer.Deserialize<MedicalDeviceForm.MedicalDeviceFormModel>(JsonSerializer.Serialize(model))!.InventoryNumber);
        var inspection = new MedicalDeviceInspection.InspectionFormModel { DeviceId = DeviceId, InspectorOrOrganization = "Entwurf" };
        Assert.Equal(DeviceId, JsonSerializer.Deserialize<MedicalDeviceInspection.InspectionFormModel>(JsonSerializer.Serialize(inspection))!.DeviceId);
    }

    private static BunitTestContext CreateContext(Mock<IMediator> mediator, params string[] policies)
    {
        var context = new BunitTestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        context.Services.AddSingleton(mediator.Object);
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Testbenutzer");
        authorization.SetPolicies(policies);
        return context;
    }

    private static Mock<IMediator> CreateMediator()
    {
        var mediator = new Mock<IMediator>();
        mediator.Setup(service => service.SendQueryAsync<OperationResult<MedicalDeviceCreationDefaultsResult>>(
                It.IsAny<IQuery<OperationResult<MedicalDeviceCreationDefaultsResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<MedicalDeviceCreationDefaultsResult>.Success(new(12)));
        mediator.Setup(service => service.SendQueryAsync<OperationResult<MedicalDeviceCategoriesResult>>(
                It.IsAny<IQuery<OperationResult<MedicalDeviceCategoriesResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<MedicalDeviceCategoriesResult>.Success(new([
                new MedicalDeviceCategoryResult(CategoryId, "Kategorie", true)])));
        mediator.Setup(service => service.SendQueryAsync<OperationResult<IReadOnlyList<VehicleAssignmentOption>>>(
                It.IsAny<IQuery<OperationResult<IReadOnlyList<VehicleAssignmentOption>>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<IReadOnlyList<VehicleAssignmentOption>>.Success([
                new VehicleAssignmentOption(VehicleId, "B-1234", "RTW")]));
        mediator.Setup(service => service.SendQueryAsync<OperationResult<MedicalDeviceResult>>(
                It.IsAny<IQuery<OperationResult<MedicalDeviceResult>>>(), It.IsAny<CancellationToken>()))
            .Returns((IQuery<OperationResult<MedicalDeviceResult>> query, CancellationToken _) =>
                Task.FromResult(OperationResult<MedicalDeviceResult>.Success(Device(((GetMedicalDeviceByIdQuery)query).Id))));
        mediator.Setup(service => service.SendQueryAsync<OperationResult<MedicalDeviceManagementResult>>(
                It.IsAny<IQuery<OperationResult<MedicalDeviceManagementResult>>>(), It.IsAny<CancellationToken>()))
            .Returns((IQuery<OperationResult<MedicalDeviceManagementResult>> query, CancellationToken _) =>
                Task.FromResult(OperationResult<MedicalDeviceManagementResult>.Success(
                    ManagementDevice(((GetMedicalDeviceForManagementQuery)query).Id))));
        mediator.Setup(service => service.SendCommandAsync(
                It.IsAny<ICommand<OperationResult<MedicalDeviceResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<MedicalDeviceResult>.Success(Device(DeviceId)));
        mediator.Setup(service => service.SendCommandAsync(
                It.IsAny<ICommand<OperationResult>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        return mediator;
    }

    private static MedicalDeviceResult Device(Guid id) => new(id, "INV-1", "SN-1", "Hersteller", "Modell", "Kategorie",
        new DateOnly(2024, 1, 2), DeviceAssignmentType.Vehicle, "B-1234 – RTW", VehicleId.ToString("D"), 12, new DateOnly(2027, 3, 4),
        DeviceStatus.Operational, true, false, false, false, []);

    private static MedicalDeviceManagementResult ManagementDevice(Guid id) => new(id, "INV-1", "SN-1", "Hersteller", "Modell", "Kategorie",
        new DateOnly(2024, 1, 2), DeviceAssignmentType.Vehicle, "B-1234 – RTW", VehicleId.ToString("D"), 12, new DateOnly(2027, 3, 4))
    {
        CategoryId = CategoryId
    };

    private static ResultError Error(string message) => new("Test.Fehler", message, ResultErrorType.Unavailable);

    private static void FillDevice(MedicalDeviceForm.MedicalDeviceFormModel form)
    {
        form.SerialNumber = "SN-1";
        form.Manufacturer = "Hersteller";
        form.Model = "Modell";
        form.CategoryId = CategoryId;
        form.AcquisitionOrCommissioningDate = new DateTime(2024, 1, 2);
        form.AssignmentType = DeviceAssignmentType.Vehicle;
        form.LocationLabel = "B-1234 – RTW";
        form.LocationReference = VehicleId.ToString("D");
        form.VehicleId = VehicleId;
        form.NextInspectionDueDate = new DateTime(2027, 3, 4);
    }

    public sealed class RestoredCreateForm : MedicalDeviceForm
    {
        public RestoredCreateForm() => Form = new MedicalDeviceFormModel { Initialized = true, InventoryNumber = "Entwurf", InspectionIntervalMonths = 36 };
    }

    public sealed class RestoredEditForm : MedicalDeviceForm
    {
        public RestoredEditForm() => Form = new MedicalDeviceFormModel { Initialized = true, DeviceId = DeviceIdValue, InventoryNumber = "Entwurf" };
        private static Guid DeviceIdValue => MedicalDeviceFormsTests.DeviceId;
    }

    public sealed class RestoredInspection : MedicalDeviceInspection
    {
        public RestoredInspection() => Form = new InspectionFormModel { DeviceId = MedicalDeviceFormsTests.DeviceId, InspectorOrOrganization = "Entwurf" };
    }
}