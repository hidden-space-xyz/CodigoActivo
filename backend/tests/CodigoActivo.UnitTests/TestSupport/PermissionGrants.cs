using CodigoActivo.Application.Abstractions.Persistence;
using CodigoActivo.Application.Abstractions.Security;
using CodigoActivo.Application.Accounts.SecondFactor;
using CodigoActivo.Domain.Users;
using NSubstitute;

namespace CodigoActivo.UnitTests.TestSupport;

public static class PermissionGrants
{
    public const string Code = "482913";

    public static PermissionGrantGuard Guard(
        IUserRepository users,
        ICurrentUser currentUser,
        IPasswordHasher hasher,
        IUnitOfWork uow,
        TestClock clock
    )
    {
        return new PermissionGrantGuard(
            users,
            currentUser,
            AccountLocks.Create(users, uow),
            PasswordGuards.Create(hasher, uow, clock, users: users, currentUser: currentUser),
            SecondFactorGuards.Create(
                uow,
                clock,
                Substitute.For<ITotpService>(),
                new TwoFactorOptions()
            ),
            clock
        );
    }

    public static void ReceivesCode(
        User account,
        TestClock clock,
        SecondFactorPurpose purpose = SecondFactorPurpose.PermissionGrant
    )
    {
        Persisted.Overwrite(
            account,
            new
            {
                LoginCode = new OneTimeCode(
                    FakeOneTimeCodeHasher.HashOf(purpose, Code),
                    clock.UtcNow.AddMinutes(5),
                    clock.UtcNow
                ),
            }
        );
    }
}
