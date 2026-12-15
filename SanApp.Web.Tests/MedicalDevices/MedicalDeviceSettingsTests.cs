using System.Reflection;
using Bunit;
using BunitTestContext = Bunit.BunitContext;
using Cortex.Mediator;
using Cortex.Mediator.Commands;
using Cortex.Mediator.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using MudBlazor.Services;
using SanApp.Application.Common.Results;
using SanApp.Application.MedicalDevices;
using SanApp.Application.Permissions;
using SanApp.Web.Components.Pages.MedicalDevices;
using Xunit;

namespace SanApp.Web.Tests.MedicalDevices;

public sealed class MedicalDeviceSettingsTests
{
    [Fact]
    public async Task Settings_page_loads_and_displays_german_labels_and_values()
    {
        await using var context = CreateContext(CreateMediator());

        var page = context.Render<MedicalDeviceSettings>();

        Assert.Contains("Geräteeinstellungen", page.Markup);
        Assert.Contains("Optionen", page.Markup);
        Assert.Contains("Medizinische Geräte", page.Markup);
        Assert.Contains("Kategorien", page.Markup);
        Assert.Contains("Vorwarnzeit in Monaten", page.Markup);
        Assert.Contains("Standardprüfintervall in Monaten", page.Markup);
        Assert.Equal("2", page.FindAll("input")[0].GetAttribute("value"));
        Assert.Equal("12", page.FindAll("input")[1].GetAttribute("value"));
    }

    [Fact]
    public async Task Saving_sends_both_values_and_displays_confirmed_values()
    {
        var mediator = CreateMediator();
        mediator.Setup(service => service.SendCommandAsync(
                It.IsAny<ICommand<OperationResult<MedicalDeviceWarningSettingsResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<MedicalDeviceWarningSettingsResult>.Success(new(1, 24)));
        await using var context = CreateContext(mediator);
        var page = context.Render<MedicalDeviceSettings>();
        page.FindAll("input")[0].Input("0");
        page.FindAll("input")[1].Input("18");

        await page.Find("form").SubmitAsync();

        mediator.Verify(service => service.SendCommandAsync(
            It.Is<ICommand<OperationResult<MedicalDeviceWarningSettingsResult>>>(command =>
                command is UpdateMedicalDeviceWarningSettingsCommand &&
                ((UpdateMedicalDeviceWarningSettingsCommand)command).WarningMonths == 0 &&
                ((UpdateMedicalDeviceWarningSettingsCommand)command).DefaultInspectionIntervalMonths == 18),
            It.IsAny<CancellationToken>()), Times.Once);
        Assert.Contains("Die Geräteeinstellungen wurden gespeichert.", page.Markup);
        Assert.Equal("1", page.FindAll("input")[0].GetAttribute("value"));
        Assert.Equal("24", page.FindAll("input")[1].GetAttribute("value"));
    }

    [Theory]
    [InlineData("-1", "12", "Die Vorwarnzeit muss eine ganze Zahl ab null sein.")]
    [InlineData("", "12", "Die Vorwarnzeit muss eine ganze Zahl ab null sein.")]
    [InlineData("2", "0", "Das Standardprüfintervall muss mindestens einen Monat betragen.")]
    [InlineData("2", "", "Das Standardprüfintervall muss mindestens einen Monat betragen.")]
    [InlineData("2", "-3", "Das Standardprüfintervall muss mindestens einen Monat betragen.")]
    [InlineData("1.5", "12", "Die Vorwarnzeit muss eine ganze Zahl ab null sein.")]
    [InlineData("999999999999999999", "12", "Die Vorwarnzeit muss eine ganze Zahl ab null sein.")]
    public async Task Invalid_or_empty_values_are_not_sent(string warning, string interval, string expectedError)
    {
        var mediator = CreateMediator();
        await using var context = CreateContext(mediator);
        var page = context.Render<MedicalDeviceSettings>();
        page.FindAll("input")[0].Input(warning);
        page.FindAll("input")[1].Input(interval);

        await page.Find("form").SubmitAsync();

        Assert.Contains(expectedError, page.Markup);
        Assert.Contains("mud-input-error", page.Markup);
        mediator.Verify(service => service.SendCommandAsync(
            It.IsAny<ICommand<OperationResult<MedicalDeviceWarningSettingsResult>>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Pending_load_shows_progress_without_editable_defaults()
    {
        var pending = new TaskCompletionSource<OperationResult<MedicalDeviceWarningSettingsResult>>();
        var mediator = CreateMediator();
        mediator.Setup(service => service.SendQueryAsync<OperationResult<MedicalDeviceWarningSettingsResult>>(
                It.IsAny<IQuery<OperationResult<MedicalDeviceWarningSettingsResult>>>(), It.IsAny<CancellationToken>()))
            .Returns(pending.Task);
        await using var context = CreateContext(mediator);

        var page = context.Render<MedicalDeviceSettings>();

        Assert.Contains("mud-progress-linear", page.Markup);
        Assert.Empty(page.FindAll("form"));
        pending.SetResult(OperationResult<MedicalDeviceWarningSettingsResult>.Success(new(0, 6)));
        page.WaitForAssertion(() => Assert.Equal("0", page.FindAll("input")[0].GetAttribute("value")));
    }

    [Fact]
    public async Task Loading_failure_shows_error_without_editable_defaults()
    {
        var mediator = CreateMediator();
        mediator.Setup(service => service.SendQueryAsync<OperationResult<MedicalDeviceWarningSettingsResult>>(
                It.IsAny<IQuery<OperationResult<MedicalDeviceWarningSettingsResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Failure("Die Einstellungen sind nicht verfügbar."));
        await using var context = CreateContext(mediator);

        var page = context.Render<MedicalDeviceSettings>();

        Assert.Contains("Die Einstellungen sind nicht verfügbar.", page.Markup);
        Assert.Empty(page.FindAll("form"));
    }

    [Fact]
    public async Task Saving_failure_preserves_the_entered_values()
    {
        var mediator = CreateMediator();
        mediator.Setup(service => service.SendCommandAsync(
                It.IsAny<ICommand<OperationResult<MedicalDeviceWarningSettingsResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Failure("Speichern fehlgeschlagen."));
        await using var context = CreateContext(mediator);
        var page = context.Render<MedicalDeviceSettings>();
        page.FindAll("input")[0].Input("3");
        page.FindAll("input")[1].Input("6");

        await page.Find("form").SubmitAsync();

        Assert.Contains("Speichern fehlgeschlagen.", page.Markup);
        Assert.Equal("3", page.FindAll("input")[0].GetAttribute("value"));
        Assert.Equal("6", page.FindAll("input")[1].GetAttribute("value"));
    }

    [Fact]
    public async Task Loading_exception_shows_error_without_editable_defaults()
    {
        var mediator = CreateMediator();
        mediator.Setup(service => service.SendQueryAsync<OperationResult<MedicalDeviceWarningSettingsResult>>(
                It.IsAny<IQuery<OperationResult<MedicalDeviceWarningSettingsResult>>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException());
        await using var context = CreateContext(mediator);

        var page = context.Render<MedicalDeviceSettings>();

        Assert.Contains("Die Geräteeinstellungen konnten nicht geladen werden.", page.Markup);
        Assert.Empty(page.FindAll("form"));
    }

    [Fact]
    public async Task Saving_exception_preserves_values_and_allows_retry()
    {
        var mediator = CreateMediator();
        mediator.SetupSequence(service => service.SendCommandAsync(
                It.IsAny<ICommand<OperationResult<MedicalDeviceWarningSettingsResult>>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException())
            .ReturnsAsync(OperationResult<MedicalDeviceWarningSettingsResult>.Success(new(3, 6)));
        await using var context = CreateContext(mediator);
        var page = context.Render<MedicalDeviceSettings>();
        page.FindAll("input")[0].Input("3");
        page.FindAll("input")[1].Input("6");

        await page.Find("form").SubmitAsync();

        Assert.Contains("Die Geräteeinstellungen konnten nicht gespeichert werden.", page.Markup);
        Assert.Equal("3", page.FindAll("input")[0].GetAttribute("value"));
        Assert.Equal("6", page.FindAll("input")[1].GetAttribute("value"));
        Assert.False(page.Find("button[type=submit]").HasAttribute("disabled"));
        await page.Find("form").SubmitAsync();
        Assert.Contains("Die Geräteeinstellungen wurden gespeichert.", page.Markup);
    }

    [Fact]
    public async Task A_pending_save_disables_inputs_and_does_not_dispatch_twice()
    {
        var pending = new TaskCompletionSource<OperationResult<MedicalDeviceWarningSettingsResult>>();
        var mediator = CreateMediator();
        mediator.Setup(service => service.SendCommandAsync(
                It.IsAny<ICommand<OperationResult<MedicalDeviceWarningSettingsResult>>>(), It.IsAny<CancellationToken>()))
            .Returns(pending.Task);
        await using var context = CreateContext(mediator);
        var page = context.Render<MedicalDeviceSettings>();

        var firstSubmit = page.Find("form").SubmitAsync();
        page.WaitForAssertion(() => Assert.All(page.FindAll("input"), input => Assert.True(input.HasAttribute("disabled"))));
        Assert.True(page.Find("button[type=submit]").HasAttribute("disabled"));
        await page.Find("form").SubmitAsync();
        mediator.Verify(service => service.SendCommandAsync(
            It.IsAny<ICommand<OperationResult<MedicalDeviceWarningSettingsResult>>>(), It.IsAny<CancellationToken>()), Times.Once);
        pending.SetResult(OperationResult<MedicalDeviceWarningSettingsResult>.Success(new(2, 12)));
        await firstSubmit;
        Assert.False(page.Find("button[type=submit]").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Restored_input_and_loaded_state_are_preserved_without_reloading()
    {
        var mediator = CreateMediator();
        await using var context = CreateContext(mediator);

        var page = context.Render<RestoredMedicalDeviceSettings>();

        Assert.Equal("", page.FindAll("input")[0].GetAttribute("value"));
        Assert.Equal("36", page.FindAll("input")[1].GetAttribute("value"));
        mediator.Verify(service => service.SendQueryAsync<OperationResult<MedicalDeviceWarningSettingsResult>>(
            It.IsAny<IQuery<OperationResult<MedicalDeviceWarningSettingsResult>>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void Page_declares_required_policy_route_and_persistent_properties()
    {
        var type = typeof(MedicalDeviceSettings);
        Assert.Equal(PermissionCatalog.MedicalDevicesConfigure, type.GetCustomAttribute<AuthorizeAttribute>()?.Policy);
        Assert.Contains(type.GetCustomAttributes<RouteAttribute>(), route => route.Template == "/settings/medical-devices");
        foreach (var name in new[] { nameof(MedicalDeviceSettings.WarningMonths), nameof(MedicalDeviceSettings.DefaultInspectionIntervalMonths), nameof(MedicalDeviceSettings.SettingsLoaded) })
        {
            Assert.NotNull(type.GetProperty(name)?.GetCustomAttribute<PersistentStateAttribute>());
        }
    }

    private static BunitTestContext CreateContext(Mock<IMediator> mediator)
    {
        var context = new BunitTestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddMudServices();
        context.Services.AddSingleton(mediator.Object);
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("Test manager");
        authorization.SetPolicies(PermissionCatalog.MedicalDevicesConfigure);
        return context;
    }

    private static Mock<IMediator> CreateMediator()
    {
        var mediator = new Mock<IMediator>();
        mediator.Setup(service => service.SendQueryAsync<OperationResult<MedicalDeviceWarningSettingsResult>>(
                It.IsAny<IQuery<OperationResult<MedicalDeviceWarningSettingsResult>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(OperationResult<MedicalDeviceWarningSettingsResult>.Success(new(2, 12)));
        return mediator;
    }

    private static OperationResult<MedicalDeviceWarningSettingsResult> Failure(string message) =>
        OperationResult<MedicalDeviceWarningSettingsResult>.Failure(new ResultError("Settings.Failed", message, ResultErrorType.Unavailable));

    public sealed class RestoredMedicalDeviceSettings : MedicalDeviceSettings
    {
        public RestoredMedicalDeviceSettings()
        {
            WarningMonths = string.Empty;
            DefaultInspectionIntervalMonths = "36";
            SettingsLoaded = true;
        }
    }
}