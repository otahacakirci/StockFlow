using System.ComponentModel.DataAnnotations;
using StockFlow.Domain.Entities;

namespace StockFlow.Web.ViewModels.Categories;

public sealed class CategoryInputModel
{
    [Display(Name = "Kategori adı")]
    [Required(ErrorMessage = "Kategori adı zorunludur.")]
    [StringLength(Category.MaximumNameLength, ErrorMessage = "Kategori adı en fazla {1} karakter olabilir.")]
    public string Name { get; set; } = string.Empty;
}
