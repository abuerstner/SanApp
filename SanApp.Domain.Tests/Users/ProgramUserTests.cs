using SanApp.Domain.Users;
using SanApp.Domain.Users.Events;
using Xunit;

namespace SanApp.Domain.Tests.Users;

public sealed class ProgramUserTests
{
    private static readonly DateTimeOffset CreatedAtUtc = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void TryCreate_normalizes_email_and_trims_required_names()
    {
        Assert.True(EmailAddress.TryCreate("  USER@example.com ", out var email));
        Assert.True(ProgramUser.TryCreate(
            ProgramUserId.New(),
            email,
            "  Ada ",
            " Lovelace  ",
            Guid.NewGuid(),
            CreatedAtUtc,
            out var programUser));

        Assert.NotNull(programUser);
        Assert.Equal("user@example.com", programUser.Email.Value);
        Assert.Equal("Ada", programUser.FirstName);
        Assert.Equal("Lovelace", programUser.LastName);
        Assert.Equal(ProgramUserStatus.Invited, programUser.Status);
    }

    [Theory]
    [InlineData(null, "Ada", "Lovelace", false)]
    [InlineData("ada@example.com", " ", "Lovelace", false)]
    [InlineData("ada@example.com", "Ada", "", false)]
    public void TryCreate_rejects_missing_profile_fields(
        string? emailValue,
        string? firstName,
        string? lastName,
        bool expected)
    {
        EmailAddress.TryCreate(emailValue, out var email);

        var created = ProgramUser.TryCreate(
            ProgramUserId.New(), email, firstName, lastName, Guid.NewGuid(), CreatedAtUtc, out var programUser);

        Assert.Equal(expected, created);
        Assert.Null(programUser);
    }

    [Fact]
    public void Invitation_resend_supersedes_previous_generation_and_raises_creation_events()
    {
        var user = CreateInvitedUser();
        var firstInvitation = user.CreateInvitation(CreatedAtUtc, TimeSpan.FromHours(72));
        Assert.NotNull(firstInvitation);
        Assert.True(user.MarkInvitationSent(firstInvitation.Id, CreatedAtUtc.AddMinutes(1)));

        var secondInvitation = user.CreateInvitation(CreatedAtUtc.AddHours(1), TimeSpan.FromHours(72));

        Assert.NotNull(secondInvitation);
        Assert.Equal(1, firstInvitation.Status == UserInvitationStatus.Superseded ? firstInvitation.Generation : 0);
        Assert.Equal(UserInvitationStatus.Superseded, firstInvitation.Status);
        Assert.Equal(2, secondInvitation.Generation);
        Assert.Equal(CreatedAtUtc.AddHours(73), secondInvitation.ExpiresAtUtc);
        Assert.Equal(2, user.DomainEvents.OfType<UserInvitationCreatedDomainEvent>().Count());
    }

    [Fact]
    public void Invitation_acceptance_activates_user_once_and_raises_domain_event()
    {
        var user = CreateInvitedUser();
        var invitation = user.CreateInvitation(CreatedAtUtc, TimeSpan.FromHours(72));
        Assert.NotNull(invitation);
        Assert.True(user.MarkInvitationSent(invitation.Id, CreatedAtUtc.AddMinutes(1)));

        Assert.True(user.AcceptInvitation(invitation.Id, CreatedAtUtc.AddHours(1)));
        Assert.False(user.AcceptInvitation(invitation.Id, CreatedAtUtc.AddHours(2)));

        Assert.Equal(ProgramUserStatus.Active, user.Status);
        Assert.Equal(UserInvitationStatus.Accepted, invitation.Status);
        Assert.Contains(user.DomainEvents, domainEvent => domainEvent is UserInvitationAcceptedDomainEvent);
    }

    [Fact]
    public void Expired_invitation_cannot_be_sent_or_accepted()
    {
        var user = CreateInvitedUser();
        var invitation = user.CreateInvitation(CreatedAtUtc, TimeSpan.FromHours(1));
        Assert.NotNull(invitation);

        Assert.False(user.MarkInvitationSent(invitation.Id, CreatedAtUtc.AddHours(1)));
        Assert.False(user.AcceptInvitation(invitation.Id, CreatedAtUtc.AddHours(2)));
        Assert.Equal(ProgramUserStatus.Invited, user.Status);
    }

    [Fact]
    public void Lock_and_unlock_change_status_and_raise_domain_events()
    {
        Assert.True(EmailAddress.TryCreate("admin@example.com", out var email));
        Assert.True(ProgramUser.TryCreateBootstrapAdministrator(
            ProgramUserId.New(), email, "Admin", "User", Guid.NewGuid(), CreatedAtUtc, out var user));
        Assert.NotNull(user);

        Assert.True(user.Lock(CreatedAtUtc.AddMinutes(1)));
        Assert.True(user.Unlock(CreatedAtUtc.AddMinutes(2)));

        Assert.Equal(ProgramUserStatus.Active, user.Status);
        Assert.Contains(user.DomainEvents, domainEvent => domainEvent is ProgramUserLockedDomainEvent);
        Assert.Contains(user.DomainEvents, domainEvent => domainEvent is ProgramUserUnlockedDomainEvent);
    }

    private static ProgramUser CreateInvitedUser()
    {
        Assert.True(EmailAddress.TryCreate("user@example.com", out var email));
        Assert.True(ProgramUser.TryCreate(
            ProgramUserId.New(), email, "Test", "User", Guid.NewGuid(), CreatedAtUtc, out var user));
        Assert.NotNull(user);
        return user;
    }
}
