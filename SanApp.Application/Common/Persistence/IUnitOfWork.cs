using SanApp.Application.Common.Results;

namespace SanApp.Application.Common.Persistence;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    Task<OperationResult> ExecuteInTransactionAsync(
        Func<CancellationToken, Task<OperationResult>> operation,
        CancellationToken cancellationToken = default);
}
