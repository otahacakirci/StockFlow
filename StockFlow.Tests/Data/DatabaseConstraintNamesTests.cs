using System.Reflection;
using StockFlow.Application.Ports;
using StockFlow.Infrastructure.Data;

namespace StockFlow.Tests.Data;

/// <summary>
/// Use-case'lerin kullandığı <see cref="PersistenceConstraint"/> değerlerinin fiziksel kısıt adlarıyla birebir
/// eşlendiğini kanıtlar (DB'siz; adların şemada varlığı <see cref="SqlServerConstraintViolationTests"/> içindedir).
/// </summary>
public sealed class DatabaseConstraintNamesTests
{
    [Fact]
    public void ConstraintNames_MapOneToOneToPersistenceConstraints()
    {
        var names = typeof(DatabaseConstraintNames)
            .GetFields(BindingFlags.Static | BindingFlags.NonPublic)
            .Where(field => field.IsLiteral)
            .Select(field => (string)field.GetRawConstantValue()!)
            .ToList();
        Assert.NotEmpty(names);

        var mapped = names.Select(name => DatabaseConstraintNames.ToPersistenceConstraint(name)).ToList();

        Assert.DoesNotContain(null, mapped);
        Assert.Equal(Enum.GetValues<PersistenceConstraint>(), mapped.Select(value => value!.Value).Order());
    }

    [Theory]
    [InlineData("CK_Products_Price_Positive")]
    [InlineData("UX_Orders_OrderNumber")]
    [InlineData("ux_products_sku")]
    public void ConstraintNameOutsideTheList_IsNotRecognized(string constraintName)
    {
        Assert.Null(DatabaseConstraintNames.ToPersistenceConstraint(constraintName));
    }
}
