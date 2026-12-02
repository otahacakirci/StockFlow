using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

namespace StockFlow.Tests.Infrastructure;

/// <summary>
/// Test koşusu başına tek SQL Server konteyneri. İlk veritabanı testi konteyneri başlatır;
/// süreç sonunda Testcontainers kaynak temizleyicisi (Ryuk) konteyneri kaldırır.
/// Bağlantı bilgisi yalnızca bu konteynerden gelir; uygulama yapılandırması okunmaz.
/// </summary>
internal static class SqlServerTestContainer
{
    internal const string Image = "mcr.microsoft.com/mssql/server:2022-CU28-ubuntu-22.04";

    internal const string DockerUnavailableMessage =
        "İlişkisel testler Docker gerektirir; SQL Server test konteyneri başlatılamadı. "
        + "Docker Desktop/Engine'in çalıştığını ve Linux konteyner modunda olduğunu doğrulayın.";

    private static readonly Lazy<Task<ContainerTarget>> Target =
        new(StartAsync, LazyThreadSafetyMode.ExecutionAndPublication);

    internal static Task<ContainerTarget> GetTargetAsync()
    {
        return Target.Value;
    }

    private static async Task<ContainerTarget> StartAsync()
    {
        MsSqlContainer? container = null;

        try
        {
            container = new MsSqlBuilder(Image).Build();
            await container.StartAsync();
        }
        catch (Exception exception)
        {
            if (container is not null)
            {
                await container.DisposeAsync();
            }

            throw new InvalidOperationException(DockerUnavailableMessage, exception);
        }

        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
            container.DisposeAsync().AsTask().GetAwaiter().GetResult();

        var builder = new SqlConnectionStringBuilder(container.GetConnectionString());
        return new ContainerTarget(builder.DataSource, builder.ConnectionString);
    }

    internal sealed record ContainerTarget(string DataSource, string MasterConnectionString);
}
