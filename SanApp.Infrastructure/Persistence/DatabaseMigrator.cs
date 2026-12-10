using Microsoft.EntityFrameworkCore;

namespace SanApp.Infrastructure.Persistence;

public sealed class DatabaseMigrator(AppDbContext dbContext) : IDatabaseMigrator
{
    public async Task MigrateAsync(CancellationToken cancellationToken = default)
    {
        await dbContext.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
    }
}
