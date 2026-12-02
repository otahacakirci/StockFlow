using Microsoft.EntityFrameworkCore;

namespace StockFlow.Tests.Infrastructure;

public sealed class SqlServerTestDatabaseSmokeTests : SqlServerDatabaseTestBase
{
    [Fact]
    public async Task InitializeAsync_AppliesAllMigrationsWithoutPendingChanges()
    {
        await using var dbContext = CreateDbContext();

        var appliedMigrations = await dbContext.Database.GetAppliedMigrationsAsync();
        var pendingMigrations = await dbContext.Database.GetPendingMigrationsAsync();

        Assert.Contains("20260818105705_InitialDomainSchema", appliedMigrations);
        Assert.Contains("20260824065853_AddIdentitySchema", appliedMigrations);
        Assert.Empty(pendingMigrations);
    }

    [Fact]
    public async Task InitializeAsync_ConnectsToIsolatedContainerDatabaseNotLocalDb()
    {
        await using var dbContext = CreateDbContext();

        var databaseName = await dbContext.Database
            .SqlQueryRaw<string>("SELECT DB_NAME() AS [Value]")
            .SingleAsync();
        var engineEdition = await dbContext.Database
            .SqlQueryRaw<int>("SELECT CAST(SERVERPROPERTY('EngineEdition') AS int) AS [Value]")
            .SingleAsync();

        Assert.Equal(DatabaseName, databaseName);
        Assert.NotEqual(LocalDbEngineEdition, engineEdition);
    }

    private const int LocalDbEngineEdition = 4; // Express; LocalDB yalnız Express sürümüdür.
}
