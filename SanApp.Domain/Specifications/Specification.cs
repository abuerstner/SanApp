using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

namespace SanApp.Domain.Specifications;

public abstract class Specification<TEntity>
{
    private readonly List<Expression<Func<TEntity, object?>>> _includes = [];

    public Expression<Func<TEntity, bool>>? Criteria { get; private set; }

    public IReadOnlyList<Expression<Func<TEntity, object?>>> Includes => _includes;

    public Func<IQueryable<TEntity>, IOrderedQueryable<TEntity>>? OrderBy { get; private set; }

    public Func<IQueryable<TEntity>, IOrderedQueryable<TEntity>>? OrderByDescending { get; private set; }

    public int? Skip { get; private set; }

    public int? Take { get; private set; }

    protected void ApplyCriteria(Expression<Func<TEntity, bool>> criteria)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        Criteria = Criteria is null ? criteria : Combine(Criteria, criteria);
    }

    private static Expression<Func<TEntity, bool>> Combine(
        Expression<Func<TEntity, bool>> first,
        Expression<Func<TEntity, bool>> second)
    {
        var parameter = Expression.Parameter(typeof(TEntity), "entity");
        var firstBody = new ParameterReplacer(first.Parameters[0], parameter).Visit(first.Body)!;
        var secondBody = new ParameterReplacer(second.Parameters[0], parameter).Visit(second.Body)!;
        return Expression.Lambda<Func<TEntity, bool>>(Expression.AndAlso(firstBody, secondBody), parameter);
    }

    private sealed class ParameterReplacer(ParameterExpression source, ParameterExpression target) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) =>
            node == source ? target : base.VisitParameter(node);
    }

    protected void AddInclude(Expression<Func<TEntity, object?>> include)
    {
        ArgumentNullException.ThrowIfNull(include);
        _includes.Add(include);
    }

    protected void ApplyOrderBy(Func<IQueryable<TEntity>, IOrderedQueryable<TEntity>> orderBy)
    {
        ArgumentNullException.ThrowIfNull(orderBy);
        OrderBy = orderBy;
        OrderByDescending = null;
    }

    protected void ApplyOrderByDescending(Func<IQueryable<TEntity>, IOrderedQueryable<TEntity>> orderByDescending)
    {
        ArgumentNullException.ThrowIfNull(orderByDescending);
        OrderByDescending = orderByDescending;
        OrderBy = null;
    }

    protected void ApplyPaging(int skip, int take)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(skip);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(take);
        Skip = skip;
        Take = take;
    }
}
