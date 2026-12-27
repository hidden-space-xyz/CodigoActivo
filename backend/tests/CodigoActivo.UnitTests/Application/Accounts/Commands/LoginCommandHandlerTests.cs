using AwesomeAssertions;
using CodigoActivo.API.Accounts.Contracts;
using CodigoActivo.Application.Abstractions.Auditing;
using CodigoActivo.Application.Abstractions.Email;
using CodigoActivo.Application.Abstractions.Persistence;
using CodigoActivo.Application.Abstractions.Security;
using CodigoActivo.Application.Accounts.Commands;
using CodigoActivo.Application.Accounts.Notifications;
using CodigoActivo.Application.Accounts.Passwords;
using CodigoActivo.Application.Accounts.SecondFactor;
using CodigoActivo.Application.Common.Errors;
using CodigoActivo.Application.Common.Messaging;
using CodigoActivo.Domain.Common;
using CodigoActivo.Domain.Users;
using CodigoActivo.UnitTests.TestSupport;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using static CodigoActivo.UnitTests.Application.Accounts.AuthTestData;
using TwoFactorMethod = CodigoActivo.Application.Abstractions.Querying.ReadModel.TwoFactorMethod;

namespace CodigoActivo.UnitTests.Application.Accounts.Commands;

public sealed class LoginCommandHandlerTests
{
    private readonly IUserRepository users = Substitute.For<IUserRepository>();
    private readonly IUnitOfWork uow = Substitute.For<IUnitOfWork>();
    private readonly TestClock clock = new();
    private readonly RecordingEmailSender emailSender = new();
    private readonly FakeAccountEmailComposer composer = new();
    private readonly TwoFactorOptions twoFactor = new();
    private readonly CountingPasswordHasher hasher = new();
    private readonly AuditSubject auditSubject = new();
    private readonly CommittedEvents events;
    private readonly LoginCommandHandler sut;

    public LoginCommandHandlerTests()
    {
        var accountEmails = new AccountEmails(
            emailSender,
            composer,
            new AccountVerificationOptions(),
            new PasswordResetOptions(),
            twoFactor
        );
        events = new CommittedEvents(
            new AccountSecurityNotifications(
                users,
                new AccountSecurityNotifier(
                    emailSender,
                    clock,
                    composer,
                    NullLogger<AccountSecurityNotifier>.Instance
                )
            )
        );
        sut = new LoginCommandHandler(
            users,
            AccountLocks.Create(users, uow.RunsTransactionsOf<Result<LoginChallengeKey>>()),
            clock,
            PasswordGuards.Create(hasher, uow, clock),
            twoFactor,
            new LoginCodeIssuer(
                new FakeOneTimeCodeHasher(),
                twoFactor,
                accountEmails,
                NullLogger<LoginCodeIssuer>.Instance
            ),
            auditSubject
        );
    }

    private Task<Result<LoginChallengeKey>> LoginAsync(
        string identifier = "ana@test.com",
        string password = "password123"
    )
    {
        return sut.HandleAsync(
            new LoginCommand(identifier, password),
            TestContext.Current.CancellationToken
        );
    }

    private User Returns(User user)
    {
        users.GetByEmailAsync(Arg.Any<EmailAddress>(), Arg.Any<CancellationToken>()).Returns(user);
        return user;
    }

    private Task<bool> AssertAccountRowNeverLockedAsync()
    {
        return users
            .DidNotReceiveWithAnyArgs()
            .LockAsync(default!, TestContext.Current.CancellationToken);
    }

    private Task<int> AssertNotSavedAsync()
    {
        return uow.DidNotSaveAsync();
    }

    [Fact]
    public async Task HandleAsyncUserNotFoundReturnsUnauthorized()
    {
        User? missing = null;
        users
            .GetByEmailAsync(Arg.Any<EmailAddress>(), Arg.Any<CancellationToken>())
            .Returns(missing);

        var result = await LoginAsync("nobody@test.com");

        result.ShouldFail(ErrorKind.Unauthorized, ApplicationErrorCode.InvalidCredentials);
        emailSender.Sent.Should().BeEmpty();
        auditSubject.Entity.Should().BeNull();
        await AssertNotSavedAsync();
    }

    [Fact]
    public async Task HandleAsyncUnknownIdentifierStillPaysTheSameHashingWorkAsAKnownOne()
    {
        User? missing = null;
        users
            .GetByEmailAsync(Arg.Any<EmailAddress>(), Arg.Any<CancellationToken>())
            .Returns(missing);

        var result = await LoginAsync("nobody@test.com");

        result.ShouldFail(ErrorKind.Unauthorized, ApplicationErrorCode.InvalidCredentials);
        hasher.VerifyCalls.Should().Be(1);

        Returns(NewUser(passwordHash: "fake:correct"));
        await LoginAsync(password: "wrong");

        hasher.VerifyCalls.Should().Be(2);
    }

    [Fact]
    public async Task HandleAsyncDependentWithoutPasswordReturnsUnauthorized()
    {
        Returns(NewUser(statusId: KnownIds.UserStatusTypes.Dependent, passwordHash: null));

        var result = await LoginAsync();

        result.ShouldFail(ErrorKind.Unauthorized, ApplicationErrorCode.InvalidCredentials);
        emailSender.Sent.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task HandleAsyncPasswordHashNotSetReturnsUnauthorized(string? hash)
    {
        Returns(NewUser(passwordHash: hash));

        var result = await LoginAsync();

        result.ShouldFail(ErrorKind.Unauthorized, ApplicationErrorCode.InvalidCredentials);
        await AssertNotSavedAsync();
    }

    [Fact]
    public async Task HandleAsyncPasswordDoesNotVerifyReturnsUnauthorizedWithoutEmailing()
    {
        var user = Returns(NewUser(passwordHash: "fake:correct"));

        var result = await LoginAsync(password: "wrong");

        result.ShouldFail(ErrorKind.Unauthorized, ApplicationErrorCode.InvalidCredentials);
        emailSender.Sent.Should().BeEmpty();
        user.PasswordLockout.FailedAttempts.Should()
            .Be(1, "the guard counts the failure on its own");
        user.PasswordLockout.LockedUntil.Should().BeNull();
        auditSubject
            .Entity.Should()
            .Be(
                new AuditEntity(AuditEntityType.User, user.Id.Value),
                "the audit log names the account"
            );
        await AssertNotSavedAsync();
        await AssertAccountRowNeverLockedAsync();
    }

    [Fact]
    public async Task HandleAsyncPasswordReplacedBeforeTheLockIsRefusedWithoutAChallenge()
    {
        var user = Returns(NewUser());
        users.ReloadsAs(user, new { PasswordHash = "fake:replaced-meanwhile" });

        var result = await LoginAsync();

        result.ShouldFail(ErrorKind.Unauthorized, ApplicationErrorCode.InvalidCredentials);
        user.LoginChallenge.Id.Should().BeNull();
        user.PasswordLockout.FailedAttempts.Should().Be(0);
        emailSender.Sent.Should().BeEmpty();
        await AssertNotSavedAsync();
    }

    [Fact]
    public async Task HandleAsyncValidCredentialsSaveTheChallengeWhileTheAccountIsLocked()
    {
        var user = Returns(NewUser());

        await LoginAsync();

        Received.InOrder(() =>
        {
            _ = users.LockAsync(user, Arg.Any<CancellationToken>());
            _ = uow.SaveChangesAsync(Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task HandleAsyncPendingVerificationAnswersLikeAWrongPassword()
    {
        Returns(NewUser(statusId: KnownIds.UserStatusTypes.Pending));

        var result = await LoginAsync();

        result.ShouldFail(ErrorKind.Unauthorized, ApplicationErrorCode.InvalidCredentials);
        emailSender.Sent.Should().BeEmpty();
        await AssertNotSavedAsync();
    }

    [Fact]
    public async Task HandleAsyncValidCredentialsEmailsCodeStoresHashAndDoesNotRecordLogin()
    {
        var user = Returns(NewUser());

        var result = await LoginAsync("  Ana@Test.com  ");

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(new LoginChallengeKey(user.Id, user.LoginChallenge.Id!.Value));
        user.LoginChallenge.StartedAt.Should().Be(clock.UtcNow);

        var email = composer.Composed.Should().ContainSingle().Subject;
        email.Name.Should().Be(nameof(IAccountEmailComposer.LoginCode));
        email.Recipient.Should().Be(new EmailRecipient("ana@test.com", "Ana"));
        email.Lifetime.Should().Be(twoFactor.ChallengeLifetime);
        emailSender.Sent.Should().ContainSingle();
        user.LoginCode.Hash.Should()
            .Be(FakeOneTimeCodeHasher.HashOf(SecondFactorPurpose.Login, email.Code!));
        user.LoginCode.ExpiresAt.Should().Be(clock.UtcNow + twoFactor.ChallengeLifetime);
        user.LoginCode.LastSentAt.Should().Be(clock.UtcNow);
        user.LastLoginAt.Should().BeNull("the login only completes after the second factor");
        await users
            .Received(1)
            .GetByEmailAsync(EmailAddress.FromStored("ana@test.com"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsyncRecentCodeStillValidReusesItInsteadOfEmailingAgain()
    {
        var user = Returns(
            NewUserWithLoginCode(clock, code: "654321", lastSentAt: clock.UtcNow.AddSeconds(-30))
        );

        var result = await LoginAsync();

        result.IsSuccess.Should().BeTrue();
        emailSender.Sent.Should().BeEmpty();
        user.LoginCode.Hash.Should()
            .Be(FakeOneTimeCodeHasher.HashOf(SecondFactorPurpose.Login, "654321"));
    }

    [Fact]
    public async Task HandleAsyncRecentCodeEmailedForAnotherPurposeEmailsALoginCode()
    {
        var user = Returns(NewUser());
        PermissionGrants.ReceivesCode(user, clock, SecondFactorPurpose.AccountDeletion);

        var result = await LoginAsync();

        result.IsSuccess.Should().BeTrue();
        var email = composer.Composed.Should().ContainSingle().Subject;
        email.Name.Should().Be(nameof(IAccountEmailComposer.LoginCode));
        user.LoginCode.Hash.Should()
            .Be(FakeOneTimeCodeHasher.HashOf(SecondFactorPurpose.Login, email.Code!));
    }

    [Fact]
    public async Task HandleAsyncOldCodeOutsideCooldownIssuesANewOne()
    {
        var user = Returns(
            NewUserWithLoginCode(clock, code: "654321", lastSentAt: clock.UtcNow.AddMinutes(-2))
        );

        var result = await LoginAsync();

        result.IsSuccess.Should().BeTrue();
        emailSender.Sent.Should().ContainSingle();
        user.LoginCode.Hash.Should()
            .NotBe(FakeOneTimeCodeHasher.HashOf(SecondFactorPurpose.Login, "654321"));
    }

    [Fact]
    public async Task HandleAsyncAuthenticatorUserOpensChallengeWithoutEmailingACode()
    {
        var user = Returns(NewUserWithAuthenticator("SECRET"));

        var result = await LoginAsync();

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(new LoginChallengeKey(user.Id, user.LoginChallenge.Id!.Value));
        emailSender.Sent.Should().BeEmpty();
        user.LoginCode.Hash.Should().BeNull();
    }

    [Fact]
    public async Task HandleAsyncLockedAccountAnswersLikeAWrongPasswordAndStillHashes()
    {
        var user = Returns(NewUser(passwordHash: "fake:password123"));
        Persisted.Overwrite(
            user,
            new { PasswordLockout = new { LockedUntil = clock.UtcNow.AddMinutes(10) } }
        );
        var before = hasher.VerifyCalls;

        var result = await LoginAsync();

        result.ShouldFail(ErrorKind.Unauthorized, ApplicationErrorCode.InvalidCredentials);
        hasher.VerifyCalls.Should().Be(before + 1);
        emailSender.Sent.Should().BeEmpty();
        await AssertNotSavedAsync();
    }

    [Fact]
    public async Task HandleAsyncLockedAccountWithAWrongPasswordAnswersTheSameWay()
    {
        var user = Returns(NewUser(passwordHash: "fake:password123"));
        Persisted.Overwrite(
            user,
            new { PasswordLockout = new { LockedUntil = clock.UtcNow.AddMinutes(10) } }
        );

        var correct = await LoginAsync();
        var wrong = await LoginAsync(password: "not-the-password");

        correct.Error.Should().BeEquivalentTo(wrong.Error);
        user.PasswordLockout.FailedAttempts.Should().Be(0);
        await AssertNotSavedAsync();
        await AssertAccountRowNeverLockedAsync();
        await users
            .DidNotReceiveWithAnyArgs()
            .LockPasswordStateAsync(default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task HandleAsyncLockExpiredOpensAChallengeForTheCorrectPassword()
    {
        var user = Returns(NewUser(passwordHash: "fake:password123"));
        Persisted.Overwrite(
            user,
            new { PasswordLockout = new { LockedUntil = clock.UtcNow.AddMinutes(-1) } }
        );

        var result = await LoginAsync();

        result.IsSuccess.Should().BeTrue();
        user.LoginChallenge.Id.Should().Be(result.Value.ChallengeId);
    }

    [Fact]
    public async Task HandleAsyncFifthWrongPasswordLocksTheAccountAndEmailsItsOwnerOnceCommitted()
    {
        var user = users.FindReturns(NewUser(passwordHash: "fake:password123"));

        for (var attempt = 0; attempt < PasswordLockoutOptions.DefaultMaxFailedAttempts; attempt++)
        {
            await LoginAsync(password: "not-the-password");
        }

        user.PasswordLockout.IsLocked(clock.UtcNow).Should().BeTrue();
        user.PasswordLockout.LockedUntil.Should().Be(clock.UtcNow.AddMinutes(15));
        emailSender.Sent.Should().BeEmpty("the owner is warned once the lock is committed");

        await events.PublishAsync(user);

        composer
            .Composed.Should()
            .Equal(
                new ComposedAccountEmail(
                    nameof(IAccountEmailComposer.SecurityAlert),
                    new EmailRecipient("ana@test.com", "Ana")
                )
                {
                    Change = AccountSecurityChange.CredentialLocked,
                    OccurredAt = clock.UtcNow,
                }
            );
        emailSender.Sent.Should().ContainSingle();
    }

    [Fact]
    public async Task HandleAsyncAcceptedPasswordStoresAFreshChallengeIdentifier()
    {
        var user = Returns(NewUser());

        var result = await LoginAsync();

        result.IsSuccess.Should().BeTrue();
        user.LoginChallenge.Id.Should().NotBeNull().And.NotBe(LoginChallengeId.From(Guid.Empty));
    }

    [Fact]
    public async Task HandleAsyncSecondPasswordStepRotatesTheChallengeIdentifier()
    {
        var user = Returns(NewUser());
        await LoginAsync();
        var first = user.LoginChallenge.Id;

        clock.UtcNow = clock.UtcNow.AddMinutes(2);
        await LoginAsync();

        first.Should().NotBeNull();
        user.LoginChallenge.Id.Should().NotBeNull();
        user.LoginChallenge.Id.Should().NotBe(first!.Value);
    }

    [Fact]
    public async Task HandleAsyncRefusedPasswordLeavesTheOpenChallengeUntouched()
    {
        var user = Returns(NewUser(passwordHash: "fake:correct"));
        var challengeId = LoginChallengeId.New();
        user.StartLoginChallenge(challengeId, clock.UtcNow);

        var result = await LoginAsync(password: "not-the-password");

        result.ShouldFail(ErrorKind.Unauthorized, ApplicationErrorCode.InvalidCredentials);
        user.LoginChallenge.Id.Should().Be(challengeId);
    }

    [Fact]
    public async Task HandleAsyncCorrectPasswordForgetsEarlierWrongAttempts()
    {
        var user = Returns(NewUser());
        Persisted.Overwrite(user, new { PasswordLockout = new { FailedAttempts = 3 } });

        var result = await LoginAsync();

        result.IsSuccess.Should().BeTrue();
        user.PasswordLockout.FailedAttempts.Should().Be(0);
        user.PasswordLockout.IsLocked(clock.UtcNow).Should().BeFalse();
    }

    [Fact]
    public async Task HandleAsyncSecondFactorLockedReturnsForbiddenWithoutEmailing()
    {
        var user = Returns(NewUser());
        Persisted.Overwrite(
            user,
            new { TwoFactorLockout = new { LockedUntil = clock.UtcNow.AddMinutes(5) } }
        );

        var result = await LoginAsync();

        result.ShouldFail(ErrorKind.Forbidden, DomainErrorCode.TwoFactorLocked);
        emailSender.Sent.Should().BeEmpty();
        await AssertNotSavedAsync();
    }

    [Fact]
    public async Task HandleAsyncLockExpiredOpensChallengeAgain()
    {
        var user = Returns(NewUser());
        Persisted.Overwrite(
            user,
            new { TwoFactorLockout = new { LockedUntil = clock.UtcNow.AddMinutes(-1) } }
        );

        var result = await LoginAsync();

        result.IsSuccess.Should().BeTrue();
        emailSender.Sent.Should().ContainSingle();
    }

    [Fact]
    public async Task HandleAsyncEmailQuotaDeniedReturnsConflictWithoutStoringACode()
    {
        emailSender.ThrowOnSend = new EmailRateLimitedException(EmailLimitScope.Recipient);
        var user = Returns(NewUser());

        var result = await LoginAsync();

        result.ShouldFail(ErrorKind.Conflict, ApplicationErrorCode.TwoFactorResendCooldownActive);
        user.LoginCode.Hash.Should().BeNull();
        await AssertNotSavedAsync();
    }

    [Fact]
    public async Task HandleAsyncEmailTransportFailsReturnsConflictWithoutStoringACode()
    {
        emailSender.ThrowOnSend = new InvalidOperationException("smtp down");
        var user = Returns(NewUser());

        var result = await LoginAsync();

        result.ShouldFail(ErrorKind.Conflict, ApplicationErrorCode.EmailSendFailed);
        user.LoginCode.Hash.Should().BeNull();
        await AssertNotSavedAsync();
    }

    [Fact]
    public async Task HandleAsyncEmailUserWithoutAddressReturnsConflict()
    {
        Returns(NewUser(email: null));

        var result = await LoginAsync("nobody@test.com");

        result.ShouldFail(ErrorKind.Conflict, DomainErrorCode.UserContactInfoRequired);
        await AssertNotSavedAsync();
    }

    private sealed class CountingPasswordHasher : IPasswordHasher
    {
        private readonly FakePasswordHasher inner = new();

        public int VerifyCalls { get; private set; }

        public string Hash(string password)
        {
            return inner.Hash(password);
        }

        public bool Verify(string password, string hash)
        {
            VerifyCalls++;
            return inner.Verify(password, hash);
        }
    }
}
