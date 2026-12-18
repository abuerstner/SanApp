using System.Reflection;
using Bunit;
using BunitTestContext = Bunit.BunitContext;
using Cortex.Mediator;
using Cortex.Mediator.Commands;
using Microsoft.AspNetCore.Components.Forms;
using Cortex.Mediator.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using MudBlazor;
using MudBlazor.Services;
using SanApp.Application.Common.Results;
using SanApp.Application.MedicalDevices;
using SanApp.Application.Permissions;
using SanApp.Web.Components.Pages.MedicalDevices;
using Xunit;

namespace SanApp.Web.Tests.MedicalDevices;

public sealed class MedicalDeviceCategoriesTests
{
    private static readonly Guid CategoryId = Guid.Parse("e8b3d89e-8b16-470e-a85d-3d953e6b3f1f");

    [Fact]
    public async Task Category_page_lists_categories_and_creates_a_new_entry()
    {
        var mediator = CreateMediator();
        await using var context = CreateContext(mediator);
        var page = context.Render<MedicalDeviceCategories>();

        Assert.Contains("Gerätekategorien", page.Markup);
        Assert.Contains("Optionen", page.Markup);
        Assert.Contains("Medizinische Geräte", page.Markup);
        Assert.Contains("Prüfintervalle", page.Markup);
        Assert.Contains("Defibrillator", page.Markup);
        page.Instance.Form!.Name = "Pulsoximeter";
        await page.FindAll("button").Single(button => button.TextContent.Trim() == "Speichern").ClickAsync();

        mediator.Verify(service => service.SendCommandAsync(
            It.Is<ICommand<OperationResult<MedicalDeviceCategoryResult>>>(command =>
                command.GetType() == typeof(CreateMedicalDeviceCategoryCommand)
                && ((CreateMedicalDeviceCategoryCommand)command).Name == "Pulsoximeter"),
            It.IsAny<CancellationToken>()), Times.Once);
        Assert.Contains("Kategorie wurde angelegt", page.Markup);
    }

    [Fact]
    public async Task Category_edit_requires_a_default_image_upload_before_saving()
    {
        var mediator = CreateMediator();
        await using var context = CreateContext(mediator);
        var page = context.Render<MedicalDeviceCategories>();

        await page.FindAll("button").Single(button => button.TextContent.Trim() == "Bearbeiten").ClickAsync();
        await page.FindAll("button").Single(button => button.TextContent.Trim() == "Speichern").ClickAsync();

        Assert.Contains("Defaultbild", page.Markup);
        mediator.Verify(service => service.SendCommandAsync(
            It.Is<ICommand<OperationResult<MedicalDeviceCategoryResult>>>(command =>
                command.GetType() == typeof(UpdateMedicalDeviceCategoryCommand)),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Category_edit_upload_passes_the_default_image_to_the_update_command()
    {
        var mediator = CreateMediator();
        await using var context = CreateContext(mediator);
        var page = context.Render<MedicalDeviceCategories>();

        await page.FindAll("button").Single(button => button.TextContent.Trim() == "Bearbeiten").ClickAsync();
        var imageData = new byte[] { 0xff, 0xd8, 0xff };
        var file = new Mock<IBrowserFile>();
        file.SetupGet(browserFile => browserFile.Size).Returns(imageData.Length);
        file.SetupGet(browserFile => browserFile.ContentType).Returns("image/jpeg");
        file.Setup(browserFile => browserFile.OpenReadStream(It.IsAny<long>(), It.IsAny<CancellationToken>()))
            .Returns(() => new MemoryStream(imageData));
        var inputFile = page.FindComponent<InputFile>();
        await inputFile.InvokeAsync(() => inputFile.Instance.OnChange.InvokeAsync(
            new InputFileChangeEventArgs([file.Object])));
        await page.FindAll("button").Single(button => button.TextContent.Trim() == "Speichern").ClickAsync();

        mediator.Verify(service => service.SendCommandAsync(
            It.Is<ICommand<OperationResult<MedicalDeviceCategoryResult>>>(command =>
                command.GetType() == typeof(UpdateMedicalDeviceCategoryCommand)
                && ((UpdateMedicalDeviceCategoryCommand)command).ImageContentType == "image/jpeg"
                && ((UpdateMedicalDeviceCategoryCommand)command).ImageData!.SequenceEqual(imageData)),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Category_can_be_deactivated_without_deleting_it()
    {
        var mediator = CreateMediator();
        await using var context = CreateContext(mediator);
        var page = context.Render<MedicalDeviceCategories>();

        await page.FindAll("button").Single(button => button.TextContent.Trim() == "Deaktivieren").ClickAsync();

        mediator.Verify(service => service.SendCommandAsync(
            It.Is<ICommand<OperationResult<MedicalDeviceCategoryResult>>>(command =>
                command.GetType() == typeof(SetMedicalDeviceCategoryActiveCommand)
                && ((SetMedicalDeviceCategoryActiveCommand)command).Id == CategoryId
                && !((SetMedicalDeviceCategoryActiveCommand)command).IsActive),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Category_page_requires_configuration_permission_and_persists_the_edit_form()
    {
        var type = typeof(MedicalDeviceCategories);
        Assert.Equal(PermissionCatalog.MedicalDevicesConfigure, type.GetCustomAttribute<AuthorizeAttribute>()?.Policy);
        Assert.Contains(type.GetCustomAttributes<RouteAttribute>(), route => route.Template == "/settings/medical-devices/categories");
        Assert.NotNull(type.GetProperty(nameof(MedicalDeviceCategories.Form))!.GetCustomAttribute<PersistentStateAttribute>());
    }

    private static BunitTestContext CreateContext(Mock<IMediator> mediator)
    {
        var context = new BunitTestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        context.Services.AddSingleton(mediator.Object);
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Testbenutzer");
        authorization.SetPolicies(PermissionCatalog.MedicalDevicesConfigure);
        return context;
    }

    private static Mock<IMediator> CreateMediator()
    {
        var mediator = new Mock<IMediator>();
        var categories = new MedicalDeviceCategoriesResult([new MedicalDeviceCategoryResult(CategoryId, "Defibrillator", true)]);
        mediator.Setup(service => service.SendQueryAsync<OperationResult<MedicalDeviceCategoriesResult>>(
                It.IsAny<IQuery<OperationResult<MedicalDeviceCategoriesResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<MedicalDeviceCategoriesResult>.Success(categories));
        mediator.Setup(service => service.SendCommandAsync(
                It.IsAny<ICommand<OperationResult<MedicalDeviceCategoryResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<MedicalDeviceCategoryResult>.Success(
                new MedicalDeviceCategoryResult(CategoryId, "Defibrillator", true)));
        return mediator;
    }
}