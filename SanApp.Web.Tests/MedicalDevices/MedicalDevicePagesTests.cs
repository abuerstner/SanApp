using System.ComponentModel.DataAnnotations;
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
using SanApp.Domain.MedicalDevices;
using SanApp.Web.Components.Pages.MedicalDevices;
using SanApp.Web.Services;
using MedicalDevicesPage = SanApp.Web.Components.Pages.MedicalDevices.MedicalDevices;
using Xunit;

namespace SanApp.Web.Tests.MedicalDevices;

public sealed class MedicalDevicePagesTests
{
    private static readonly Guid CategoryId = Guid.Parse("46afc2fd-a1d4-47b6-9a9f-bbc06d4824dc");
    [Fact]
    public void Pages_require_view_permission_and_filter_state_is_persistent()
    {
        foreach (var type in new[] { typeof(MedicalDevicesPage), typeof(MedicalDeviceDetails) })
        {
            var authorization = Assert.Single(type.GetCustomAttributes(typeof(AuthorizeAttribute), true));
            Assert.Equal(PermissionCatalog.MedicalDevicesView, ((AuthorizeAttribute)authorization).Policy);
        }

        foreach (var name in new[] { "SearchText", "CurrentPage" })
        {
            Assert.NotNull(typeof(MedicalDevicesPage).GetProperty(name)?.GetCustomAttributes(typeof(PersistentStateAttribute), true).SingleOrDefault());
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task List_and_details_show_actions_for_independent_permissions(bool manage, bool inspect)
    {
        await using var context = CreateContext(manage, inspect);
        var device = CreateDevice();
        context.Services.AddSingleton(CreateMediator(device).Object);

        var list = context.Render<MedicalDevicesPage>();
        var details = context.Render<MedicalDeviceDetails>(parameters => parameters.Add(page => page.Id, device.Id));

        var grid = Assert.Single(list.FindComponents<MudDataGrid<MedicalDeviceResult>>());
        Assert.True(grid.Instance.HorizontalScrollbar);
        var actionsColumn = Assert.Single(list.FindComponents<TemplateColumn<MedicalDeviceResult>>(),
            column => column.Instance.Title == "Aktionen");
        Assert.True(actionsColumn.Instance.StickyRight);
        Assert.Contains("INV-123", list.Markup);
        Assert.Contains("src=\"/pictures/EKG.jpeg\"", list.Markup);
        var row = list.Find("tbody tr");
        var links = row.QuerySelectorAll("a");
        Assert.Equal(3, links.Length);
        Assert.All(links, link => Assert.Null(link.GetAttribute("href")));
        Assert.DoesNotContain("Details", row.TextContent);
        Assert.Equal(manage, list.Markup.Contains("Gerät erstellen", StringComparison.Ordinal));
        var actionButtons = list.FindComponents<MudIconButton>();
        var editButtons = actionButtons.Where(button => button.Instance.Icon == Icons.Material.Filled.Edit).ToArray();
        Assert.Equal(manage, editButtons.Length == 1);
        Assert.All(editButtons, button => Assert.Null(button.Instance.Href));
        Assert.All(editButtons, button => Assert.True(button.Instance.OnClick.HasDelegate));
        var inspectButtons = actionButtons.Where(button => button.Instance.Icon == Icons.Material.Filled.FactCheck).ToArray();
        Assert.Equal(inspect, inspectButtons.Length == 1);
        Assert.All(inspectButtons, button => Assert.Null(button.Instance.Href));
        Assert.All(inspectButtons, button => Assert.True(button.Instance.OnClick.HasDelegate));
        Assert.Equal(manage, list.Markup.Contains("aria-label=\"Bearbeiten\"", StringComparison.Ordinal));
        Assert.Equal(inspect, list.Markup.Contains("aria-label=\"Prüfen\"", StringComparison.Ordinal));
        Assert.Equal(manage, details.Markup.Contains("Ausmustern", StringComparison.Ordinal));
        Assert.Equal(inspect, details.Markup.Contains($"/medical-devices/{device.Id}/inspect", StringComparison.Ordinal));
        Assert.Contains("Prüfhistorie", details.Markup);
        Assert.Contains("Prüfstelle", details.Markup);
        Assert.Contains("Nicht bestanden", details.Markup);
        Assert.Contains("15.01.2026", details.Markup);
        var properties = details.Find("dl.medical-device-properties");
        Assert.Equal(new[] { "Beschaffung / Inbetriebnahme", "Standort / Zuordnung", "Nächste Prüfung" }, properties.QuerySelectorAll("dt").Select(label => label.TextContent.Trim()).ToArray());
        Assert.Equal(new[] { "01.01.2024", "Lager (Lagerort)", "15.01.2027 — Prüfintervall: 12 Monate" }, properties.QuerySelectorAll("dd").Select(value => value.TextContent.Trim()).ToArray());
        Assert.Empty(properties.QuerySelectorAll("table"));
        Assert.DoesNotContain("Referenz:", details.Markup);
        var columns = details.FindComponents<MudItem>();
        Assert.Equal(2, columns.Count);
        Assert.True(columns[0].Markup.IndexOf("Kategorie: Notfall", StringComparison.Ordinal) < columns[0].Markup.IndexOf("src=\"/pictures/EKG.jpeg\"", StringComparison.Ordinal));
        Assert.Contains("Hersteller Defibrillator (INV-123)", columns[1].Markup);
        Assert.Contains("Seriennummer: SN-123", columns[1].Markup);
        Assert.Contains(columns[1].FindComponents<MudAlert>(), alert => alert.Instance.Severity == Severity.Success);
    }

    [Theory]
    [InlineData(DeviceStatus.Operational, "Betriebsbereit", Color.Success)]
    [InlineData(DeviceStatus.DueSoon, "Bald fällig", Color.Warning)]
    [InlineData(DeviceStatus.Overdue, "Überfällig / Gesperrt", Color.Error)]
    [InlineData(DeviceStatus.Defective, "Defekt / Gesperrt", Color.Error)]
    [InlineData(DeviceStatus.Decommissioned, "Ausgemustert", Color.Default)]
    public async Task List_shows_status_as_colored_icon_with_status_tooltip(
        DeviceStatus status, string tooltipText, Color color)
    {
        await using var context = CreateContext();
        var device = CreateDevice() with
        {
            Status = status,
            IsOperational = status is DeviceStatus.Operational or DeviceStatus.DueSoon,
            IsDecommissioned = status == DeviceStatus.Decommissioned
        };
        context.Services.AddSingleton(CreateMediator(device).Object);

        var page = context.Render<MedicalDevicesPage>();
        var expectedIcon = status switch
        {
            DeviceStatus.Operational => Icons.Material.Filled.CheckCircle,
            DeviceStatus.DueSoon => Icons.Material.Filled.Schedule,
            DeviceStatus.Overdue => Icons.Material.Filled.Error,
            DeviceStatus.Defective => Icons.Material.Filled.Build,
            DeviceStatus.Decommissioned => Icons.Material.Filled.Block,
            _ => Icons.Material.Filled.HelpOutline
        };
        var icon = Assert.Single(page.FindComponents<MudIcon>(), component => component.Instance.Icon == expectedIcon);
        var tooltip = Assert.Single(page.FindComponents<MudTooltip>(), component => component.Instance.Text == tooltipText);

        Assert.Equal(color, icon.Instance.Color);
        Assert.Equal(tooltipText, tooltip.Instance.Text);
        Assert.Contains($"aria-label=\"{tooltipText}\"", page.Find("tbody tr").InnerHtml);
        Assert.DoesNotContain(tooltipText, page.Find("tbody tr").TextContent);
    }

    [Fact]
    public async Task Details_link_opens_a_dialog_that_can_be_closed_without_navigation()
    {
        await using var context = CreateContext();
        var device = CreateDevice();
        context.Services.AddSingleton(CreateMediator(device).Object);
        var page = context.Render<MedicalDevicesPage>();
        var provider = page.FindComponent<MudDialogProvider>();

        var detailsLink = page.FindComponents<MudLink>().First();
        var openTask = page.InvokeAsync(() => detailsLink.Instance.OnClick.InvokeAsync(new MouseEventArgs()));

        provider.WaitForAssertion(() =>
        {
            Assert.Contains("Prüfhistorie", provider.Markup);
            Assert.Contains("Schließen", provider.Markup);
            Assert.DoesNotContain("Zur Übersicht", provider.Markup);
        });
        Assert.Equal("http://localhost/", context.Services.GetRequiredService<NavigationManager>().Uri);

        await provider.FindAll("button").Single(button => button.TextContent.Trim() == "Schließen").ClickAsync();
        await openTask;

        provider.WaitForAssertion(() => Assert.Empty(provider.FindAll(".mud-dialog")));
    }

    [Fact]
    public async Task Edit_action_in_details_dialog_replaces_it_with_the_edit_dialog()
    {
        await using var context = CreateContext(manage: true);
        var device = CreateDevice();
        var mediator = CreateMediator(device);
        mediator.Setup(service => service.SendQueryAsync<OperationResult<MedicalDeviceManagementResult>>(
                It.IsAny<IQuery<OperationResult<MedicalDeviceManagementResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<MedicalDeviceManagementResult>.Success(new(
                device.Id, device.InventoryNumber, device.SerialNumber, device.Manufacturer, device.Model, device.Category,
                device.AcquisitionOrCommissioningDate, device.AssignmentType, device.LocationLabel, device.LocationReference,
                device.InspectionIntervalMonths, device.NextInspectionDueDate) { CategoryId = CategoryId }));
        mediator.Setup(service => service.SendQueryAsync<OperationResult<MedicalDeviceCategoriesResult>>(
                It.IsAny<IQuery<OperationResult<MedicalDeviceCategoriesResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<MedicalDeviceCategoriesResult>.Success(new([
                new MedicalDeviceCategoryResult(CategoryId, "Notfall", true, "/pictures/EKG.jpeg")] )));
        context.Services.AddSingleton(mediator.Object);

        var page = context.Render<MedicalDevicesPage>();
        var provider = page.FindComponent<MudDialogProvider>();
        var detailsLink = page.FindComponents<MudLink>().First();
        var openTask = page.InvokeAsync(() => detailsLink.Instance.OnClick.InvokeAsync(new MouseEventArgs()));

        provider.WaitForAssertion(() => Assert.Contains("Prüfhistorie", provider.Markup));
        await provider.FindAll("button").Single(button => button.TextContent.Trim() == "Bearbeiten").ClickAsync();

        provider.WaitForAssertion(() =>
        {
            Assert.Contains("Gerät bearbeiten", provider.Markup);
            Assert.Contains("<form", provider.Markup);
            Assert.DoesNotContain("Prüfhistorie", provider.Markup);
            Assert.Equal("http://localhost/", context.Services.GetRequiredService<NavigationManager>().Uri);
            Assert.Single(provider.FindAll(".mud-dialog"));
        });

        await provider.FindAll("button").Single(button => button.TextContent.Trim() == "Abbrechen").ClickAsync();
        await openTask;
        provider.WaitForAssertion(() => Assert.Empty(provider.FindAll(".mud-dialog")));
    }

    [Fact]
    public async Task Edit_button_opens_the_edit_form_in_a_dialog()
    {
        await using var context = CreateContext(manage: true);
        var device = CreateDevice();
        var mediator = CreateMediator(device);
        mediator.Setup(service => service.SendQueryAsync<OperationResult<MedicalDeviceManagementResult>>(
                It.IsAny<IQuery<OperationResult<MedicalDeviceManagementResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<MedicalDeviceManagementResult>.Success(new(
                device.Id, device.InventoryNumber, device.SerialNumber, device.Manufacturer, device.Model, device.Category,
                device.AcquisitionOrCommissioningDate, device.AssignmentType, device.LocationLabel, device.LocationReference,
                device.InspectionIntervalMonths, device.NextInspectionDueDate) { CategoryId = CategoryId }));
        mediator.Setup(service => service.SendQueryAsync<OperationResult<MedicalDeviceCategoriesResult>>(
                It.IsAny<IQuery<OperationResult<MedicalDeviceCategoriesResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<MedicalDeviceCategoriesResult>.Success(new([
                new MedicalDeviceCategoryResult(CategoryId, "Notfall", true, "/pictures/EKG.jpeg")] )));
        context.Services.AddSingleton(mediator.Object);

        var page = context.Render<MedicalDevicesPage>();
        var provider = page.FindComponent<MudDialogProvider>();
        var editButton = page.FindComponents<MudIconButton>()
            .Single(button => button.Instance.Icon == Icons.Material.Filled.Edit);
        var openTask = page.InvokeAsync(() => editButton.Instance.OnClick.InvokeAsync(new MouseEventArgs()));

        provider.WaitForAssertion(() =>
        {
            Assert.Contains("Gerät bearbeiten", provider.Markup);
            Assert.Contains("<form", provider.Markup);
        });

        await provider.FindAll("button").Single(button => button.TextContent.Trim() == "Abbrechen").ClickAsync();
        await openTask;
        provider.WaitForAssertion(() => Assert.Empty(provider.FindAll(".mud-dialog")));
    }

    [Fact]
    public async Task Create_button_opens_the_create_form_in_a_dialog()
    {
        await using var context = CreateContext(manage: true);
        var device = CreateDevice();
        var mediator = CreateMediator(device);
        mediator.Setup(service => service.SendQueryAsync<OperationResult<MedicalDeviceCreationDefaultsResult>>(
                It.IsAny<IQuery<OperationResult<MedicalDeviceCreationDefaultsResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<MedicalDeviceCreationDefaultsResult>.Success(new(12)));
        mediator.Setup(service => service.SendQueryAsync<OperationResult<MedicalDeviceCategoriesResult>>(
                It.IsAny<IQuery<OperationResult<MedicalDeviceCategoriesResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<MedicalDeviceCategoriesResult>.Success(new([
                new MedicalDeviceCategoryResult(CategoryId, "Notfall", true, "/pictures/EKG.jpeg")] )));
        context.Services.AddSingleton(mediator.Object);

        var page = context.Render<MedicalDevicesPage>();
        var provider = page.FindComponent<MudDialogProvider>();
        var createButton = page.FindAll("button").Single(button => button.TextContent.Trim() == "Gerät erstellen");
        var openTask = createButton.ClickAsync();

        provider.WaitForAssertion(() =>
        {
            Assert.Contains("Gerät erfassen", provider.Markup);
            Assert.Contains("Wird beim Speichern automatisch", provider.Markup);
            Assert.Contains("<form", provider.Markup);
        });
        Assert.Equal("http://localhost/", context.Services.GetRequiredService<NavigationManager>().Uri);

        await provider.FindAll("button").Single(button => button.TextContent.Trim() == "Abbrechen").ClickAsync();
        await openTask;
        provider.WaitForAssertion(() => Assert.Empty(provider.FindAll(".mud-dialog")));
    }

    [Fact]
    public async Task Inspection_button_opens_the_inspection_form_in_a_dialog()
    {
        await using var context = CreateContext(inspect: true);
        var device = CreateDevice();
        context.Services.AddSingleton(CreateMediator(device).Object);

        var page = context.Render<MedicalDevicesPage>();
        var provider = page.FindComponent<MudDialogProvider>();
        var inspectButton = page.FindComponents<MudIconButton>()
            .Single(button => button.Instance.Icon == Icons.Material.Filled.FactCheck);
        var openTask = page.InvokeAsync(() => inspectButton.Instance.OnClick.InvokeAsync(new MouseEventArgs()));

        provider.WaitForAssertion(() =>
        {
            Assert.Contains("Geräteprüfung erfassen", provider.Markup);
            Assert.Contains("Prüfungsart und Bemerkungen", provider.Markup);
            Assert.Contains("<form", provider.Markup);
        });
        Assert.Equal("http://localhost/", context.Services.GetRequiredService<NavigationManager>().Uri);

        await provider.FindAll("button").Single(button => button.TextContent.Trim() == "Abbrechen").ClickAsync();
        await openTask;
        provider.WaitForAssertion(() => Assert.Empty(provider.FindAll(".mud-dialog")));
    }

    [Fact]
    public async Task Inspect_action_in_details_dialog_opens_over_details_and_close_returns_to_details()
    {
        await using var context = CreateContext(inspect: true);
        var device = CreateDevice();
        context.Services.AddSingleton(CreateMediator(device).Object);

        var page = context.Render<MedicalDevicesPage>();
        var provider = page.FindComponent<MudDialogProvider>();
        var detailsLink = page.FindComponents<MudLink>().First();
        var openTask = page.InvokeAsync(() => detailsLink.Instance.OnClick.InvokeAsync(new MouseEventArgs()));

        provider.WaitForAssertion(() => Assert.Contains("Prüfhistorie", provider.Markup));
        var inspectTask = provider.FindAll("button").Single(button => button.TextContent.Trim() == "Prüfen").ClickAsync();

        provider.WaitForAssertion(() =>
        {
            Assert.Contains("Geräteprüfung erfassen", provider.Markup);
            Assert.Contains("<form", provider.Markup);
            Assert.Contains("Prüfhistorie", provider.Markup);
            Assert.Equal("http://localhost/", context.Services.GetRequiredService<NavigationManager>().Uri);
            Assert.Equal(2, provider.FindAll(".mud-dialog").Count);
        });

        await provider.FindAll("button").Single(button => button.TextContent.Trim() == "Abbrechen").ClickAsync();
        await inspectTask;
        provider.WaitForAssertion(() =>
        {
            Assert.Contains("Prüfhistorie", provider.Markup);
            Assert.DoesNotContain("Geräteprüfung erfassen", provider.Markup);
            Assert.Single(provider.FindAll(".mud-dialog"));
        });

        await provider.FindAll("button").Single(button => button.TextContent.Trim() == "Schließen").ClickAsync();
        await openTask;
        provider.WaitForAssertion(() => Assert.Empty(provider.FindAll(".mud-dialog")));
    }

    [Theory]
    [InlineData(DeviceStatus.Operational, Severity.Success)]
    [InlineData(DeviceStatus.DueSoon, Severity.Warning)]
    [InlineData(DeviceStatus.Overdue, Severity.Error)]
    [InlineData(DeviceStatus.Defective, Severity.Error)]
    [InlineData(DeviceStatus.Decommissioned, Severity.Normal)]
    public async Task Details_show_device_status_in_second_column_with_matching_alert_severity(DeviceStatus status, Severity severity)
    {
        await using var context = CreateContext();
        var device = CreateDevice() with { Status = status };
        context.Services.AddSingleton(CreateMediator(device).Object);

        var page = context.Render<MedicalDeviceDetails>(parameters => parameters.Add(item => item.Id, device.Id));
        var columns = page.FindComponents<MudItem>();

        Assert.Equal(2, columns.Count);
        Assert.Contains(columns[1].FindComponents<MudAlert>(), alert => alert.Instance.Severity == severity);
    }

    [Fact]
    public async Task Datagrid_exposes_column_filters_and_integrated_paging()
    {
        await using var context = CreateContext();
        context.Services.AddSingleton(CreateMediator(CreateDevice()).Object);

        var page = context.Render<MedicalDevicesPage>();
        var grid = page.FindComponent<MudDataGrid<MedicalDeviceResult>>();

        Assert.True(grid.Instance.Filterable);
        Assert.Contains("Kategorie", grid.Markup);
        Assert.Contains("Standort / Zuordnung", grid.Markup);
        Assert.Contains("Status", grid.Markup);
        Assert.Single(page.FindComponents<MudDataGridPager<MedicalDeviceResult>>());
        Assert.DoesNotContain("Sortieren nach", page.Markup);
    }

    [Theory]
    [InlineData("MudDataGrid_Filter", "Filtern")]
    [InlineData("MudDataGrid_Operator", "Operator")]
    [InlineData("MudDataGrid_Value", "Wert")]
    [InlineData("MudDataGrid_FilterValue", "Filterwert")]
    [InlineData("MudDataGrid_Clear", "Zurücksetzen")]
    [InlineData("MudDataGrid_Contains", "Enthält")]
    [InlineData("MudDataGrid_NotContains", "Enthält nicht")]
    [InlineData("MudDataGrid_IsAfter", "Ist nach")]
    [InlineData("MudDataGrid_GreaterThanOrEqualSign", "Größer oder gleich")]
    public void Datagrid_filter_texts_are_localized_in_german(string key, string expected)
    {
        var localizer = new GermanMudLocalizer();
        var interceptor = new DefaultLocalizationInterceptor(
            Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance, localizer)
        {
            IgnoreDefaultEnglish = true
        };

        Assert.Equal(expected, interceptor.Handle(key).Value);
    }

    [Theory]
    [InlineData("MudDataGridPager_RowsPerPage", "Zeilen pro Seite:")]
    [InlineData("MudDataGridPager_InfoFormat", "{0}-{1} von {2}")]
    [InlineData("MudDataGridPager_AllItems", "Alle")]
    [InlineData("MudDataGridPager_FirstPage", "Erste Seite")]
    [InlineData("MudDataGridPager_PreviousPage", "Vorherige Seite")]
    [InlineData("MudDataGridPager_NextPage", "Nächste Seite")]
    [InlineData("MudDataGridPager_LastPage", "Letzte Seite")]
    public void Datagrid_pager_texts_are_localized_in_german(string key, string expected)
    {
        var localizer = new GermanMudLocalizer();
        var interceptor = new DefaultLocalizationInterceptor(
            Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance, localizer)
        {
            IgnoreDefaultEnglish = true
        };

        Assert.Equal(expected, interceptor.Handle(key).Value);
    }

    [Theory]
    [InlineData(DeviceStatus.Operational, "Betriebsbereit")]
    [InlineData(DeviceStatus.DueSoon, "Bald fällig")]
    [InlineData(DeviceStatus.Overdue, "Überfällig")]
    [InlineData(DeviceStatus.Defective, "Defekt")]
    [InlineData(DeviceStatus.Decommissioned, "Ausgemustert")]
    public void Device_status_filter_values_have_german_display_names(DeviceStatus status, string expected)
    {
        var display = typeof(DeviceStatus).GetField(status.ToString())?
            .GetCustomAttributes(typeof(DisplayAttribute), false)
            .Cast<DisplayAttribute>()
            .SingleOrDefault();

        Assert.Equal(expected, display?.GetName());
    }

    [Fact]
    public async Task Datagrid_uses_category_dropdown_filter_and_loads_all_categories()
    {
        await using var context = CreateContext();
        var mediator = CreateMediator(CreateDevice());
        GetMedicalDeviceCategoriesQuery? categoryQuery = null;
        mediator.Setup(service => service.SendQueryAsync<OperationResult<MedicalDeviceCategoriesResult>>(
                It.IsAny<IQuery<OperationResult<MedicalDeviceCategoriesResult>>>(), It.IsAny<CancellationToken>()))
            .Returns((IQuery<OperationResult<MedicalDeviceCategoriesResult>> query, CancellationToken _) =>
            {
                categoryQuery = Assert.IsType<GetMedicalDeviceCategoriesQuery>(query);
                return Task.FromResult(OperationResult<MedicalDeviceCategoriesResult>.Success(new([
                    new MedicalDeviceCategoryResult(CategoryId, "Notfall", true),
                    new MedicalDeviceCategoryResult(Guid.NewGuid(), "Altbestand", false)])));
            });
        context.Services.AddSingleton(mediator.Object);

        var page = context.Render<MedicalDevicesPage>();
        var grid = page.FindComponent<MudDataGrid<MedicalDeviceResult>>();
        var categoryColumn = Assert.Single(page.FindComponents<PropertyColumn<MedicalDeviceResult, string>>(),
            column => column.Instance.Title == "Kategorie");

        Assert.Equal(DataGridFilterMode.ColumnFilterMenu, grid.Instance.FilterMode);
        Assert.NotNull(categoryColumn.Instance.FilterTemplate);
        Assert.NotNull(categoryQuery);
        Assert.True(categoryQuery.IncludeInactive);
    }

    [Fact]
    public async Task Datagrid_quick_filter_and_page_controls_replace_external_search_and_filters()
    {
        await using var context = CreateContext();
        var device = CreateDevice();
        var queries = new List<GetMedicalDevicesQuery>();
        context.Services.AddSingleton(CreateMediator(device, queries).Object);
        var page = context.Render<MedicalDevicesPage>();

        var grid = page.FindComponent<MudDataGrid<MedicalDeviceResult>>();
        Assert.True(grid.Instance.QuickFilter!(device));
        var search = page.FindComponents<MudTextField<string>>().Single(field => field.Instance.Label == "Suche");
        await page.InvokeAsync(() => search.Instance.ValueChanged.InvokeAsync("not-found"));

        Assert.False(grid.Instance.QuickFilter!(device));
        Assert.Single(queries);
        Assert.Null(queries[0].SearchText);
        Assert.Null(queries[0].Status);
        Assert.Null(queries[0].CategoryId);
        Assert.Null(queries[0].Location);
        Assert.Null(queries[0].SortBy);
        Assert.Equal(1, queries[0].PageNumber);
        Assert.Equal(100, queries[0].PageSize);
        Assert.DoesNotContain("Status</label>", page.Markup);
        Assert.DoesNotContain("Kategorie</label>", page.Markup);
        Assert.DoesNotContain("Standort / Zuordnung</label>", page.Markup);
    }

    [Fact]
    public async Task Restored_search_text_filters_the_datagrid_locally()
    {
        await using var context = CreateContext();
        var device = CreateDevice();
        context.Services.AddSingleton(CreateMediator(device).Object);
        var page = context.Render<MedicalDevicesPage>();
        var search = page.FindComponents<MudTextField<string>>().Single(field => field.Instance.Label == "Suche");

        await page.InvokeAsync(() => search.Instance.ValueChanged.InvokeAsync("INV-123"));
        Assert.Contains("INV-123", page.Markup);
        await page.InvokeAsync(() => search.Instance.ValueChanged.InvokeAsync("other"));

        Assert.DoesNotContain("INV-123", page.Markup);
    }

    [Fact]
    public async Task Restored_search_is_applied_locally_after_the_unfiltered_initial_query()
    {
        await using var context = CreateContext();
        var queries = new List<GetMedicalDevicesQuery>();
        context.Services.AddSingleton(CreateMediator(CreateDevice(), queries).Object);

        var page = context.Render<RestoredMedicalDevicesPage>();

        var query = Assert.Single(queries);
        var grid = page.FindComponent<MudDataGrid<MedicalDeviceResult>>();
        Assert.True(grid.Instance.QuickFilter!(CreateDevice()));
        Assert.Null(query.SearchText);
        Assert.Null(query.Status);
        Assert.Null(query.CategoryId);
        Assert.Null(query.Location);
        Assert.Null(query.SortBy);
        Assert.Equal(1, query.PageNumber);
        Assert.Equal(100, query.PageSize);
    }

    [Fact]
    public async Task Cancelled_action_does_not_send_command()
    {
        await using var context = CreateContext(manage: true);
        var device = CreateDevice();
        var mediator = CreateMediator(device);
        context.Services.AddSingleton(mediator.Object);
        var page = context.Render<MedicalDeviceDetails>(parameters => parameters.Add(item => item.Id, device.Id));

        await ClickAsync(page, "Ausmustern");
        await ClickAsync(page, "Abbrechen");

        mediator.Verify(service => service.SendCommandAsync(It.IsAny<ICommand<OperationResult>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("Sperren", false, typeof(LockMedicalDeviceCommand), "Das Gerät wurde manuell gesperrt.")]
    [InlineData("Entsperren", true, typeof(UnlockMedicalDeviceCommand), "Die manuelle Sperre wurde aufgehoben.")]
    [InlineData("Ausmustern", false, typeof(DecommissionMedicalDeviceCommand), "Das Gerät wurde ausgemustert.")]
    public async Task Confirmed_action_sends_command_and_refreshes_details(string action, bool manuallyLocked, Type commandType, string expectedMessage)
    {
        await using var context = CreateContext(manage: true);
        var device = CreateDevice() with { IsManuallyLocked = manuallyLocked, IsInspectionLocked = manuallyLocked };
        var mediator = CreateMediator(device);
        context.Services.AddSingleton(mediator.Object);
        var page = context.Render<MedicalDeviceDetails>(parameters => parameters.Add(item => item.Id, device.Id));

        await ClickAsync(page, action);
        if (manuallyLocked) Assert.Contains("Andere Sperrgründe", page.Markup);
        await ClickAsync(page, "Bestätigen");

        ICommand<OperationResult> expectedCommand = action switch
        {
            "Sperren" => new LockMedicalDeviceCommand(device.Id),
            "Entsperren" => new UnlockMedicalDeviceCommand(device.Id),
            _ => new DecommissionMedicalDeviceCommand(device.Id)
        };
        Assert.Equal(commandType, expectedCommand.GetType());
        mediator.Verify(service => service.SendCommandAsync(It.Is<ICommand<OperationResult>>(command => command.Equals(expectedCommand)), It.IsAny<CancellationToken>()), Times.Once);
        mediator.Verify(service => service.SendQueryAsync<OperationResult<MedicalDeviceResult>>(It.IsAny<IQuery<OperationResult<MedicalDeviceResult>>>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
        Assert.Contains(expectedMessage, page.Markup);
        Assert.Contains(page.FindComponents<MudAlert>(), alert => alert.Instance.Severity == Severity.Success);
    }

    [Fact]
    public async Task Command_failure_is_displayed_and_details_are_refreshed()
    {
        await using var context = CreateContext(manage: true);
        var device = CreateDevice();
        var mediator = CreateMediator(device);
        mediator.Setup(service => service.SendCommandAsync(It.IsAny<ICommand<OperationResult>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Failure(new ResultError("conflict", "Das Gerät wurde inzwischen geändert.", ResultErrorType.Conflict)));
        context.Services.AddSingleton(mediator.Object);
        var page = context.Render<MedicalDeviceDetails>(parameters => parameters.Add(item => item.Id, device.Id));

        await ClickAsync(page, "Sperren");
        await ClickAsync(page, "Bestätigen");

        Assert.Contains("Das Gerät wurde inzwischen geändert.", page.Markup);
        mediator.Verify(service => service.SendQueryAsync<OperationResult<MedicalDeviceResult>>(It.IsAny<IQuery<OperationResult<MedicalDeviceResult>>>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task Inspection_lock_cannot_be_manually_unlocked_and_decommissioned_device_has_no_actions()
    {
        await using var context = CreateContext(manage: true, inspect: true);
        var device = CreateDevice() with { IsInspectionLocked = true, Status = DeviceStatus.Defective, IsOperational = false };
        var mediator = CreateMediator(device);
        context.Services.AddSingleton(mediator.Object);
        var page = context.Render<MedicalDeviceDetails>(parameters => parameters.Add(item => item.Id, device.Id));

        Assert.Contains("Wegen nicht bestandener Prüfung gesperrt", page.Markup);
        Assert.DoesNotContain("Entsperren", page.Markup);

        device = device with { IsDecommissioned = true, Status = DeviceStatus.Decommissioned };
        mediator.Setup(service => service.SendQueryAsync<OperationResult<MedicalDeviceResult>>(It.IsAny<IQuery<OperationResult<MedicalDeviceResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<MedicalDeviceResult>.Success(device));
        page.Render(parameters => parameters.Add(item => item.Id, Guid.NewGuid()));
        Assert.DoesNotContain("Ausmustern", page.Markup);
        Assert.DoesNotContain("Prüfen</", page.Markup);
        Assert.DoesNotContain("Bearbeiten</", page.Markup);
    }

    [Fact]
    public async Task Query_errors_are_displayed_instead_of_stale_data()
    {
        await using var context = CreateContext();
        var mediator = new Mock<IMediator>();
        mediator.Setup(service => service.SendQueryAsync<OperationResult<MedicalDeviceListResult>>(It.IsAny<IQuery<OperationResult<MedicalDeviceListResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<MedicalDeviceListResult>.Failure(new ResultError("error", "Liste nicht verfügbar", ResultErrorType.Unavailable)));
        mediator.Setup(service => service.SendQueryAsync<OperationResult<MedicalDeviceResult>>(It.IsAny<IQuery<OperationResult<MedicalDeviceResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<MedicalDeviceResult>.Failure(new ResultError("error", "Gerät nicht verfügbar", ResultErrorType.NotFound)));
        context.Services.AddSingleton(mediator.Object);

        Assert.Contains("Liste nicht verfügbar", context.Render<MedicalDevicesPage>().Markup);
        Assert.Contains("Gerät nicht verfügbar", context.Render<MedicalDeviceDetails>(parameters => parameters.Add(item => item.Id, Guid.NewGuid())).Markup);
    }

    private static BunitTestContext CreateContext(bool manage = false, bool inspect = false)
    {
        var context = new BunitTestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test user");
        var policies = new List<string> { PermissionCatalog.MedicalDevicesView };
        if (manage) policies.Add(PermissionCatalog.MedicalDevicesManage);
        if (inspect) policies.Add(PermissionCatalog.MedicalDevicesInspect);
        authorization.SetPolicies(policies.ToArray());
        return context;
    }

    private static Mock<IMediator> CreateMediator(MedicalDeviceResult device, List<GetMedicalDevicesQuery>? queries = null)
    {
        var mediator = new Mock<IMediator>();
        mediator.Setup(service => service.SendQueryAsync<OperationResult<MedicalDeviceListResult>>(It.IsAny<IQuery<OperationResult<MedicalDeviceListResult>>>(), It.IsAny<CancellationToken>()))
            .Returns((IQuery<OperationResult<MedicalDeviceListResult>> query, CancellationToken _) =>
            {
                var request = Assert.IsType<GetMedicalDevicesQuery>(query);
                queries?.Add(request);
                return Task.FromResult(OperationResult<MedicalDeviceListResult>.Success(new([device], 1, request.PageNumber, request.PageSize)));
            });
        mediator.Setup(service => service.SendQueryAsync<OperationResult<MedicalDeviceCategoriesResult>>(
                It.IsAny<IQuery<OperationResult<MedicalDeviceCategoriesResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<MedicalDeviceCategoriesResult>.Success(new([
                new MedicalDeviceCategoryResult(CategoryId, "Notfall", true)])));
        mediator.Setup(service => service.SendQueryAsync<OperationResult<MedicalDeviceResult>>(It.IsAny<IQuery<OperationResult<MedicalDeviceResult>>>(), It.IsAny<CancellationToken>()))
            .Returns(() => Task.FromResult(OperationResult<MedicalDeviceResult>.Success(device)));
        mediator.Setup(service => service.SendCommandAsync(It.IsAny<ICommand<OperationResult>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult.Success());
        return mediator;
    }

    private static MedicalDeviceResult CreateDevice() => new(
        Guid.NewGuid(), "INV-123", "SN-123", "Hersteller", "Defibrillator", "Notfall",
        new DateOnly(2024, 1, 1), DeviceAssignmentType.StorageLocation, "Lager", "L-1", 12,
        new DateOnly(2027, 1, 15), DeviceStatus.Operational, true, false, false, false,
        [new DeviceInspectionResult(Guid.NewGuid(), new DateOnly(2026, 1, 15), "Prüfstelle", InspectionOutcome.Failed, "Sichtprüfung", new DateOnly(2027, 1, 15))])
    {
        CategoryImagePath = "/pictures/EKG.jpeg"
    };

    public sealed class RestoredMedicalDevicesPage : MedicalDevicesPage
    {
        public RestoredMedicalDevicesPage()
        {
            SearchText = "Defi";
        }
    }

    private static Task ClickAsync(IRenderedComponent<MedicalDeviceDetails> page, string text) =>
        page.FindAll("button").Single(button => button.TextContent.Trim() == text).ClickAsync();
}