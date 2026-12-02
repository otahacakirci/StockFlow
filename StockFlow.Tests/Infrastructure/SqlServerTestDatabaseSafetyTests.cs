using Microsoft.Data.SqlClient;

namespace StockFlow.Tests.Infrastructure;

public sealed class SqlServerTestDatabaseSafetyTests
{
    private const string ValidTestDatabaseName = "StockFlow_Tests_0123456789abcdef0123456789abcdef";
    private const string ContainerDataSource = "127.0.0.1,49153";

    [Fact]
    public void GenerateDatabaseName_WhenCalledTwice_ReturnsUniqueSafeNames()
    {
        var firstName = SqlServerTestDatabase.GenerateDatabaseName();
        var secondName = SqlServerTestDatabase.GenerateDatabaseName();

        Assert.NotEqual(firstName, secondName);
        AssertValidDatabaseName(firstName);
        AssertValidDatabaseName(secondName);
    }

    [Fact]
    public void ValidateTarget_WhenDevelopmentDatabaseIsProvided_RejectsTarget()
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            SqlServerTestDatabase.ValidateTarget(ContainerDataSource, ContainerDataSource, "StockFlow"));

        Assert.Contains("benzersiz StockFlow test veritabanlarında", exception.Message);
    }

    [Theory]
    [InlineData(@"(localdb)\MSSQLLocalDB")]
    [InlineData("sql.example.invalid")]
    [InlineData("127.0.0.1,1433")]
    public void ValidateTarget_WhenDataSourceIsNotTheTestContainer_RejectsTarget(string dataSource)
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            SqlServerTestDatabase.ValidateTarget(dataSource, ContainerDataSource, ValidTestDatabaseName));

        Assert.Contains("SQL Server test konteynerinde", exception.Message);
    }

    [Fact]
    public void ValidateTarget_WhenContainerTargetIsUnknown_RejectsTarget()
    {
        Assert.Throws<InvalidOperationException>(() =>
            SqlServerTestDatabase.ValidateTarget(ContainerDataSource, string.Empty, ValidTestDatabaseName));
    }

    [Fact]
    public void ValidateConnectionString_WhenContainerTestDatabaseIsTargeted_AcceptsTarget()
    {
        SqlServerTestDatabase.ValidateConnectionString(CreateConnectionString(), ContainerDataSource);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ValidateConnectionString_WhenPoolingOrIntegratedSecurityIsEnabled_RejectsConnection(
        bool pooling,
        bool integratedSecurity)
    {
        var connectionString = CreateConnectionString(pooling, integratedSecurity);

        Assert.Throws<InvalidOperationException>(() =>
            SqlServerTestDatabase.ValidateConnectionString(connectionString, ContainerDataSource));
    }

    private static string CreateConnectionString(bool pooling = false, bool integratedSecurity = false)
    {
        return new SqlConnectionStringBuilder
        {
            DataSource = ContainerDataSource,
            InitialCatalog = ValidTestDatabaseName,
            IntegratedSecurity = integratedSecurity,
            Pooling = pooling
        }.ConnectionString;
    }

    private static void AssertValidDatabaseName(string databaseName)
    {
        Assert.StartsWith(SqlServerTestDatabase.DatabaseNamePrefix, databaseName);
        Assert.True(Guid.TryParseExact(
            databaseName[SqlServerTestDatabase.DatabaseNamePrefix.Length..],
            "N",
            out _));
    }
}
