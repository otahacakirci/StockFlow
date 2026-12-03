using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockFlow.Domain.Entities;

namespace StockFlow.Infrastructure.Data.Configurations;

public class OrderNumberCounterConfiguration : IEntityTypeConfiguration<OrderNumberCounter>
{
    public void Configure(EntityTypeBuilder<OrderNumberCounter> builder)
    {
        builder.ToTable("OrderNumberCounters", tableBuilder =>
        {
            tableBuilder.HasCheckConstraint("CK_OrderNumberCounters_Type_Valid", "[Type] IN (1, 2)");
            tableBuilder.HasCheckConstraint("CK_OrderNumberCounters_Year_Valid", "[Year] BETWEEN 2000 AND 9999");
            tableBuilder.HasCheckConstraint("CK_OrderNumberCounters_LastValue_Positive", "[LastValue] > 0");
        });

        // DEC-016: tür + UTC yıl başına tek sayaç; yeni yıl yeni satır, yani sıra yıllık sıfırlanır.
        builder.HasKey(counter => new { counter.Type, counter.Year })
            .HasName("PK_OrderNumberCounters");

        builder.Property(counter => counter.Type)
            .HasConversion<int>();
    }
}
