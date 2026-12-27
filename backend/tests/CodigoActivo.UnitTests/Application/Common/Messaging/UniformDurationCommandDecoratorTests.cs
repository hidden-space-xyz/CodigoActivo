using System.Diagnostics;
using AwesomeAssertions;
using CodigoActivo.Application.Abstractions.Messaging;
using CodigoActivo.Application.Common.Messaging;
using CodigoActivo.Domain.Common;
using Xunit;

namespace CodigoActivo.UnitTests.Application.Common.Messaging;

public sealed class UniformDurationCommandDecoratorTests
{
    private static readonly TimeSpan Minimum = TimeSpan.FromMilliseconds(200);

    private static async Task<TimeSpan> TimeAsync<TCommand>(TCommand command)
        where TCommand : ICommand<Result>
    {
        var sut = new UniformDurationCommandDecorator<TCommand, Result>(
            new InstantHandler<TCommand>(),
            new UniformDurationOptions { Minimum = Minimum }
        );
        var started = Stopwatch.GetTimestamp();

        var result = await sut.HandleAsync(command, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        return Stopwatch.GetElapsedTime(started);
    }

    [Fact]
    public async Task HandleAsyncMarkedCommandNeverAnswersBeforeTheMinimum()
    {
        var elapsed = await TimeAsync(new MarkedCommand());

        elapsed.Should().BeGreaterThan(Minimum - TimeSpan.FromMilliseconds(20));
    }

    [Fact]
    public async Task HandleAsyncAnyOtherCommandAnswersAtOnce()
    {
        var elapsed = await TimeAsync(new PlainCommand());

        elapsed.Should().BeLessThan(Minimum);
    }

    private sealed record MarkedCommand : ICommand<Result>, IUniformDurationCommand;

    private sealed record PlainCommand : ICommand<Result>;

    private sealed class InstantHandler<TCommand> : ICommandHandler<TCommand, Result>
        where TCommand : ICommand<Result>
    {
        public Task<Result> HandleAsync(TCommand command, CancellationToken ct = default)
        {
            return Task.FromResult(Result.Success());
        }
    }
}
