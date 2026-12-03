using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Infrastructure.Data;

namespace StockFlow.Tests.Infrastructure;

internal sealed class SqlServerTestDatabase : IAsyncDisposable
{
    internal const string DatabaseNamePrefix = "StockFlow_Tests_";

    private string? _connectionString;
    private string? _expectedDataSource;
    private bool _initialized;
    private bool _disposed;

    private SqlServerTestDatabase(string databaseName)
    {
        ValidateDatabaseName(databaseName);
        DatabaseName = databaseName;
    }

    internal string DatabaseName { get; }

    internal string ConnectionString
    {
        get
        {
            ThrowIfDisposed();
            return GetSafeConnectionString();
        }
    }

    internal static SqlServerTestDatabase Create()
    {
        return new SqlServerTestDatabase(GenerateDatabaseName());
    }

    internal static string GenerateDatabaseName()
    {
        return $"{DatabaseNamePrefix}{Guid.NewGuid():N}";
    }

    internal static void ValidateTarget(string dataSource, string expectedDataSource, string databaseName)
    {
        if (string.IsNullOrWhiteSpace(expectedDataSource)
            || !string.Equals(dataSource, expectedDataSource, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Test veritabanı işlemi yalnızca bu test koşusunun SQL Server test konteynerinde çalışabilir.");
        }

        ValidateDatabaseName(databaseName);
    }

    internal static void ValidateConnectionString(string connectionString, string expectedDataSource)
    {
        var builder = new SqlConnectionStringBuilder(connectionString);
        ValidateTarget(builder.DataSource, expectedDataSource, builder.InitialCatalog);

        if (builder.IntegratedSecurity || builder.Pooling)
        {
            throw new InvalidOperationException(
                "Test veritabanı bağlantısı yalnızca konteynerin kendi kimliğini kullanmalı ve bağlantı havuzunu kapatmalıdır.");
        }
    }

    /// <summary>
    /// Veritabanına hiç bağlanmayan testler için: connection string içermeyen kayıt,
    /// konteyner başlatmaz ve bağlantı denemesinde açıkça başarısız olur.
    /// </summary>
    internal static void AddUninitializedDbContext(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer());
    }

    internal void AddDbContext(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        ThrowIfDisposed();
        var connectionString = GetSafeConnectionString();

        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseSqlServer(connectionString));
    }

    internal ApplicationDbContext CreateDbContext(params IInterceptor[] interceptors)
    {
        ThrowIfDisposed();
        return CreateDbContextCore(interceptors);
    }

    internal async Task InitializeAsync()
    {
        ThrowIfDisposed();

        if (_initialized)
        {
            return;
        }

        var target = await SqlServerTestContainer.GetTargetAsync();
        _expectedDataSource = target.DataSource;
        _connectionString = BuildConnectionString(target.MasterConnectionString, DatabaseName);
        GetSafeConnectionString();

        try
        {
            await using var dbContext = CreateDbContextCore();
            await dbContext.Database.MigrateAsync();
            _initialized = true;
        }
        catch (Exception initializationException)
        {
            var cleanupException = await TryDeleteDatabaseAsync();
            if (cleanupException is not null)
            {
                throw new AggregateException(
                    "SQL Server test veritabanı başlatılamadı ve güvenli temizlik tamamlanamadı.",
                    initializationException,
                    cleanupException);
            }

            if (initializationException is SqlException)
            {
                throw new InvalidOperationException(
                    "SQL Server test konteynerinde test veritabanı başlatılamadı.",
                    initializationException);
            }

            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            if (_connectionString is not null)
            {
                await DeleteDatabaseAsync();
            }
        }
        catch (SqlException exception)
        {
            throw new InvalidOperationException(
                "Geçici SQL Server test veritabanı güvenli biçimde silinemedi.",
                exception);
        }
        finally
        {
            _disposed = true;
        }
    }

    private static void ValidateDatabaseName(string databaseName)
    {
        if (!databaseName.StartsWith(DatabaseNamePrefix, StringComparison.Ordinal)
            || !Guid.TryParseExact(databaseName[DatabaseNamePrefix.Length..], "N", out _))
        {
            throw new InvalidOperationException(
                "Test veritabanı işlemi yalnızca benzersiz StockFlow test veritabanlarında çalışabilir.");
        }
    }

    private static string BuildConnectionString(string masterConnectionString, string databaseName)
    {
        return new SqlConnectionStringBuilder(masterConnectionString)
        {
            InitialCatalog = databaseName,
            TrustServerCertificate = true,
            Pooling = false,
            ConnectTimeout = 30,
            ApplicationName = "StockFlow.Tests"
        }.ConnectionString;
    }

    private string GetSafeConnectionString()
    {
        if (_connectionString is null || _expectedDataSource is null)
        {
            throw new InvalidOperationException(
                "Test veritabanı henüz başlatılmadı; önce InitializeAsync çağrılmalıdır.");
        }

        ValidateConnectionString(_connectionString, _expectedDataSource);
        return _connectionString;
    }

    private ApplicationDbContext CreateDbContextCore(params IInterceptor[] interceptors)
    {
        var optionsBuilder = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(GetSafeConnectionString());

        if (interceptors.Length > 0)
        {
            optionsBuilder.AddInterceptors(interceptors);
        }

        return new ApplicationDbContext(optionsBuilder.Options);
    }

    private async Task DeleteDatabaseAsync()
    {
        await using var dbContext = CreateDbContextCore();
        await dbContext.Database.EnsureDeletedAsync();
    }

    private async Task<Exception?> TryDeleteDatabaseAsync()
    {
        try
        {
            await DeleteDatabaseAsync();
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }
}
