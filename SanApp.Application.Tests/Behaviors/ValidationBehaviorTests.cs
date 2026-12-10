using Cortex.Mediator.Commands;
using FluentValidation;
using Microsoft.Extensions.Logging.Abstractions;
using SanApp.Application.Behaviors;
using SanApp.Application.Common.Results;
using Xunit;

namespace SanApp.Application.Tests.Behaviors;

public sealed class ValidationBehaviorTests
{
    [Fact]
    public async Task Valid_command_calls_handler_and_returns_its_result()
    {
        var behavior = new CommandValidationBehavior<TestCommand, OperationResult>([new TestCommandValidator()]);
        var handlerCalled = false;

        var result = await behavior.Handle(
            new TestCommand("valid"),
            () =>
            {
                handlerCalled = true;
                return Task.FromResult(OperationResult.Success());
            },
            TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.True(handlerCalled);
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Invalid_command_returns_validation_error_without_calling_handler()
    {
        var behavior = new CommandValidationBehavior<TestCommand, OperationResult>([new TestCommandValidator()]);
        var handlerCalled = false;

        var result = await behavior.Handle(
            new TestCommand(string.Empty),
            () =>
            {
                handlerCalled = true;
                return Task.FromResult(OperationResult.Success());
            },
            TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.False(handlerCalled);
        Assert.False(result.IsSuccess);
        Assert.Contains(result.Errors, error => error.Code == "TestCommand.NameRequired");
    }

    private sealed record TestCommand(string Name) : ICommand<OperationResult>;

    private sealed class TestCommandValidator : AbstractValidator<TestCommand>
    {
        public TestCommandValidator()
        {
            RuleFor(command => command.Name)
                .NotEmpty()
                .WithErrorCode("TestCommand.NameRequired")
                .WithMessage("A name is required.");
        }
    }
}
