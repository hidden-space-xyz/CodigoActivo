using AwesomeAssertions;
using CodigoActivo.Application.Abstractions.Security;
using CodigoActivo.Application.Accounts.Commands;
using CodigoActivo.Application.Accounts.SecondFactor;
using CodigoActivo.Composition.Platform;
using CodigoActivo.Infrastructure.Communication;
using CodigoActivo.Infrastructure.DataHistory;
using CodigoActivo.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using Xunit;

namespace CodigoActivo.ArchitectureTests;

public sealed class DataProtectionConventionTests
{
    private static readonly Type[] Encryption =
    [
        typeof(IDataProtectionProvider),
        typeof(IDataProtector),
        typeof(ISecretProtector),
    ];

    private static readonly Type[] StoresWhatTheRotationReencrypts =
    [
        typeof(BeginAuthenticatorSetupCommandHandler),
        typeof(DataHistoryProtector),
        typeof(DataProtectionSecretProtector),
        typeof(EmailOutboxProtector),
    ];

    private static readonly Type[] StoresNothing =
    [
        typeof(AuthenticatorCodeVerifier),
        typeof(DataProtectionUnsubscribeTokens),
        typeof(PlatformRegistration),
    ];

    [Fact]
    public void EncryptionIsOnlyUsedByTheReviewedTypes()
    {
        var users = ProductionAssemblies
            .AllTypes.Where(type =>
                IlReferences
                    .TypesUsedBy(type)
                    .SelectMany(IlReferences.Expand)
                    .Any(Encryption.Contains)
            )
            .Select(IlReferences.OwnerOf)
            .Select(type => type.DeclaringType ?? type)
            .Where(type =>
                type != typeof(RootKeyDataProtectionProvider)
                && type != typeof(DataProtectionKeyRotation)
            )
            .Distinct();

        users
            .Should()
            .BeEquivalentTo(
                [.. StoresWhatTheRotationReencrypts, .. StoresNothing],
                "what a new type stores encrypted is lost in a rotation of DATA_PROTECTION_KEY "
                    + "unless DataProtectionKeyRotation encrypts it again"
            );
    }
}
