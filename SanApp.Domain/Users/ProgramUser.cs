using System.ComponentModel.DataAnnotations.Schema;
using SanApp.Domain.Common;
using SanApp.Domain.Users.Events;

namespace SanApp.Domain.Users;

public sealed class ProgramUser : AggregateRoot
{
    private readonly List<UserInvitation> _invitations = [];

    private ProgramUser()
    {
    }

    private ProgramUser(
        ProgramUserId id,
        EmailAddress email,
        string firstName,
        string lastName,
        Guid identityUserId,
        ProgramUserStatus status,
        DateTimeOffset createdAtUtc)
    {
        Id = id;
        Email = email;
        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        IdentityUserId = identityUserId;
        Status = status;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = createdAtUtc;
    }

    public ProgramUserId Id { get; private set; }

    public EmailAddress Email { get; private set; } = null!;

    public string FirstName { get; private set; } = string.Empty;

    public string LastName { get; private set; } = string.Empty;

    public ProgramUserStatus Status { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public Guid IdentityUserId { get; private set; }

    public IReadOnlyCollection<UserInvitation> Invitations => _invitations.AsReadOnly();

    [NotMapped]
    public string FullName => $"{FirstName} {LastName}";

    public static bool TryCreate(
        ProgramUserId id,
        EmailAddress? email,
        string? firstName,
        string? lastName,
        Guid identityUserId,
        DateTimeOffset createdAtUtc,
        out ProgramUser? programUser)
    {
        programUser = null;
        if (email is null
            || string.IsNullOrWhiteSpace(firstName)
            || string.IsNullOrWhiteSpace(lastName)
            || identityUserId == Guid.Empty)
        {
            return false;
        }

        programUser = new ProgramUser(id, email, firstName, lastName, identityUserId, ProgramUserStatus.Invited, createdAtUtc);
        return true;
    }

    public static bool TryCreateBootstrapAdministrator(
        ProgramUserId id,
        EmailAddress? email,
        string? firstName,
        string? lastName,
        Guid identityUserId,
        DateTimeOffset createdAtUtc,
        out ProgramUser? programUser)
    {
        programUser = null;
        if (email is null
            || string.IsNullOrWhiteSpace(firstName)
            || string.IsNullOrWhiteSpace(lastName)
            || identityUserId == Guid.Empty)
        {
            return false;
        }

        programUser = new ProgramUser(id, email, firstName, lastName, identityUserId, ProgramUserStatus.Active, createdAtUtc);
        return true;
    }

    public bool UpdateProfile(string? firstName, string? lastName, DateTimeOffset updatedAtUtc)
    {
        if (string.IsNullOrWhiteSpace(firstName) || string.IsNullOrWhiteSpace(lastName))
        {
            return false;
        }

        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        UpdatedAtUtc = updatedAtUtc;
        return true;
    }

    public UserInvitation? CreateInvitation(DateTimeOffset createdAtUtc, TimeSpan lifetime)
    {
        if (Status != ProgramUserStatus.Invited || lifetime <= TimeSpan.Zero)
        {
            return null;
        }

        foreach (var invitation in _invitations)
        {
            invitation.Supersede();
        }

        var generation = _invitations.Count == 0 ? 1 : _invitations.Max(invitation => invitation.Generation) + 1;
        var createdInvitation = new UserInvitation(Id, generation, createdAtUtc, lifetime);
        _invitations.Add(createdInvitation);
        RaiseDomainEvent(new UserInvitationCreatedDomainEvent(Id, createdInvitation.Id, generation));
        UpdatedAtUtc = createdAtUtc;
        return createdInvitation;
    }

    public bool MarkInvitationSent(Guid invitationId, DateTimeOffset sentAtUtc)
    {
        var invitation = _invitations.FirstOrDefault(item => item.Id == invitationId);
        if (invitation is null || !invitation.MarkSent(sentAtUtc))
        {
            return false;
        }

        UpdatedAtUtc = sentAtUtc;
        return true;
    }

    public bool MarkInvitationDeliveryFailed(Guid invitationId, DateTimeOffset failedAtUtc)
    {
        var invitation = _invitations.FirstOrDefault(item => item.Id == invitationId);
        if (invitation is null || !invitation.MarkDeliveryFailed())
        {
            return false;
        }

        UpdatedAtUtc = failedAtUtc;
        return true;
    }

    public bool AcceptInvitation(Guid invitationId, DateTimeOffset acceptedAtUtc)
    {
        if (Status != ProgramUserStatus.Invited)
        {
            return false;
        }

        var invitation = _invitations.FirstOrDefault(item => item.Id == invitationId);
        if (invitation is null || !invitation.TryAccept(acceptedAtUtc))
        {
            return false;
        }

        Status = ProgramUserStatus.Active;
        UpdatedAtUtc = acceptedAtUtc;
        RaiseDomainEvent(new UserInvitationAcceptedDomainEvent(Id, invitation.Id));
        return true;
    }

    public bool Lock(DateTimeOffset changedAtUtc)
    {
        if (Status != ProgramUserStatus.Active)
        {
            return false;
        }

        Status = ProgramUserStatus.Locked;
        UpdatedAtUtc = changedAtUtc;
        RaiseDomainEvent(new ProgramUserLockedDomainEvent(Id));
        return true;
    }

    public bool Unlock(DateTimeOffset changedAtUtc)
    {
        if (Status != ProgramUserStatus.Locked)
        {
            return false;
        }

        Status = ProgramUserStatus.Active;
        UpdatedAtUtc = changedAtUtc;
        RaiseDomainEvent(new ProgramUserUnlockedDomainEvent(Id));
        return true;
    }
}
