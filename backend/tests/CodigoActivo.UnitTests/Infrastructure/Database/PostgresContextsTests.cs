using AwesomeAssertions;
using CodigoActivo.Infrastructure.Database.Context;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace CodigoActivo.UnitTests.Infrastructure.Database;

public sealed class PostgresContextsTests
{
    private const string ConnectionString = "Host=db;Database=codigoactivo;Maximum Pool Size=90";

    [Fact]
    public void UseReadDatabaseOpensConnectionsFromThePoolOfTheWriteContext()
    {
        using var write = WriteContext();
        using var read = ReadContext();

        read.Database.GetConnectionString().Should().Be(write.Database.GetConnectionString());
    }

    [Fact]
    public void UseWriteDatabasePreparesRepeatedStatementsWithinTheGivenPool()
    {
        using var write = WriteContext();

        var connection = new NpgsqlConnectionStringBuilder(write.Database.GetConnectionString());

        connection.MaxAutoPrepare.Should().Be(50);
        connection.MaxPoolSize.Should().Be(90);
        connection.Host.Should().Be("db");
    }

    private static CodigoActivoDbContext WriteContext()
    {
        var options = new DbContextOptionsBuilder<CodigoActivoDbContext>();
        options.UseWriteDatabase(ConnectionString);
        return new CodigoActivoDbContext(options.Options);
    }

    private static CodigoActivoReadDbContext ReadContext()
    {
        var options = new DbContextOptionsBuilder<CodigoActivoReadDbContext>();
        options.UseReadDatabase(ConnectionString);
        return new CodigoActivoReadDbContext(options.Options);
    }
}
