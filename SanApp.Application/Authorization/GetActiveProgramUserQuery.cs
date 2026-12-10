using Cortex.Mediator.Queries;
using SanApp.Application.Common.Results;

namespace SanApp.Application.Authorization;

public sealed record GetActiveProgramUserQuery : IQuery<OperationResult>;

public sealed class GetActiveProgramUserQueryHandler(ICurrentUserAuthorization currentUserAuthorization)
    : IQueryHandler<GetActiveProgramUserQuery, OperationResult>
{
    public async Task<OperationResult> Handle(
        GetActiveProgramUserQuery query,
        CancellationToken cancellationToken)
    {
        var result = await currentUserAuthorization.GetActiveProgramUserAsync(cancellationToken)
            .ConfigureAwait(false);
        return result.IsSuccess
            ? OperationResult.Success()
            : OperationResult.Failure(result.Errors.ToArray());
    }
}
