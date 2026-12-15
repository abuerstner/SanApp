using SanApp.Domain.Specifications;

namespace SanApp.Application.Common.Persistence;

public interface IRepository<TEntity>
    where TEntity : class
{
    Task<IReadOnlyList<TEntity>> ListAsync(
        Specification<TEntity> specification,
        CancellationToken cancellationToken = default);

    Task<TEntity?> FirstOrDefaultAsync(
        Specification<TEntity> specification,
        CancellationToken cancellationToken = default);

    Task<int> CountAsync(
        Specification<TEntity> specification,
        CancellationToken cancellationToken = default);

    Task AddAsync(TEntity entity, CancellationToken cancellationToken = default);

    void Remove(TEntity entity);
}
