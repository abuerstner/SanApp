namespace SanApp.Application.Mediation;

/// <summary>
/// Marks a DI scope that was opened for exactly one top-level mediator operation and remembers the scope
/// (for example the Blazor circuit) that started it.
/// </summary>
public sealed class OperationScope
{
    public IServiceProvider? CallerServices { get; private set; }

    public bool IsActive => CallerServices is not null;

    internal void Begin(IServiceProvider callerServices) => CallerServices = callerServices;
}
