using FluentValidation;
using Moq;
using SanApp.Application.Events;
using SanApp.Application.Operations;
using SanApp.Domain.Events;

namespace SanApp.Application.Tests.Events;

public sealed class VeranstaltungWriteTests
{
    [Fact]
    public async Task UpdateValidatesAndPersistsWithTheExpectedVersion()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var id = Guid.NewGuid();
        var data = ValidData();
        const string version = "version-1";
        var expected = Response(id, data, "version-2");
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        repository.Setup(events => events.UpdateAsync(id, data, version, cancellationToken)).ReturnsAsync(expected);

        var handler = new UpdateVeranstaltungHandler(repository.Object, new VeranstaltungDatenValidator());
        var result = await handler.Handle(new UpdateVeranstaltungCommand(id, data, version), cancellationToken);

        Assert.Equal(expected, result);
        repository.VerifyAll();
    }

    [Fact]
    public async Task UpdateRejectsInvalidDataBeforeCallingRepository()
    {
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        var invalidData = ValidData() with { Name = " " };
        var handler = new UpdateVeranstaltungHandler(repository.Object, new VeranstaltungDatenValidator());

        var exception = await Assert.ThrowsAsync<ValidationException>(() => handler.Handle(
            new UpdateVeranstaltungCommand(Guid.NewGuid(), invalidData, "version-1"),
            TestContext.Current.CancellationToken));

        Assert.Contains(exception.Errors, failure => failure.PropertyName == nameof(VeranstaltungDaten.Name));
        repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UpdateReturnsNotFoundWithoutInventingARepresentation()
    {
        var id = Guid.NewGuid();
        var data = ValidData();
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        repository.Setup(events => events.UpdateAsync(id, data, "version-1", It.IsAny<CancellationToken>()))
            .ReturnsAsync((VeranstaltungResponse?)null);

        var handler = new UpdateVeranstaltungHandler(repository.Object, new VeranstaltungDatenValidator());
        var result = await handler.Handle(
            new UpdateVeranstaltungCommand(id, data, "version-1"),
            TestContext.Current.CancellationToken);

        Assert.Null(result);
        repository.VerifyAll();
    }

    [Fact]
    public async Task UpdatePropagatesPersistenceFailuresAndStaleVersionConflicts()
    {
        var id = Guid.NewGuid();
        var data = ValidData();
        var persistenceFailure = new InvalidOperationException("storage unavailable");
        var staleVersion = new VeranstaltungRegelException(
            VeranstaltungFehlercode.VeralteteVersion,
            "Die Veranstaltung wurde zwischenzeitlich geändert.");
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        repository.Setup(events => events.UpdateAsync(id, data, "version-1", It.IsAny<CancellationToken>()))
            .ThrowsAsync(persistenceFailure);
        repository.Setup(events => events.UpdateAsync(id, data, "stale", It.IsAny<CancellationToken>()))
            .ThrowsAsync(staleVersion);
        var handler = new UpdateVeranstaltungHandler(repository.Object, new VeranstaltungDatenValidator());

        var actualPersistenceFailure = await Assert.ThrowsAsync<InvalidOperationException>(() => handler.Handle(
            new UpdateVeranstaltungCommand(id, data, "version-1"), TestContext.Current.CancellationToken));
        var actualStaleVersion = await Assert.ThrowsAsync<VeranstaltungRegelException>(() => handler.Handle(
            new UpdateVeranstaltungCommand(id, data, "stale"), TestContext.Current.CancellationToken));

        Assert.Same(persistenceFailure, actualPersistenceFailure);
        Assert.Same(staleVersion, actualStaleVersion);
        repository.VerifyAll();
    }

    [Fact]
    public async Task DeleteReturnsRepositoryOutcomeAndPropagatesVersionConflicts()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var id = Guid.NewGuid();
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        repository.SetupSequence(events => events.DeleteAsync(id, "version-1", cancellationToken))
            .ReturnsAsync(true)
            .ReturnsAsync(false);
        var handler = new DeleteVeranstaltungHandler(repository.Object);

        Assert.True(await handler.Handle(new DeleteVeranstaltungCommand(id, "version-1"), cancellationToken));
        Assert.False(await handler.Handle(new DeleteVeranstaltungCommand(id, "version-1"), cancellationToken));
        repository.VerifyAll();

        var conflict = new VeranstaltungRegelException(
            VeranstaltungFehlercode.VeralteteVersion,
            "Die Veranstaltung wurde zwischenzeitlich geändert.");
        repository.Setup(events => events.DeleteAsync(id, "stale", cancellationToken)).ThrowsAsync(conflict);
        var actual = await Assert.ThrowsAsync<VeranstaltungRegelException>(() => handler.Handle(
            new DeleteVeranstaltungCommand(id, "stale"), cancellationToken));
        Assert.Same(conflict, actual);
        repository.VerifyAll();
    }

    [Fact]
    public async Task RepositoryFailureAfterReservationDoesNotGetReportedAsRejectionOrRetried()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var operationId = Guid.NewGuid();
        var data = ValidData();
        var failure = new InvalidOperationException("storage unavailable");
        var operations = new Mock<ICreationOperationStore>(MockBehavior.Strict);
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        operations.Setup(store => store.ReserveAsync(
                CreationOperationTypes.Event,
                operationId,
                cancellationToken,
                "request-fingerprint"))
            .ReturnsAsync(new CreationOperationReservation(
                true,
                new CreationOperationStatus(CreationOperationTypes.Event, operationId, CreationOperationState.InProgress)));
        repository.Setup(events => events.CreateAsync(operationId, data, cancellationToken)).ThrowsAsync(failure);

        var handler = new CreateVeranstaltungHandler(repository.Object, operations.Object, new VeranstaltungDatenValidator());
        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => handler.Handle(
            new CreateVeranstaltungCommand(operationId, "request-fingerprint", "In Planung", data), cancellationToken));

        Assert.Same(failure, actual);
        operations.VerifyAll();
        operations.Verify(store => store.RejectAsync(
            It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        repository.VerifyAll();
    }

    [Theory]
    [InlineData(CreationOperationState.Rejected, "INVALID_REQUEST")]
    [InlineData(CreationOperationState.Succeeded, null)]
    [InlineData(CreationOperationState.Deleted, null)]
    public async Task CreationStatusQueryReturnsOnlyRecordedTerminalEvidence(
        CreationOperationState state,
        string? errorCode)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var operationId = Guid.NewGuid();
        var resourceId = state == CreationOperationState.Succeeded ? Guid.NewGuid().ToString("D") : null;
        var stored = new CreationOperationStatus(CreationOperationTypes.Event, operationId, state, resourceId, errorCode);
        var operations = new Mock<ICreationOperationStore>(MockBehavior.Strict);
        operations.Setup(store => store.GetAsync(CreationOperationTypes.Event, operationId, cancellationToken)).ReturnsAsync(stored);

        var handler = new GetVeranstaltungsCreationStatusHandler(operations.Object);
        var status = await handler.Handle(new GetVeranstaltungsCreationStatusQuery(operationId), cancellationToken);

        Assert.Equal(operationId, status.OperationId);
        Assert.Equal(state, status.State);
        Assert.Equal(resourceId, status.ResourceId);
        Assert.Equal(errorCode, status.ErrorCode);
        Assert.True(status.WasExisting);
        operations.VerifyAll();
    }

    [Fact]
    public async Task RejectedReplayDoesNotReexecuteAndInputMismatchIsNotHidden()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var operationId = Guid.NewGuid();
        var operations = new Mock<ICreationOperationStore>(MockBehavior.Strict);
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        operations.Setup(store => store.ReserveAsync(
                CreationOperationTypes.Event,
                operationId,
                cancellationToken,
                "same-invalid-input"))
            .ReturnsAsync(new CreationOperationReservation(
                false,
                new CreationOperationStatus(CreationOperationTypes.Event, operationId, CreationOperationState.Rejected, ErrorCode: "INVALID_REQUEST")));
        var handler = new CreateVeranstaltungHandler(repository.Object, operations.Object, new VeranstaltungDatenValidator());

        var replay = await handler.Handle(
            new CreateVeranstaltungCommand(operationId, "same-invalid-input", "In Planung", ValidData()), cancellationToken);

        Assert.Equal(CreationOperationState.Rejected, replay.State);
        Assert.True(replay.WasExisting);
        var conflict = new CreationOperationConflictException();
        operations.Setup(store => store.ReserveAsync(
                CreationOperationTypes.Event,
                operationId,
                cancellationToken,
                "different-input"))
            .ThrowsAsync(conflict);
        var actual = await Assert.ThrowsAsync<CreationOperationConflictException>(() => handler.Handle(
            new CreateVeranstaltungCommand(operationId, "different-input", "In Planung", ValidData()), cancellationToken));

        Assert.Same(conflict, actual);
        repository.VerifyNoOtherCalls();
        operations.VerifyAll();
    }

    [Fact]
    public async Task InProgressReplayReturnsUnknownWithoutCreatingAndRejectsChangedInput()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var operationId = Guid.NewGuid();
        var operations = new Mock<ICreationOperationStore>(MockBehavior.Strict);
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        operations.Setup(store => store.ReserveAsync(
                CreationOperationTypes.Event,
                operationId,
                cancellationToken,
                "same-input"))
            .ReturnsAsync(new CreationOperationReservation(
                false,
                new CreationOperationStatus(CreationOperationTypes.Event, operationId, CreationOperationState.InProgress)));
        operations.Setup(store => store.ReserveAsync(
                CreationOperationTypes.Event,
                operationId,
                cancellationToken,
                "changed-input"))
            .ThrowsAsync(new CreationOperationConflictException());
        var handler = new CreateVeranstaltungHandler(repository.Object, operations.Object, new VeranstaltungDatenValidator());

        var replay = await handler.Handle(
            new CreateVeranstaltungCommand(operationId, "same-input", "In Planung", ValidData()), cancellationToken);
        var conflict = await Assert.ThrowsAsync<CreationOperationConflictException>(() => handler.Handle(
            new CreateVeranstaltungCommand(operationId, "changed-input", "In Planung", ValidData()), cancellationToken));

        Assert.Equal(CreationOperationState.Unknown, replay.State);
        Assert.True(replay.WasExisting);
        Assert.IsType<CreationOperationConflictException>(conflict);
        operations.VerifyAll();
        repository.VerifyNoOtherCalls();
    }

    private static VeranstaltungDaten ValidData() => new(
        "Konzert",
        new DateTimeOffset(2026, 6, 1, 10, 0, 0, TimeSpan.FromHours(2)),
        new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.FromHours(2)),
        "Berlin",
        "Organisation");

    private static VeranstaltungResponse Response(Guid id, VeranstaltungDaten data, string version) => new(
        id,
        data.Name,
        data.Startzeitpunkt,
        data.Endzeitpunkt,
        data.Ort,
        data.Auftraggeber,
        "Geplant",
        version);
}
