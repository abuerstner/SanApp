using Moq;
using SanApp.Application.Events;
using SanApp.Application.Users;
using SanApp.Domain.Events;

namespace SanApp.Application.Tests.Events;

public sealed class VeranstaltungStatusAndQueryTests
{
    [Fact]
    public async Task ListQueryPassesUnionOfCurrentRolesToRepository()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        IReadOnlyCollection<string> roles = [ApplicationRoles.Helfer, ApplicationRoles.Einsatzleitung];
        IReadOnlyList<VeranstaltungResponse> expected =
        [
            new VeranstaltungResponse(
                Guid.NewGuid(),
                "Konzert",
                new DateTimeOffset(2026, 6, 1, 10, 0, 0, TimeSpan.FromHours(2)),
                new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.FromHours(2)),
                "Berlin",
                "Organisation",
                "Geplant",
                "version-1")
        ];
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        repository.Setup(events => events.ListAsync(roles, cancellationToken)).ReturnsAsync(expected);

        var handler = new GetVeranstaltungenHandler(repository.Object);
        var result = await handler.Handle(new GetVeranstaltungenQuery(roles), cancellationToken);

        Assert.Same(expected, result);
        repository.VerifyAll();
    }

    [Fact]
    public async Task SingleQueryPassesUnionOfCurrentRolesAndReturnsFilteredNotFound()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var eventId = Guid.NewGuid();
        IReadOnlyCollection<string> roles = [ApplicationRoles.Helfer, ApplicationRoles.Administrator];
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        repository.Setup(events => events.GetAsync(eventId, roles, cancellationToken)).ReturnsAsync((VeranstaltungResponse?)null);

        var handler = new GetVeranstaltungHandler(repository.Object);
        var result = await handler.Handle(new GetVeranstaltungQuery(eventId, roles), cancellationToken);

        Assert.Null(result);
        repository.VerifyAll();
    }

    [Fact]
    public async Task SingleQueryReturnsVisibleRepresentation()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var eventId = Guid.NewGuid();
        IReadOnlyCollection<string> roles = [ApplicationRoles.Sandienstverantwortlicher];
        var expected = new VeranstaltungResponse(
            eventId,
            "Konzert",
            new DateTimeOffset(2026, 6, 1, 10, 0, 0, TimeSpan.FromHours(2)),
            new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.FromHours(2)),
            "Berlin",
            "Organisation",
            "In Planung",
            "version-1");
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        repository.Setup(events => events.GetAsync(eventId, roles, cancellationToken)).ReturnsAsync(expected);

        var handler = new GetVeranstaltungHandler(repository.Object);
        var result = await handler.Handle(new GetVeranstaltungQuery(eventId, roles), cancellationToken);

        Assert.Equal(expected, result);
        repository.VerifyAll();
    }

    [Fact]
    public async Task StatusCommandPassesExpectedVersionAndReturnsUpdatedRepresentation()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var eventId = Guid.NewGuid();
        const string version = "version-1";
        var updated = new VeranstaltungResponse(
            eventId,
            "Konzert",
            new DateTimeOffset(2026, 6, 1, 10, 0, 0, TimeSpan.FromHours(2)),
            new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.FromHours(2)),
            "Berlin",
            "Organisation",
            "Geplant",
            "version-2");
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        repository.Setup(events => events.ChangeStatusAsync(eventId, VeranstaltungStatus.Geplant, version, cancellationToken))
            .ReturnsAsync(updated);

        var handler = new ChangeVeranstaltungStatusHandler(repository.Object);
        var result = await handler.Handle(
            new ChangeVeranstaltungStatusCommand(eventId, VeranstaltungStatus.Geplant, version),
            cancellationToken);

        Assert.Equal(updated, result);
        repository.VerifyAll();
    }

    [Fact]
    public async Task StatusCommandPropagatesStaleVersionConflictWithoutReturningSuccess()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var eventId = Guid.NewGuid();
        const string staleVersion = "stale-version";
        var conflict = new VeranstaltungRegelException(
            VeranstaltungFehlercode.VeralteteVersion,
            "Die Veranstaltung wurde zwischenzeitlich geändert.");
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        repository.Setup(events => events.ChangeStatusAsync(eventId, VeranstaltungStatus.Geplant, staleVersion, cancellationToken))
            .ThrowsAsync(conflict);

        var handler = new ChangeVeranstaltungStatusHandler(repository.Object);
        var actual = await Assert.ThrowsAsync<VeranstaltungRegelException>(() => handler.Handle(
            new ChangeVeranstaltungStatusCommand(eventId, VeranstaltungStatus.Geplant, staleVersion),
            cancellationToken));

        Assert.Same(conflict, actual);
        Assert.Equal(VeranstaltungFehlercode.VeralteteVersion, actual.Code);
        repository.VerifyAll();
    }

    [Fact]
    public async Task ListQueryDoesNotHideRepositoryFailures()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        IReadOnlyCollection<string> roles = [ApplicationRoles.Sandienstverantwortlicher];
        var failure = new InvalidOperationException("storage unavailable");
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        repository.Setup(events => events.ListAsync(roles, cancellationToken)).ThrowsAsync(failure);

        var handler = new GetVeranstaltungenHandler(repository.Object);
        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => handler.Handle(
            new GetVeranstaltungenQuery(roles),
            cancellationToken));

        Assert.Same(failure, actual);
        repository.VerifyAll();
    }
}
