using Microsoft.EntityFrameworkCore;
using SanApp.Domain.Users;
using SanApp.Infrastructure.Persistence;
using Xunit;

namespace SanApp.Infrastructure.Tests.Persistence;

public sealed class UserInvitationConfigurationTests
{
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
