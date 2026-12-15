using Microsoft.EntityFrameworkCore;
using SanApp.Application.Common.Persistence;
using SanApp.Domain.Specifications;
using SanApp.Infrastructure.Persistence.Specifications;

namespace SanApp.Infrastructure.Persistence.Repositories;

public sealed class EfRepository<TEntity>(AppDbContext dbContext, SpecificationEvaluator evaluator)
    : IRepository<TEntity>
    where TEntity : class
{
    public async Task<IReadOnlyList<TEntity>> ListAsync(
        Specification<TEntity> specification,
        CancellationToken cancellationToken = default) =>
        await evaluator.GetQuery(dbContext.Set<TEntity>(), specification)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public Task<TEntity?> FirstOrDefaultAsync(
        Specification<TEntity> specification,
        CancellationToken cancellationToken = default) =>
        evaluator.GetQuery(dbContext.Set<TEntity>(), specification)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<int> CountAsync(Specification<TEntity> specification, CancellationToken cancellationToken = default)
    {
        var query = dbContext.Set<TEntity>().AsQueryable();
        if (specification.Criteria is not null)
        {
            query = query.Where(specification.Criteria);
        }

        return query.CountAsync(cancellationToken);
    }

    public async Task AddAsync(TEntity entity, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entity);
        await dbContext.Set<TEntity>().AddAsync(entity, cancellationToken).ConfigureAwait(false);
    }

    public void Remove(TEntity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        dbContext.Set<TEntity>().Remove(entity);
    }
}
