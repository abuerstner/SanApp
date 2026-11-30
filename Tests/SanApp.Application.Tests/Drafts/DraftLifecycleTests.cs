using Moq;
using SanApp.Application.Drafts;
using SanApp.Application.Users;

namespace SanApp.Application.Tests.Drafts;

public sealed class DraftLifecycleTests
{
    [Fact]
    public async Task CreateAndGetHandlersPreserveStoreResultsAndCancellation()
    {
        var store = new Mock<IDraftStore>(MockBehavior.Strict);
        var cancellationToken = TestContext.Current.CancellationToken;
        var draft = CreateSnapshot();
        var created = new CreatedDraft(draft, "delete-capability");
        store.Setup(drafts => drafts.CreateAsync(DraftFormTypes.EventCreate, null, cancellationToken))
            .ReturnsAsync(created);
        store.Setup(drafts => drafts.GetAsync(draft.Id, cancellationToken)).ReturnsAsync(draft);

        var createdResult = await new CreateDraftHandler(store.Object).Handle(
            new CreateDraftCommand(DraftFormTypes.EventCreate, null), cancellationToken);
        var retrievedResult = await new GetDraftHandler(store.Object).Handle(
            new GetDraftQuery(draft.Id), cancellationToken);

        Assert.Equal(created, createdResult);
        Assert.Equal(draft, retrievedResult);
        store.VerifyAll();
    }

    [Fact]
    public async Task UpdateDeleteAndAcknowledgementHandlersPreserveVersionedOutcomes()
    {
        var store = new Mock<IDraftStore>(MockBehavior.Strict);
        var cancellationToken = TestContext.Current.CancellationToken;
        var draft = CreateSnapshot();
        const string version = "confirmed-version";
        var fields = new DraftFields("Training", "Berlin", null, null, null, null, null);
        var updated = draft with { Version = "next-version", Fields = fields };
        var operationId = Guid.NewGuid();
        store.Setup(drafts => drafts.UpdateAsync(draft.Id, version, fields, cancellationToken)).ReturnsAsync(updated);
        store.Setup(drafts => drafts.DeleteAsync(draft.Id, cancellationToken)).ReturnsAsync(true);
        store.Setup(drafts => drafts.AcknowledgeAsync(draft.Id, version, operationId, cancellationToken))
            .ReturnsAsync(new DraftAcknowledgement(true, false));

        var updateResult = await new UpdateDraftHandler(store.Object).Handle(
            new UpdateDraftCommand(draft.Id, version, fields), cancellationToken);
        var deleteResult = await new DeleteDraftHandler(store.Object).Handle(
            new DeleteDraftCommand(draft.Id), cancellationToken);
        var acknowledgement = await new AcknowledgeDraftHandler(store.Object).Handle(
            new AcknowledgeDraftCommand(draft.Id, version, operationId), cancellationToken);

        Assert.Equal(updated, updateResult);
        Assert.True(deleteResult);
        Assert.Equal(new DraftAcknowledgement(true, false), acknowledgement);
        store.VerifyAll();
    }

    [Fact]
    public async Task AcknowledgementHandlerPreservesUnprocessedAndDeletedResults()
    {
        var store = new Mock<IDraftStore>(MockBehavior.Strict);
        var cancellationToken = TestContext.Current.CancellationToken;
        var draftId = Guid.NewGuid();
        var operationId = Guid.NewGuid();
        const string version = "confirmed-version";
        store.SetupSequence(drafts => drafts.AcknowledgeAsync(draftId, version, operationId, cancellationToken))
            .ReturnsAsync(new DraftAcknowledgement(false, false))
            .ReturnsAsync(new DraftAcknowledgement(true, true));

        var handler = new AcknowledgeDraftHandler(store.Object);
        var command = new AcknowledgeDraftCommand(draftId, version, operationId);
        var unprocessed = await handler.Handle(command, cancellationToken);
        var deleted = await handler.Handle(command, cancellationToken);

        Assert.Equal(new DraftAcknowledgement(false, false), unprocessed);
        Assert.Equal(new DraftAcknowledgement(true, true), deleted);
        store.VerifyAll();
    }

    [Fact]
    public async Task ValidatorsAcceptAllowListedDraftFieldsAndRejectInvalidRolesAndCredentialsFields()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var create = await new CreateDraftCommandValidator().ValidateAsync(
            new CreateDraftCommand(DraftFormTypes.EventEdit, "event-1"), cancellationToken);
        var update = await new UpdateDraftCommandValidator().ValidateAsync(
            new UpdateDraftCommand(Guid.NewGuid(), "version", new DraftFields(
                "Training", "Berlin", "Customer", "2026-03-01T10:00", "+01:00", "2026-03-01T11:00", "+01:00",
                "user@example.test", [ApplicationRoles.Helfer])), cancellationToken);
        var duplicateRoles = await new UpdateDraftCommandValidator().ValidateAsync(
            new UpdateDraftCommand(Guid.NewGuid(), "version", new DraftFields(
                null, null, null, null, null, null, null, null, [ApplicationRoles.Helfer, ApplicationRoles.Helfer])), cancellationToken);
        var unknownRole = await new UpdateDraftCommandValidator().ValidateAsync(
            new UpdateDraftCommand(Guid.NewGuid(), "version", new DraftFields(
                null, null, null, null, null, null, null, null, ["Unknown"])), cancellationToken);
        var oversizedEmail = await new UpdateDraftCommandValidator().ValidateAsync(
            new UpdateDraftCommand(Guid.NewGuid(), "version", new DraftFields(
                null, null, null, null, null, null, null, new string('a', 255), null)), cancellationToken);

        Assert.True(create.IsValid);
        Assert.True(update.IsValid);
        Assert.Empty(update.Errors);
        Assert.Contains(duplicateRoles.Errors, error => error.PropertyName == "Fields.Roles");
        Assert.Contains(unknownRole.Errors, error => error.PropertyName == "Fields.Roles[0]");
        Assert.Contains(oversizedEmail.Errors, error => error.PropertyName == "Fields.Email");
        Assert.DoesNotContain(typeof(DraftFields).GetProperties(), property =>
            property.Name.Contains("Password", StringComparison.OrdinalIgnoreCase)
            || property.Name.Contains("Credential", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task StoreConflictsAndFailuresAreNotConvertedToSuccessfulResults()
    {
        var store = new Mock<IDraftStore>(MockBehavior.Strict);
        var cancellationToken = TestContext.Current.CancellationToken;
        var draftId = Guid.NewGuid();
        var conflict = new DraftConflictException("STALE_DRAFT_VERSION");
        var failure = new InvalidOperationException("store unavailable");
        store.Setup(drafts => drafts.UpdateAsync(
                draftId,
                "stale-version",
                It.IsAny<DraftFields>(),
                cancellationToken))
            .ThrowsAsync(conflict);
        store.Setup(drafts => drafts.GetAsync(draftId, cancellationToken)).ThrowsAsync(failure);

        var observedConflict = await Assert.ThrowsAsync<DraftConflictException>(() => new UpdateDraftHandler(store.Object)
            .Handle(new UpdateDraftCommand(draftId, "stale-version", new DraftFields(null, null, null, null, null, null, null)), cancellationToken));
        var observedFailure = await Assert.ThrowsAsync<InvalidOperationException>(() => new GetDraftHandler(store.Object)
            .Handle(new GetDraftQuery(draftId), cancellationToken));

        Assert.Same(conflict, observedConflict);
        Assert.Equal("STALE_DRAFT_VERSION", observedConflict.Code);
        Assert.Same(failure, observedFailure);
        store.VerifyAll();
    }

    private static DraftSnapshot CreateSnapshot() => new(
        Guid.NewGuid(),
        DraftFormTypes.EventCreate,
        null,
        "version",
        DateTimeOffset.UtcNow,
        DateTimeOffset.UtcNow.AddHours(1),
        new DraftFields(null, null, null, null, null, null, null));
}
