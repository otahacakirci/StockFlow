using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StockFlow.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class SequentialOrderNumbers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OrderNumberCounters",
                columns: table => new
                {
                    Type = table.Column<int>(type: "int", nullable: false),
                    Year = table.Column<int>(type: "int", nullable: false),
                    LastValue = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderNumberCounters", x => new { x.Type, x.Year });
                    table.CheckConstraint("CK_OrderNumberCounters_LastValue_Positive", "[LastValue] > 0");
                    table.CheckConstraint("CK_OrderNumberCounters_Type_Valid", "[Type] IN (1, 2)");
                    table.CheckConstraint("CK_OrderNumberCounters_Year_Valid", "[Year] BETWEEN 2000 AND 9999");
                });

            // DEC-016 backfill: mevcut siparişleri tür + UTC yıl içinde (OrderDate, Id) sırasıyla
            // SO-/PO-<yıl>-<5 hane> biçimine yeniden numaralandırır, sipariş hareketlerinin açıklamasındaki
            // eski numarayı yenisiyle değiştirir ve sayaçları her tür + yıl için son değerle tohumlar.
            // 99999'u aşan sıra 6+ haneye büyür. Eski numaralar geri getirilemez (Down sayaç tablosunu düşürür).
            migrationBuilder.Sql(
                """
                SELECT
                    [ranked].[Id],
                    [ranked].[OldNumber],
                    [ranked].[Type],
                    [ranked].[Year],
                    [ranked].[Sequence],
                    CAST(CONCAT(
                        CASE [ranked].[Type] WHEN 1 THEN N'SO' ELSE N'PO' END,
                        N'-',
                        [ranked].[Year],
                        N'-',
                        CASE WHEN [ranked].[Sequence] < 100000
                            THEN RIGHT(CONCAT(N'0000', [ranked].[Sequence]), 5)
                            ELSE CAST([ranked].[Sequence] AS nvarchar(20)) END) AS nvarchar(32)) AS [NewNumber]
                INTO #OrderNumberMap
                FROM (
                    SELECT
                        [o].[Id],
                        [o].[OrderNumber] AS [OldNumber],
                        [o].[Type],
                        YEAR([o].[OrderDate]) AS [Year],
                        ROW_NUMBER() OVER (
                            PARTITION BY [o].[Type], YEAR([o].[OrderDate])
                            ORDER BY [o].[OrderDate], [o].[Id]) AS [Sequence]
                    FROM [Orders] AS [o]) AS [ranked];

                UPDATE [m]
                SET [m].[Description] = REPLACE([m].[Description], [map].[OldNumber], [map].[NewNumber])
                FROM [StockMovements] AS [m]
                INNER JOIN #OrderNumberMap AS [map] ON [map].[Id] = [m].[OrderId];

                UPDATE [o]
                SET [o].[OrderNumber] = [map].[NewNumber]
                FROM [Orders] AS [o]
                INNER JOIN #OrderNumberMap AS [map] ON [map].[Id] = [o].[Id];

                INSERT INTO [OrderNumberCounters] ([Type], [Year], [LastValue])
                SELECT [Type], [Year], CAST(MAX([Sequence]) AS int)
                FROM #OrderNumberMap
                GROUP BY [Type], [Year];

                DROP TABLE #OrderNumberMap;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Sipariş numaraları yeni biçimde kalır; eski GUID değerleri saklanmadığı için geri getirilmez (DEC-016).
            migrationBuilder.DropTable(
                name: "OrderNumberCounters");
        }
    }
}
