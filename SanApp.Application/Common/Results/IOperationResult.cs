namespace SanApp.Application.Common.Results;

public interface IOperationResult
{
    bool IsSuccess { get; }

    IReadOnlyList<ResultError> Errors { get; }
}

public interface IOperationResult<TSelf> : IOperationResult
    where TSelf : IOperationResult<TSelf>
{
    static abstract TSelf Failure(params ResultError[] errors);
}
