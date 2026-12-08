namespace SanApp.Application.Common.Results;

public enum ResultErrorType
{
    Validation,
    NotFound,
    Conflict,
    Forbidden,
    Unauthorized,
    Unavailable,
    Unexpected
}

public sealed record ResultError(string Code, string Message, ResultErrorType Type);

public sealed class OperationResult : IOperationResult<OperationResult>
{
    private OperationResult(bool isSuccess, IReadOnlyList<ResultError> errors)
    {
        IsSuccess = isSuccess;
        Errors = errors;
    }

    public bool IsSuccess { get; }

    public IReadOnlyList<ResultError> Errors { get; }

    public static OperationResult Success() => new(true, []);

    public static OperationResult Failure(params ResultError[] errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        if (errors.Length == 0)
        {
            throw new ArgumentException("At least one error is required.", nameof(errors));
        }

        return new(false, errors);
    }
}

public sealed class OperationResult<TValue> : IOperationResult<OperationResult<TValue>>
{
    private OperationResult(bool isSuccess, TValue? value, IReadOnlyList<ResultError> errors)
    {
        IsSuccess = isSuccess;
        Value = value;
        Errors = errors;
    }

    public bool IsSuccess { get; }

    public TValue? Value { get; }

    public IReadOnlyList<ResultError> Errors { get; }

    public static OperationResult<TValue> Success(TValue value) => new(true, value, []);

    public static OperationResult<TValue> Failure(params ResultError[] errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        if (errors.Length == 0)
        {
            throw new ArgumentException("At least one error is required.", nameof(errors));
        }

        return new(false, default, errors);
    }
}
