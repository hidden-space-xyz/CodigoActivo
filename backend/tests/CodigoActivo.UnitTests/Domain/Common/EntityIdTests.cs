using System.Reflection;
using AwesomeAssertions;
using CodigoActivo.Domain.Common;
using CodigoActivo.Domain.Users;
using Xunit;

namespace CodigoActivo.UnitTests.Domain.Common;

public sealed class EntityIdTests
{
    [Fact]
    public void NewAlwaysCreatesAVersion7IdentifierOfTheCurrentMillisecond()
    {
        var identifiers = typeof(UserId)
            .Assembly.GetTypes()
            .Where(type =>
                type.GetInterfaces()
                    .Any(contract =>
                        contract.IsGenericType
                        && contract.GetGenericTypeDefinition() == typeof(IEntityId<>)
                    )
            )
            .ToList();
        var before = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        var created = identifiers
            .Select(type =>
                (Guid)
                    type.GetProperty(nameof(UserId.Value))!
                        .GetValue(
                            type.GetMethod(
                                        nameof(UserId.New),
                                        BindingFlags.Public | BindingFlags.Static
                                    )!
                                .Invoke(null, null)
                        )!
            )
            .ToList();

        var after = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        identifiers.Should().HaveCountGreaterThan(10);
        created.Should().OnlyContain(id => id.Version == 7);
        created
            .Select(UnixMilliseconds)
            .Should()
            .OnlyContain(milliseconds => milliseconds >= before && milliseconds <= after);
    }

    private static long UnixMilliseconds(Guid id)
    {
        var bytes = id.ToByteArray(bigEndian: true);
        return ((long)bytes[0] << 40)
            | ((long)bytes[1] << 32)
            | ((long)bytes[2] << 24)
            | ((long)bytes[3] << 16)
            | ((long)bytes[4] << 8)
            | bytes[5];
    }
}
