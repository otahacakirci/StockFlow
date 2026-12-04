using System.ComponentModel.DataAnnotations;
using StockFlow.Domain.Entities;

namespace StockFlow.Web.ViewModels.Customers;

public sealed class CustomerInputModel
{
    [Display(Name = "Müşteri adı")]
    [Required(ErrorMessage = "Müşteri adı zorunludur.")]
    [StringLength(Customer.MaximumNameLength, ErrorMessage = "Müşteri adı en fazla {1} karakter olabilir.")]
    public string Name { get; set; } = string.Empty;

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
