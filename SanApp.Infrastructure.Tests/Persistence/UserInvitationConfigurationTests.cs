using Microsoft.EntityFrameworkCore;
using SanApp.Domain.Users;
using SanApp.Infrastructure.Persistence;
using Xunit;

namespace SanApp.Infrastructure.Tests.Persistence;

public sealed class UserInvitationConfigurationTests
{
    [Fact]
    public async Task Adding_a_resend_invitation_tracks_it_as_added()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;
        await using var context = new AppDbContext(options);

        Assert.True(EmailAddress.TryCreate("resend@example.com", out var email));
        Assert.True(ProgramUser.TryCreate(
            ProgramUserId.New(), email, "Resend", "User", Guid.NewGuid(), DateTimeOffset.UtcNow, out var user));
        Assert.NotNull(user);

        var previousInvitation = user.CreateInvitation(DateTimeOffset.UtcNow, TimeSpan.FromHours(72));
        Assert.NotNull(previousInvitation);
        context.Attach(user);

        var newInvitation = user.CreateInvitation(DateTimeOffset.UtcNow, TimeSpan.FromHours(72));
        Assert.NotNull(newInvitation);
        await context.UserInvitations.AddAsync(newInvitation, cancellationToken).ConfigureAwait(true);

        Assert.Equal(EntityState.Modified, context.Entry(previousInvitation).State);
        Assert.Equal(EntityState.Added, context.Entry(newInvitation).State);
    }

    [Fact]
    public void Model_enforces_unique_generations_and_one_active_invitation_per_user()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;
        using var context = new AppDbContext(options);
        var invitation = context.Model.FindEntityType(typeof(UserInvitation));

        Assert.NotNull(invitation);
        Assert.Contains(invitation.GetIndexes(), index =>
            index.IsUnique
            && index.Properties.Select(property => property.Name)
                .SequenceEqual([nameof(UserInvitation.ProgramUserId), nameof(UserInvitation.Generation)]));
        Assert.Contains(invitation.GetIndexes(), index =>
            index.IsUnique
            && index.Properties.Select(property => property.Name).SequenceEqual([nameof(UserInvitation.ProgramUserId)])
            && index.GetFilter() == "\"Status\" IN ('Pending', 'Sent', 'DeliveryFailed')");
    }
}
