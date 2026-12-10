using System.Linq;
using Cortex.Mediator.Commands;
using Cortex.Mediator.Queries;
using FluentValidation;
using FluentValidation.Results;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Behaviors;

public sealed class CommandValidationBehavior<TCommand, TResult>(IEnumerable<IValidator<TCommand>> validators)
    : ICommandPipelineBehavior<TCommand, TResult>
    where TCommand : ICommand<TResult>
    where TResult : IOperationResult<TResult>
{
    public async Task<TResult> Handle(
        TCommand command,
        CommandHandlerDelegate<TResult> next,
        CancellationToken cancellationToken)
    {
        var errors = await ValidationBehaviorHelpers.ValidateAsync(validators, command, cancellationToken)
            .ConfigureAwait(false);
        return errors.Count == 0 ? await next().ConfigureAwait(false) : TResult.Failure(errors.ToArray());
    }
}

public sealed class QueryValidationBehavior<TQuery, TResult>(IEnumerable<IValidator<TQuery>> validators)
    : IQueryPipelineBehavior<TQuery, TResult>
    where TQuery : IQuery<TResult>
    where TResult : IOperationResult<TResult>
{
    public async Task<TResult> Handle(
        TQuery query,
        QueryHandlerDelegate<TResult> next,
        CancellationToken cancellationToken)
    {
        var errors = await ValidationBehaviorHelpers.ValidateAsync(validators, query, cancellationToken)
            .ConfigureAwait(false);
        return errors.Count == 0 ? await next().ConfigureAwait(false) : TResult.Failure(errors.ToArray());
    }
}

internal static class ValidationBehaviorHelpers
{
    public static async Task<IReadOnlyList<ResultError>> ValidateAsync<TRequest>(
        IEnumerable<IValidator<TRequest>> validators,
        TRequest request,
        CancellationToken cancellationToken)
    {
        List<ResultError> errors = [];
        var context = new ValidationContext<TRequest>(request);

        foreach (var validator in validators)
        {
            ValidationResult result = await validator.ValidateAsync(context, cancellationToken).ConfigureAwait(false);
            errors.AddRange(result.Errors.Select(failure => new ResultError(
                failure.ErrorCode,
                failure.ErrorMessage,
                ResultErrorType.Validation)));
        }

        return errors;
    }
}
