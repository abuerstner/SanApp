using SanApp.Application.Events;

namespace SanApp.Application.Tests.Events;

public sealed class BerlinTimeTests
{
    private readonly VeranstaltungDatenValidator validator = new();

    [Fact]
    public async Task AcceptsValidBerlinOffsetAndBothAutumnOverlapChoices()
    {
        var ordinary = await ValidateAsync(Data(
            new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.FromHours(1)),
            new DateTimeOffset(2026, 1, 15, 11, 0, 0, TimeSpan.FromHours(1))));
        var summerOverlap = await ValidateAsync(Data(
            new DateTimeOffset(2026, 10, 25, 2, 30, 0, TimeSpan.FromHours(2)),
            new DateTimeOffset(2026, 10, 25, 3, 30, 0, TimeSpan.FromHours(1))));
        var winterOverlap = await ValidateAsync(Data(
            new DateTimeOffset(2026, 10, 25, 2, 30, 0, TimeSpan.FromHours(1)),
            new DateTimeOffset(2026, 10, 25, 3, 30, 0, TimeSpan.FromHours(1))));

        Assert.True(ordinary.IsValid);
        Assert.True(summerOverlap.IsValid);
        Assert.True(winterOverlap.IsValid);
    }

    [Fact]
    public async Task RejectsDaylightSavingGapAndAnOffsetNotValidInBerlin()
    {
        var gap = await ValidateAsync(Data(
            new DateTimeOffset(2026, 3, 29, 2, 30, 0, TimeSpan.FromHours(1)),
            new DateTimeOffset(2026, 3, 29, 4, 0, 0, TimeSpan.FromHours(2))));
        var wrongOffset = await ValidateAsync(Data(
            new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 1, 15, 11, 0, 0, TimeSpan.FromHours(1))));

        Assert.Contains(gap.Errors, error => error.PropertyName == nameof(VeranstaltungDaten.Startzeitpunkt));
        Assert.Contains(wrongOffset.Errors, error => error.PropertyName == nameof(VeranstaltungDaten.Startzeitpunkt));
    }

    [Fact]
    public async Task ComparesInstantsRatherThanLocalClockValues()
    {
        var result = await ValidateAsync(Data(
            new DateTimeOffset(2026, 10, 25, 2, 45, 0, TimeSpan.FromHours(1)),
            new DateTimeOffset(2026, 10, 25, 2, 30, 0, TimeSpan.FromHours(2))));

        Assert.Contains(result.Errors, error => error.ErrorMessage == "Das Ende muss nach dem Start liegen.");
    }

    [Fact]
    public async Task RejectsMissingRequiredFieldsAndDefaultTimes()
    {
        var result = await ValidateAsync(new VeranstaltungDaten("  ", default, default, "Ort", "Auftraggeber"));

        Assert.Contains(result.Errors, error => error.PropertyName == nameof(VeranstaltungDaten.Name));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(VeranstaltungDaten.Startzeitpunkt));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(VeranstaltungDaten.Endzeitpunkt));
    }

    private Task<FluentValidation.Results.ValidationResult> ValidateAsync(VeranstaltungDaten data) =>
        validator.ValidateAsync(data, TestContext.Current.CancellationToken);

    private static VeranstaltungDaten Data(DateTimeOffset start, DateTimeOffset end) =>
        new("Konzert", start, end, "Berlin", "Organisation");
}
