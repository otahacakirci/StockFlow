namespace StockFlow.Web.ViewModels.Customers;

public sealed record CustomerEditPageViewModel(
    int Id,
    CustomerInputModel Input,
    string ReturnUrl);
