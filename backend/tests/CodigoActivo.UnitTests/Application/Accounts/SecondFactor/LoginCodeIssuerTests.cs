using AwesomeAssertions;
using CodigoActivo.Application.Abstractions.Email;
using CodigoActivo.Application.Accounts.Notifications;
using CodigoActivo.Application.Accounts.SecondFactor;
using CodigoActivo.Application.Common.Errors;
using CodigoActivo.Domain.Common;
using CodigoActivo.UnitTests.TestSupport;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static CodigoActivo.UnitTests.Application.Accounts.AuthTestData;

namespace CodigoActivo.UnitTests.Application.Accounts.SecondFactor;

public sealed class LoginCodeIssuerTests
{
    private readonly RecordingEmailSender emailSender = new();
    private readonly FakeAccountEmailComposer composer = new();
    private readonly TestClock clock = new();
    private readonly TwoFactorOptions options = new()
    {
        ChallengeLifetime = TimeSpan.FromMinutes(7),
    };
    private readonly LoginCodeIssuer sut;

    public LoginCodeIssuerTests()
    {
        var accountEmails = new AccountEmails(
            emailSender,
            composer,
            new AccountVerificationOptions(),
            new PasswordResetOptions(),
            options
        );
        sut = new LoginCodeIssuer(
            new FakeOneTimeCodeHasher(),
            options,
            accountEmails,
            NullLogger<LoginCodeIssuer>.Instance
        );
    }

    [Fact]
    public async Task IssueAsyncEmailsASixDigitCodeAndStoresOnlyItsHash()
    {
        var user = NewUser(email: "ana@test.com");

        var result = await sut.IssueAsync(
            user,
            clock.UtcNow,
            TestContext.Current.CancellationToken
        );

        result.IsSuccess.Should().BeTrue();
        var email = composer.Composed.Should().ContainSingle().Subject;
        email.Name.Should().Be(nameof(IAccountEmailComposer.LoginCode));
        email.Recipient.Should().Be(new EmailRecipient("ana@test.com", "Ana"));
        email.Lifetime.Should().Be(TimeSpan.FromMinutes(7));
        var code = email.Code;
        code.Should().MatchRegex("^[0-9]{6}$");
        emailSender.Sent.Should().ContainSingle().Which.ToAddress.Should().Be("ana@test.com");
        user.LoginCode.Hash.Should()
            .Be(FakeOneTimeCodeHasher.HashOf(SecondFactorPurpose.Login, code!));
        user.LoginCode.ExpiresAt.Should().Be(clock.UtcNow.AddMinutes(7));
        user.LoginCode.LastSentAt.Should().Be(clock.UtcNow);
    }

    [Fact]
    public async Task IssueAsyncConsecutiveCodesDiffer()
    {
        var user = NewUser();
        var codes = new HashSet<string>(StringComparer.Ordinal);

        for (var i = 0; i < 5; i++)
        {
            await sut.IssueAsync(user, clock.UtcNow, TestContext.Current.CancellationToken);
            codes.Add(composer.Composed[^1].Code!);
        }

        codes.Count.Should().BeGreaterThan(1);
    }

    [Fact]
    public async Task IssueAsyncUserWithoutEmailReturnsConflictWithoutEmailing()
    {
        var user = NewUser(email: null);

        var result = await sut.IssueAsync(
            user,
            clock.UtcNow,
            TestContext.Current.CancellationToken
        );

        result.ShouldFail(ErrorKind.Conflict, DomainErrorCode.UserContactInfoRequired);
        emailSender.Sent.Should().BeEmpty();
        user.LoginCode.Hash.Should().BeNull();
    }

    [Fact]
    public async Task IssueAsyncDeliveryFailureReturnsConflictWithoutStagingACode()
    {
        emailSender.ThrowOnSend = new InvalidOperationException("smtp down");
        var user = NewUser();

        var result = await sut.IssueAsync(
            user,
            clock.UtcNow,
            TestContext.Current.CancellationToken
        );

        result.ShouldFail(ErrorKind.Conflict, ApplicationErrorCode.EmailSendFailed);
        user.LoginCode.Hash.Should().BeNull();
    }

    [Theory]
    [InlineData(ConfirmationCodePurpose.AccountDeletion)]
    [InlineData(ConfirmationCodePurpose.EmailChange)]
    [InlineData(ConfirmationCodePurpose.AuthenticatorSetup)]
    [InlineData(ConfirmationCodePurpose.PermissionGrant)]
    public async Task IssueConfirmationAsyncEmailsTheCodeOfItsPurposeAndStoresOnlyItsHash(
        ConfirmationCodePurpose purpose
    )
    {
        var user = NewUser(email: "ana@test.com");

        var result = await sut.IssueConfirmationAsync(
            user,
            purpose,
            clock.UtcNow,
            TestContext.Current.CancellationToken
        );

        result.IsSuccess.Should().BeTrue();
        var email = composer.Composed.Should().ContainSingle().Subject;
        email.Name.Should().Be(nameof(IAccountEmailComposer.ConfirmationCode));
        email.Purpose.Should().Be(purpose);
        email.Recipient.Should().Be(new EmailRecipient("ana@test.com", "Ana"));
        email.Lifetime.Should().Be(TimeSpan.FromMinutes(7));
        var code = email.Code;
        code.Should().MatchRegex("^[0-9]{6}$");
        emailSender.Sent.Should().ContainSingle().Which.ToAddress.Should().Be("ana@test.com");
        user.LoginCode.Hash.Should().Be(FakeOneTimeCodeHasher.HashOf(purpose, code!));
        user.LoginCode.ExpiresAt.Should().Be(clock.UtcNow.AddMinutes(7));
        user.LoginCode.LastSentAt.Should().Be(clock.UtcNow);
    }

    [Fact]
    public async Task IssueBlockedDataConsultationAsyncEmailsTheConsultationCodeAndStoresOnlyItsHash()
    {
        var user = NewUser(email: "ana@test.com");

        var result = await sut.IssueBlockedDataConsultationAsync(
            user,
            clock.UtcNow,
            TestContext.Current.CancellationToken
        );

        result.IsSuccess.Should().BeTrue();
        var email = composer.Composed.Should().ContainSingle().Subject;
        email.Name.Should().Be(nameof(IAccountEmailComposer.BlockedDataConsultationCode));
        email.Recipient.Should().Be(new EmailRecipient("ana@test.com", "Ana"));
        email.Lifetime.Should().Be(TimeSpan.FromMinutes(7));
        emailSender.Sent.Should().ContainSingle().Which.ToAddress.Should().Be("ana@test.com");
        user.LoginCode.Hash.Should()
            .Be(
                FakeOneTimeCodeHasher.HashOf(
                    SecondFactorPurpose.BlockedDataConsultation,
                    email.Code!
                )
            );
        user.LoginCode.ExpiresAt.Should().Be(clock.UtcNow.AddMinutes(7));
    }

    [Fact]
    public async Task IssueConfirmationAsyncUserWithoutEmailReturnsConflictWithoutEmailing()
    {
        var user = NewUser(email: null);

        var result = await sut.IssueConfirmationAsync(
            user,
            ConfirmationCodePurpose.AccountDeletion,
            clock.UtcNow,
            TestContext.Current.CancellationToken
        );

        result.ShouldFail(ErrorKind.Conflict, DomainErrorCode.UserContactInfoRequired);
        emailSender.Sent.Should().BeEmpty();
        user.LoginCode.Hash.Should().BeNull();
    }

    [Fact]
    public async Task IssueConfirmationAsyncQuotaDeniedReturnsConflictWithoutStagingACode()
    {
        emailSender.ThrowOnSend = new EmailRateLimitedException(EmailLimitScope.Recipient);
        var user = NewUser();

        var result = await sut.IssueConfirmationAsync(
            user,
            ConfirmationCodePurpose.AccountDeletion,
            clock.UtcNow,
            TestContext.Current.CancellationToken
        );

        result.ShouldFail(ErrorKind.Conflict, ApplicationErrorCode.TwoFactorResendCooldownActive);
        user.LoginCode.Hash.Should().BeNull();
    }

    [Fact]
    public async Task IssueConfirmationAsyncDeliveryFailureReturnsConflictWithoutStagingACode()
    {
        emailSender.ThrowOnSend = new InvalidOperationException("smtp down");
        var user = NewUser();

        var result = await sut.IssueConfirmationAsync(
            user,
            ConfirmationCodePurpose.AccountDeletion,
            clock.UtcNow,
            TestContext.Current.CancellationToken
        );

        result.ShouldFail(ErrorKind.Conflict, ApplicationErrorCode.EmailSendFailed);
        user.LoginCode.Hash.Should().BeNull();
    }
}
