using Bunit;
using BunitTestContext = Bunit.BunitContext;
using Cortex.Mediator;
using Cortex.Mediator.Queries;
using Microsoft.Extensions.DependencyInjection;
using Moq;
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
    public void Role_form_displays_german_labels_for_role_creation()
    {
        using var context = new BunitTestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        context.Services.AddFormValidation();
        context.Services.AddSingleton(Mock.Of<IMediator>());
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test manager");
        authorization.SetPolicies(PermissionCatalog.RolesManage);

        var page = context.Render<RoleForm>();

        Assert.Contains("Rolle erstellen", page.Markup);
        Assert.Contains("Rollenname", page.Markup);
        Assert.Contains("Speichern", page.Markup);
        Assert.Contains("Abbrechen", page.Markup);
    }

    [Fact]
    public void Role_form_displays_german_fluent_validation_feedback()
    {
        using var context = new BunitTestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        context.Services.AddFormValidation();
        context.Services.AddSingleton(Mock.Of<IMediator>());
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test manager");
        authorization.SetPolicies(PermissionCatalog.RolesManage);

        var page = context.Render<RoleForm>();
        page.Find("form").Submit();

        Assert.Contains("Geben Sie einen Rollennamen ein.", page.Markup);
    }

    [Fact]
    public void Roles_page_hides_management_actions_without_manage_permission()
    {
        using var context = new BunitTestContext();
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
    public void Permissions_page_shows_german_catalog_without_assignment_actions_for_viewer()
    {
        using var context = new BunitTestContext();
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
