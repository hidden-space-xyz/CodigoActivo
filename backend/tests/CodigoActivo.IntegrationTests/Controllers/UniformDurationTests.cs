using System.Diagnostics;
using System.Net;
using AwesomeAssertions;
using CodigoActivo.API.Accounts.Contracts;
using CodigoActivo.API.Security;
using CodigoActivo.IntegrationTests.Infrastructure;
using Xunit;
using ContractGender = CodigoActivo.Application.Abstractions.Querying.ReadModel.Gender;

namespace CodigoActivo.IntegrationTests.Controllers;

public sealed class UniformDurationTests(CodigoActivoWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    private const int PasswordHashingPermits = 4;
    private const string UnknownEmail = "nadie@codigoactivo.test";
    private static readonly TimeSpan TimerPrecision = TimeSpan.FromMilliseconds(20);

    private static Task<HttpResponseMessage> RegisterAsync(HttpClient client, string email)
    {
        return client.PostJsonAsync(
            "/api/auth/register",
            new RegisterRequest(
                "Nadia",
                "Nueva",
                email,
                "+34600000099",
                "Str0ngPass!23",
                "87654321X",
                ContractGender.Female,
                true
            ),
            Ct
        );
    }

    [Theory]
    [InlineData("register", TestSeedData.MemberEmail)]
    [InlineData("register", UnknownEmail)]
    [InlineData("forgot-password", TestSeedData.MemberEmail)]
    [InlineData("forgot-password", UnknownEmail)]
    [InlineData("resend-verification", TestSeedData.PendingEmail)]
    [InlineData("resend-verification", UnknownEmail)]
    public async Task EndpointThatTakesAnEmailNeverAnswersBeforeItsMinimum(
        string endpoint,
        string email
    )
    {
        var options = new UniformDurationOptions();
        var client = Factory.WithUniformDuration(options).CreateClient();
        using var warm = await client.GetAsync(TestUri.Rel("/api/auth/csrf"), Ct);
        var started = Stopwatch.GetTimestamp();

        using var response = endpoint is "register"
            ? await RegisterAsync(client, email)
            : await client.PostJsonAsync($"/api/auth/{endpoint}", new { Email = email }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var minimum = endpoint is "register" ? options.PasswordHashingMinimum : options.Minimum;
        Stopwatch.GetElapsedTime(started).Should().BeGreaterThan(minimum - TimerPrecision);
    }

    [Fact]
    public async Task RegistrationsThatWaitToAnswerHoldNoPasswordHashingPermit()
    {
        var host = Factory.WithUniformDuration(
            new UniformDurationOptions { PasswordHashingMinimum = TimeSpan.FromSeconds(5) }
        );
        var client = host.CreateClient();
        using var warm = await client.GetAsync(TestUri.Rel("/api/auth/csrf"), Ct);
        const int Registrations = PasswordHashingPermits * 2;
        var registrations = Enumerable
            .Range(0, Registrations)
            .Select(index => RegisterAsync(client, $"familia{index}@codigoactivo.test"))
            .ToList();

        while (Factory.EmailSender.Sent.Count < Registrations)
        {
            await Task.Delay(TimerPrecision, Ct);
        }

        registrations
            .Should()
            .OnlyContain(
                registration => !registration.IsCompleted,
                "all of them did their work while none had answered yet"
            );
        foreach (var response in await Task.WhenAll(registrations))
        {
            response.StatusCode.Should().Be(HttpStatusCode.NoContent);
            response.Dispose();
        }
    }
}
