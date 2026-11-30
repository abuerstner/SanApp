using FluentValidation;
using Moq;
using SanApp.Application.Events;
using SanApp.Application.Operations;
using SanApp.Domain.Events;

namespace SanApp.Application.Tests.Events;

public sealed class VeranstaltungApplicationTests
{
    [Fact]
    public async Task ReservesNewOperationBeforeValidatingAndCreatingEvent()
    {
        var operationId = Guid.NewGuid();
        var data = ValidData();
        var expected = new VeranstaltungResponse(Guid.NewGuid(), data.Name, data.Startzeitpunkt, data.Endzeitpunkt, data.Ort, data.Auftraggeber, "In Planung", "v1");
        var operations = new Mock<ICreationOperationStore>(MockBehavior.Strict);
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        operations.Setup(store => store.ReserveAsync(
                CreationOperationTypes.Event,
                operationId,
                It.IsAny<CancellationToken>(),
                "canonical-input-hash"))
            .ReturnsAsync(new CreationOperationReservation(
                true,
                new CreationOperationStatus(CreationOperationTypes.Event, operationId, CreationOperationState.InProgress)));
        repository.Setup(events => events.CreateAsync(operationId, data, It.IsAny<CancellationToken>())).ReturnsAsync(expected);

        var handler = new CreateVeranstaltungHandler(repository.Object, operations.Object, new VeranstaltungDatenValidator());
        var result = await handler.Handle(
            new CreateVeranstaltungCommand(operationId, "canonical-input-hash", "In Planung", data),
            TestContext.Current.CancellationToken);

        Assert.Equal(CreationOperationState.Succeeded, result.State);
        Assert.Equal(expected.Id.ToString("D"), result.ResourceId);
        operations.VerifyAll();
        repository.VerifyAll();
    }

    [Fact]
    public async Task RepeatedOperationReturnsExistingStatusWithoutReexecutingCreation()
    {
        var operationId = Guid.NewGuid();
        var operations = new Mock<ICreationOperationStore>(MockBehavior.Strict);
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        operations.Setup(store => store.ReserveAsync(
                CreationOperationTypes.Event,
                operationId,
                It.IsAny<CancellationToken>(),
                "same-input"))
            .ReturnsAsync(new CreationOperationReservation(
                false,
                new CreationOperationStatus(CreationOperationTypes.Event, operationId, CreationOperationState.Succeeded, "event-id")));

        var handler = new CreateVeranstaltungHandler(repository.Object, operations.Object, new VeranstaltungDatenValidator());
        var result = await handler.Handle(
            new CreateVeranstaltungCommand(operationId, "same-input", "In Planung", ValidData()),
            TestContext.Current.CancellationToken);

        Assert.True(result.WasExisting);
        Assert.Equal(CreationOperationState.Succeeded, result.State);
        Assert.Equal("event-id", result.ResourceId);
        operations.VerifyAll();
        repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task InvalidNewOperationIsRecordedAsRejectedBeforeValidationErrorEscapes()
    {
        var operationId = Guid.NewGuid();
        var operations = new Mock<ICreationOperationStore>(MockBehavior.Strict);
        var repository = new Mock<IVeranstaltungRepository>(MockBehavior.Strict);
        operations.Setup(store => store.ReserveAsync(
                CreationOperationTypes.Event,
                operationId,
                It.IsAny<CancellationToken>(),
                "invalid-input"))
            .ReturnsAsync(new CreationOperationReservation(
                true,
                new CreationOperationStatus(CreationOperationTypes.Event, operationId, CreationOperationState.InProgress)));
        operations.Setup(store => store.RejectAsync(
            CreationOperationTypes.Event,
            operationId,
            "INVALID_REQUEST",
            It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var handler = new CreateVeranstaltungHandler(repository.Object, operations.Object, new VeranstaltungDatenValidator());
        await Assert.ThrowsAsync<ValidationException>(() => handler.Handle(
            new CreateVeranstaltungCommand(operationId, "invalid-input", "Geplant", ValidData()),
            TestContext.Current.CancellationToken));

        operations.VerifyAll();
        repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UnknownStatusNeverClaimsAnUnprovenReservationIsRunning()
    {
        var operationId = Guid.NewGuid();
        var operations = new Mock<ICreationOperationStore>(MockBehavior.Strict);
        operations.Setup(store => store.GetAsync(CreationOperationTypes.Event, operationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CreationOperationStatus(CreationOperationTypes.Event, operationId, CreationOperationState.InProgress));

        var handler = new GetVeranstaltungsCreationStatusHandler(operations.Object);
        var status = await handler.Handle(new GetVeranstaltungsCreationStatusQuery(operationId), TestContext.Current.CancellationToken);

        Assert.Equal(CreationOperationState.Unknown, status.State);
        operations.VerifyAll();
    }

    private static VeranstaltungDaten ValidData() => new(
        "Konzert",
        new DateTimeOffset(2026, 6, 1, 10, 0, 0, TimeSpan.FromHours(2)),
        new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.FromHours(2)),
        "Berlin",
        "Organisation");
}
