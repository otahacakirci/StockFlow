using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StockFlow.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class ExpandStockMovementLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_StockMovements_Type_Valid",
                table: "StockMovements");

            migrationBuilder.AlterColumn<int>(
                name: "OrderId",
                table: "StockMovements",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockMovements_OrderReference_MatchesType",
                table: "StockMovements",
                sql: "([Type] IN (1, 2, 6, 7) AND [OrderId] IS NOT NULL) OR ([Type] IN (3, 4, 5, 8, 9) AND [OrderId] IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockMovements_Type_Valid",
                table: "StockMovements",
                sql: "[Type] BETWEEN 1 AND 9");

            // DEC-014 backfill: hareket net toplamı stoktan küçük olan her ürün için farkı tek bir
            // siparişsiz OpeningBalance (3) kaydıyla deftere işler. Net toplam stoğu aşıyorsa veri
            // elle incelenmelidir; migration THROW ile durur ve transaction geri alınır.
            migrationBuilder.Sql(
                """
                IF EXISTS (
                    SELECT 1
                    FROM [Products] AS [p]
                    CROSS APPLY (
                        SELECT COALESCE(SUM(CAST(
                            CASE WHEN [m].[Type] IN (1, 3, 4, 6, 8) THEN [m].[Quantity] ELSE -[m].[Quantity] END
                            AS bigint)), 0) AS [Net]
                        FROM [StockMovements] AS [m]
                        WHERE [m].[ProductId] = [p].[Id]) AS [ledger]
                    WHERE [ledger].[Net] > [p].[StockQuantity])
                    THROW 50001, N'Stok defteri geçişi durduruldu: en az bir ürünün hareket net toplamı mevcut stok miktarını aşıyor. Veriyi elle inceleyin.', 1;

                INSERT INTO [StockMovements] ([OrderId], [ProductId], [Type], [Quantity], [Description], [MovementDate])
                SELECT
                    NULL,
                    [p].[Id],
                    3,
                    CAST([p].[StockQuantity] - [ledger].[Net] AS int),
                    N'Defter geçişi: açılış bakiyesi.',
                    COALESCE([ledger].[FirstMovementDate], SYSUTCDATETIME())
                FROM [Products] AS [p]
                CROSS APPLY (
                    SELECT
                        COALESCE(SUM(CAST(
                            CASE WHEN [m].[Type] IN (1, 3, 4, 6, 8) THEN [m].[Quantity] ELSE -[m].[Quantity] END
                            AS bigint)), 0) AS [Net],
                        MIN([m].[MovementDate]) AS [FirstMovementDate]
                    FROM [StockMovements] AS [m]
                    WHERE [m].[ProductId] = [p].[Id]) AS [ledger]
                WHERE [p].[StockQuantity] > [ledger].[Net];
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Eski şema yalnız siparişe bağlı StockIn (1) / StockOut (2) taşır; siparişsiz veya yeni türlü
            // hareketler (açılış, düzeltme, iade, transfer) geri dönüşte silinir (DEC-014).
            migrationBuilder.Sql(
                "DELETE FROM [StockMovements] WHERE [OrderId] IS NULL OR [Type] NOT IN (1, 2);");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StockMovements_OrderReference_MatchesType",
                table: "StockMovements");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StockMovements_Type_Valid",
                table: "StockMovements");

            migrationBuilder.AlterColumn<int>(
                name: "OrderId",
                table: "StockMovements",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockMovements_Type_Valid",
                table: "StockMovements",
                sql: "[Type] IN (1, 2)");
        }
    }
}
