namespace StockFlow.Tests.Infrastructure;

/// <summary>
/// Testlerde deterministik UTC zaman üreten sabit <see cref="TimeProvider"/>.
/// </summary>
internal sealed class TestTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow()
    {
        return utcNow;
    }
}
