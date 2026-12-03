using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Data;
using StockFlow.Tests.Infrastructure;
using static StockFlow.Tests.Infrastructure.TestEntities;

namespace StockFlow.Tests.Data;

public sealed class SqlServerConstraintViolationTests : SqlServerDatabaseTestBase
{
    [Fact]
    public async Task FindConstraintName_ForUniqueIndexViolation_ReturnsIndexNameNotDuplicateValue()
    {
        // Yinelenen anahtar değeri kısıt adına benzese de ihlal edilen indeks seçilmelidir.
        const string misleadingSku = "FK_Orders_Customers_CustomerId";
        await SeedProductAsync(misleadingSku);

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => SeedProductAsync(misleadingSku));

        AssertSqlErrorNumber(exception, SqlServerConstraintViolation.DuplicateKeyIndexErrorNumber);
        Assert.Equal(
            DatabaseConstraintNames.ProductSkuUniqueIndex,
            SqlServerConstraintViolation.FindConstraintName(exception));
    }

    [Fact]
    public async Task FindConstraintName_ForUniqueConstraintViolation_ReturnsConstraintName()
    {
        await using var dbContext = CreateDbContext();
        await dbContext.Database.ExecuteSqlRawAsync(
            "CREATE TABLE [Probe] ([Value] int NOT NULL CONSTRAINT [UX_Probe_Value] UNIQUE)");

        var exception = await Assert.ThrowsAsync<SqlException>(() =>
            dbContext.Database.ExecuteSqlRawAsync("INSERT INTO [Probe] ([Value]) VALUES (1), (1)"));

        AssertSqlErrorNumber(exception, SqlServerConstraintViolation.DuplicateKeyConstraintErrorNumber);
        Assert.Equal("UX_Probe_Value", SqlServerConstraintViolation.FindConstraintName(exception));
    }

    [Fact]
    public async Task FindConstraintName_WithLocalizedServerMessages_ReturnsSameName()
    {
        const string sku = "LOCALIZED-SKU";
        await SeedProductAsync(sku);
        await using var dbContext = CreateDbContext();
        await dbContext.Database.OpenConnectionAsync();
        await dbContext.Database.ExecuteSqlRawAsync("SET LANGUAGE German");
        var categoryId = await dbContext.Categories.Select(category => category.Id).FirstAsync();
        dbContext.Products.Add(NewConstraintProduct(sku, categoryId));

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());

        var sqlException = Assert.IsType<SqlException>(exception.InnerException);
        Assert.DoesNotContain("Cannot insert", sqlException.Message, StringComparison.Ordinal);
        Assert.Equal(
            DatabaseConstraintNames.ProductSkuUniqueIndex,
            SqlServerConstraintViolation.FindConstraintName(exception));
    }

    [Fact]
    public async Task FindConstraintName_ForForeignKeyViolationOnDelete_ReturnsForeignKeyName()
    {
        await SeedProductAsync("DELETE-SKU");
        await using var dbContext = CreateDbContext();

        var exception = await Assert.ThrowsAsync<SqlException>(() =>
            dbContext.Categories.ExecuteDeleteAsync());

        AssertSqlErrorNumber(exception, SqlServerConstraintViolation.ConstraintConflictErrorNumber);
        Assert.Equal(
            DatabaseConstraintNames.ProductCategoryForeignKey,
            SqlServerConstraintViolation.FindConstraintName(exception));
    }

    [Fact]
    public async Task FindConstraintName_ForOtherSqlError_ReturnsNull()
    {
        await using var dbContext = CreateDbContext();

        var exception = await Assert.ThrowsAsync<SqlException>(() =>
            dbContext.Database.ExecuteSqlRawAsync("SELECT 1 / 0 AS [UX_Probe]"));

        Assert.Null(SqlServerConstraintViolation.FindConstraintName(exception));
    }

    [Fact]
    public void FindConstraintName_ForNonSqlException_ReturnsNull()
    {
        var exception = new InvalidOperationException(DatabaseConstraintNames.ProductSkuUniqueIndex);

        Assert.Null(SqlServerConstraintViolation.FindConstraintName(exception));
    }

    [Fact]
    public async Task DatabaseConstraintNames_ExistInMigratedSchema()
    {
        await using var dbContext = CreateDbContext();

        var schemaNames = await dbContext.Database
            .SqlQueryRaw<string>(
                "SELECT [name] AS [Value] FROM sys.foreign_keys " +
                "UNION SELECT [name] FROM sys.indexes WHERE [is_unique] = 1 AND [name] IS NOT NULL")
            .ToListAsync();

        Assert.All(
            new[]
            {
                DatabaseConstraintNames.ProductSkuUniqueIndex,
                DatabaseConstraintNames.ProductCategoryForeignKey,
                DatabaseConstraintNames.OrderCustomerForeignKey,
                DatabaseConstraintNames.OrderSupplierForeignKey,
                DatabaseConstraintNames.OrderItemProductForeignKey,
                DatabaseConstraintNames.StockMovementProductForeignKey
            },
            name => Assert.Contains(name, schemaNames));
    }

    private async Task SeedProductAsync(string sku)
    {
        await using var dbContext = CreateDbContext();
        dbContext.Products.Add(NewProduct(
            NewCategory("Constraint Category"),
            name: "Constraint Product",
            sku: sku,
            price: 1.00m));
        await dbContext.SaveChangesAsync();
    }

    private static Product NewConstraintProduct(string sku, int categoryId)
    {
        return NewProduct(categoryId, name: "Constraint Product", sku: sku, price: 1.00m);
    }

    private static void AssertSqlErrorNumber(Exception exception, int expectedNumber)
    {
        var sqlException = exception as SqlException ?? Assert.IsType<SqlException>(exception.InnerException);
        Assert.Contains(sqlException.Errors.Cast<SqlError>(), error => error.Number == expectedNumber);
    }
}
