using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using StockFlow.Domain.Entities;
using StockFlow.Web.ModelBinding;

namespace StockFlow.Web.ViewModels.Products;

public sealed class ProductUpdateInputModel
{
    [Display(Name = "Ürün adı")]
    [Required(ErrorMessage = "Ürün adı zorunludur.")]
    [StringLength(Product.MaximumNameLength, ErrorMessage = "Ürün adı en fazla {1} karakter olabilir.")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "SKU")]
    [Required(ErrorMessage = "SKU zorunludur.")]
    [StringLength(Product.MaximumSkuLength, ErrorMessage = "SKU en fazla {1} karakter olabilir.")]
    public string Sku { get; set; } = string.Empty;

    [Display(Name = "Fiyat")]
    [ModelBinder(BinderType = typeof(TurkishDecimalModelBinder))]
    [Range(
        typeof(decimal),
        "0.01",
        "9999999999999999.99",
        ErrorMessage = "Fiyat sıfırdan büyük ve desteklenen tutar aralığında olmalıdır.",
        ParseLimitsInInvariantCulture = true)]
    public decimal Price { get; set; }

    [Display(Name = "Minimum stok miktarı")]
    [Range(0, int.MaxValue, ErrorMessage = "Minimum stok miktarı sıfır veya pozitif olmalıdır.")]
    public int MinimumStockQuantity { get; set; }

    [Display(Name = "Kategori")]
    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir kategori seçilmelidir.")]
    public int CategoryId { get; set; }

    /// <summary>
    /// Formun açıldığı andaki satır sürümü (gizli alan, DEC-019). Eksik veya bayat değer Service'te çakışmadır; bu yüzden
    /// zorunlu alan doğrulaması taşımaz.
    /// </summary>
    public string? RowVersion { get; set; }
}
