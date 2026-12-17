using Bunit;
using BunitTestContext = Bunit.BunitContext;
using Cortex.Mediator;
using Cortex.Mediator.Queries;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using MudBlazor;
using MudBlazor.Services;
using SanApp.Application.Common.Results;
using SanApp.Application.Permissions;
using SanApp.Application.Roles;
using SanApp.Domain.Roles;
using SanApp.Web.Components.Pages.Permissions;
using SanApp.Web.Components.Pages.Roles;
using SanApp.Web.Validation;
using Xunit;

namespace SanApp.Web.Tests.Roles;

public sealed class RoleManagementPagesTests
{
    [Fact]
    public async Task Create_role_dialog_displays_german_labels()
    {
        await using var context = new BunitTestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        context.Services.AddFormValidation();
        context.Services.AddSingleton(Mock.Of<IMediator>());
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test manager");
        authorization.SetPolicies(PermissionCatalog.RolesManage);

        var provider = await OpenCreateDialogAsync(context);

        Assert.Contains("Rolle erstellen", provider.Markup);
        Assert.Contains("Rollenname", provider.Markup);
        Assert.Contains("Speichern", provider.Markup);
        Assert.Contains("Abbrechen", provider.Markup);

        var closeButton = provider.FindComponent<MudIconButton>();
        Assert.Equal(Icons.Material.Filled.Close, closeButton.Instance.Icon);
        Assert.Contains("aria-label=\"Schließen\"", provider.Markup);
        await provider.InvokeAsync(() => closeButton.Instance.OnClick.InvokeAsync(
            new Microsoft.AspNetCore.Components.Web.MouseEventArgs()));

        provider.WaitForAssertion(() => Assert.Empty(provider.FindAll(".mud-dialog")));
    }

    [Fact]
    public async Task Create_role_dialog_displays_german_fluent_validation_feedback()
    {
        await using var context = new BunitTestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        context.Services.AddFormValidation();
        context.Services.AddSingleton(Mock.Of<IMediator>());
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test manager");
        authorization.SetPolicies(PermissionCatalog.RolesManage);

        var provider = await OpenCreateDialogAsync(context);
        provider.Find("form").Submit();

        Assert.Contains("Geben Sie einen Rollennamen ein.", provider.Markup);
    }

    private static async Task<IRenderedComponent<MudDialogProvider>> OpenCreateDialogAsync(BunitTestContext context)
    {
        var provider = context.Render<MudDialogProvider>();
        var dialogService = context.Services.GetRequiredService<IDialogService>();
        await provider.InvokeAsync(() => dialogService.ShowAsync<CreateRoleDialog>("Rolle erstellen"));
        return provider;
    }

    [Fact]
    public async Task Roles_page_hides_management_actions_without_manage_permission()
    {
        await using var context = new BunitTestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test viewer");
        authorization.SetPolicies(PermissionCatalog.RolesView);
        var role = CreateRole("Dienstleitung");
        var mediator = new Mock<IMediator>();
        mediator.Setup(service => service.SendQueryAsync<OperationResult<RoleListResult>>(
                It.IsAny<IQuery<OperationResult<RoleListResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<RoleListResult>.Success(
                new RoleListResult([RoleDetailsResult.From(role)])));
        context.Services.AddSingleton(mediator.Object);

        var page = context.Render<SanApp.Web.Components.Pages.Roles.Roles>();

        Assert.Contains("Dienstleitung", page.Markup);
        Assert.DoesNotContain("Rolle erstellen", page.Markup);
        Assert.DoesNotContain("Benutzerrollen zuweisen", page.Markup);
        Assert.DoesNotContain("Löschen", page.Markup);
    }

    [Fact]
    public async Task Permissions_page_shows_german_catalog_without_assignment_actions_for_viewer()
    {
        await using var context = new BunitTestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test viewer");
        authorization.SetPolicies(PermissionCatalog.PermissionsView);
        var mediator = new Mock<IMediator>();
        mediator.Setup(service => service.SendQueryAsync<OperationResult<PermissionListResult>>(
                It.IsAny<IQuery<OperationResult<PermissionListResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<PermissionListResult>.Success(
                new PermissionListResult(PermissionCatalog.All)));
        context.Services.AddSingleton(mediator.Object);

        var page = context.Render<Permissions>();

        Assert.Contains("Berechtigungen", page.Markup);
        Assert.Contains("Benutzer ansehen", page.Markup);
        Assert.DoesNotContain("Zuweisen", page.Markup);
        Assert.DoesNotContain("Rollenzuweisung", page.Markup);
    }

    private static Role CreateRole(string name)
    {
        Assert.True(Role.TryCreate(RoleId.New(), name, false, DateTimeOffset.UtcNow, out var role));
        Assert.NotNull(role);
        return role;
    }
}
