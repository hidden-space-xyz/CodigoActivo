using AwesomeAssertions;
using CodigoActivo.Infrastructure.Database.Context;
using CodigoActivo.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;
using static CodigoActivo.IntegrationTests.Infrastructure.TestCancellation;

namespace CodigoActivo.IntegrationTests.Database;

public sealed class PostgresContextsTests(PostgresDatabaseFixture postgres)
    : IClassFixture<PostgresDatabaseFixture>
{
    [Fact]
    public async Task ServerVersionAlwaysMatchesTheMajorTheContextsTranslateFor()
    {
        await using var db = postgres.CreateContext();
        await db.Database.OpenConnectionAsync(Ct);

        var server = ((NpgsqlConnection)db.Database.GetDbConnection()).PostgreSqlVersion;

        server.Major.Should().Be(PostgresContexts.ServerVersion.Major);
    }

    [Fact]
    public async Task UseReadDatabasePreparesAStatementTheConnectionRepeats()
    {
        await using var db = postgres.CreateReadContext();
        await db.Database.OpenConnectionAsync(Ct);

        for (var run = 0; run < 5; run++)
        {
            await db.Users.CountAsync(Ct);
        }

        var prepared = await db
            .Database.SqlQuery<string>(
                $"SELECT statement AS \"Value\" FROM pg_prepared_statements WHERE NOT from_sql"
            )
            .ToListAsync(Ct);
        prepared.Should().ContainSingle().Which.Should().Contain("FROM users");
    }
}
