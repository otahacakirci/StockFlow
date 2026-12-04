using System.ComponentModel.DataAnnotations;
using StockFlow.Domain.Entities;

namespace StockFlow.Web.ViewModels.Suppliers;

public sealed class SupplierInputModel
{
    [Display(Name = "Şirket adı")]
    [Required(ErrorMessage = "Şirket adı zorunludur.")]
    [StringLength(Supplier.MaximumCompanyNameLength, ErrorMessage = "Şirket adı en fazla {1} karakter olabilir.")]
    public string CompanyName { get; set; } = string.Empty;

    [Display(Name = "E-posta")]
    [StringLength(ContactInformationLimits.MaximumEmailLength, ErrorMessage = "E-posta adresi en fazla {1} karakter olabilir.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girilmelidir.")]
    public string? Email { get; set; }

    [Display(Name = "Telefon")]
    [StringLength(ContactInformationLimits.MaximumPhoneLength, ErrorMessage = "Telefon numarası en fazla {1} karakter olabilir.")]
    [Phone(ErrorMessage = "Geçerli bir telefon numarası girilmelidir.")]
    public string? Phone { get; set; }

    [Display(Name = "Adres")]
    [StringLength(ContactInformationLimits.MaximumAddressLength, ErrorMessage = "Adres en fazla {1} karakter olabilir.")]
    public string? Address { get; set; }
}
