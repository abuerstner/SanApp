using Microsoft.EntityFrameworkCore;
using SanApp.Domain.Specifications;

namespace SanApp.Infrastructure.Persistence.Specifications;

public sealed class SpecificationEvaluator
{
    public IQueryable<TEntity> GetQuery<TEntity>(
        IQueryable<TEntity> input,
        Specification<TEntity> specification)
        where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(specification);

        IQueryable<TEntity> query = input;

        if (specification.Criteria is not null)
        {
            query = query.Where(specification.Criteria);
        }

        foreach (var include in specification.Includes)
        {
            query = query.Include(include);
        }

        if (specification.OrderBy is not null)
        {
            query = specification.OrderBy(query);
        }
        else if (specification.OrderByDescending is not null)
        {
            query = specification.OrderByDescending(query);
        }

        if (specification.Skip is not null)
        {
            query = query.Skip(specification.Skip.Value);
        }

        if (specification.Take is not null)
        {
            query = query.Take(specification.Take.Value);
        }

        return query;
    }
}
