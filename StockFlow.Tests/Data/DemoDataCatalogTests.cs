using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Data;

namespace StockFlow.Tests.Data;

public sealed class DemoDataCatalogTests
{
    [Fact]
    public void Create_ReturnsDeterministicInternallyConsistentGraph()
    {
        var dataSet = DemoDataCatalog.Create("admin-user", "employee-user");

        Assert.Equal(DemoDataCatalog.ExpectedCategoryCount, dataSet.Categories.Count);
        Assert.Equal(DemoDataCatalog.ExpectedProductCount, dataSet.Products.Count);
        Assert.Equal(DemoDataCatalog.ExpectedCustomerCount, dataSet.Customers.Count);
        Assert.Equal(DemoDataCatalog.ExpectedSupplierCount, dataSet.Suppliers.Count);
        Assert.Equal(DemoDataCatalog.ExpectedOrderCount, dataSet.Orders.Count);
        Assert.Equal(
            DemoDataCatalog.ExpectedOrderItemCount,
            dataSet.Orders.Sum(order => order.Items.Count));
        Assert.Equal(
            DemoDataCatalog.ExpectedOrderStockMovementCount,
            dataSet.Orders.Sum(order => order.StockMovements.Count));
        Assert.Equal(
            DemoDataCatalog.ExpectedOpeningBalanceMovementCount,
            dataSet.Products.Sum(product => product.StockMovements.Count(
                movement => movement.Type == StockMovementType.OpeningBalance)));

        Assert.Equal(14, dataSet.Orders.Count(order => order.Type == OrderType.Sale));
        Assert.Equal(10, dataSet.Orders.Count(order => order.Type == OrderType.Purchase));
        Assert.Equal(12, dataSet.Orders.Count(order => order.Status == OrderStatus.Confirmed));
        Assert.Equal(7, dataSet.Orders.Count(order => order.Status == OrderStatus.Draft));
        Assert.Equal(5, dataSet.Orders.Count(order => order.Status == OrderStatus.Cancelled));
        Assert.Equal(
            DemoDataCatalog.ExpectedLowStockProductCount,
            dataSet.Products.Count(product =>
                product.StockQuantity <= product.MinimumStockQuantity));

        Assert.All(dataSet.Orders, order =>
        {
            Assert.Contains(order.CreatedByUserId, new[] { "admin-user", "employee-user" });
            Assert.Equal(
                order.Items.Sum(item => item.Quantity * item.UnitPrice),
                order.TotalAmount);

            if (order.Status == OrderStatus.Confirmed)
            {
                Assert.Equal(order.Items.Count, order.StockMovements.Count);
                var expectedMovementType = order.Type == OrderType.Purchase
                    ? StockMovementType.PurchaseIn
                    : StockMovementType.SaleOut;
                Assert.All(order.StockMovements, movement =>
                    Assert.Equal(expectedMovementType, movement.Type));
            }
            else
            {
                Assert.Empty(order.StockMovements);
            }
        });

        Assert.Equal(
            dataSet.Products.Count,
            dataSet.Products.Select(product => product.Sku).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(
            dataSet.Orders.Count,
            dataSet.Orders.Select(order => order.OrderNumber).Distinct(StringComparer.Ordinal).Count());

        // DEC-016: tür + yıl içinde tarih sırasıyla 1'den ardışık; sayaç son değeri tutar.
        foreach (var group in dataSet.Orders.GroupBy(order => (order.Type, order.OrderDate.Year)))
        {
            var expectedNumbers = Enumerable.Range(1, group.Count())
                .Select(sequence => OrderNumberFormat.Format(group.Key.Type, group.Key.Year, sequence));
            Assert.Equal(
                expectedNumbers,
                group.OrderBy(order => order.OrderDate).Select(order => order.OrderNumber));

            var counter = Assert.Single(
                dataSet.OrderNumberCounters,
                candidate => candidate.Type == group.Key.Type && candidate.Year == group.Key.Year);
            Assert.Equal(group.Count(), counter.LastValue);
        }

        Assert.Equal(2, dataSet.OrderNumberCounters.Count);
        Assert.All(
            dataSet.Orders.SelectMany(order => order.StockMovements),
            movement => Assert.StartsWith($"Sipariş {movement.Order!.OrderNumber}:", movement.Description));

        var openingStocks = DemoDataCatalog.GetOpeningStockQuantities();
        var firstOrderDate = dataSet.Orders.Min(order => order.OrderDate);
        // Product.AdjustStock her hareketi ürünün defterine ekler: sipariş hareketleri de kendi ürününde bulunur.
        Assert.All(
            dataSet.Orders.SelectMany(order => order.StockMovements),
            movement => Assert.Contains(movement, movement.Product.StockMovements));
        foreach (var product in dataSet.Products)
        {
            var opening = Assert.Single(
                product.StockMovements,
                movement => movement.Type == StockMovementType.OpeningBalance);
            Assert.Null(opening.Order);
            Assert.Equal(openingStocks[product.Sku], opening.Quantity);
            Assert.True(opening.MovementDate < firstOrderDate);

            // Defter değişmezi: açılış dahil hareketlerin işaretli toplamı nihai stoğa eşittir.
            var net = product.StockMovements.Sum(movement => movement.Type.SignedQuantity(movement.Quantity));
            Assert.Equal(product.StockQuantity, net);
        }
    }
}
