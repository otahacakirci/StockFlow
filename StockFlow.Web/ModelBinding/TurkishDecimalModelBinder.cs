using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace StockFlow.Web.ModelBinding;

/// <summary>
/// Virgüllü, en fazla iki ondalık basamaklı Türkçe decimal girdiyi bağlar. Hata mesajları alan adını model
/// metadata'sından (<c>[Display(Name = ...)]</c>) alır; böylece binder her decimal alanda kullanılabilir.
/// </summary>
public sealed class TurkishDecimalModelBinder : IModelBinder
{
    private static readonly CultureInfo TurkishCulture = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly Regex DecimalPattern = new(
        @"^-?\d+(?:,\d{1,2})?$",
        RegexOptions.CultureInvariant);

    public static string GetEmptyValueErrorMessage(string fieldName)
    {
        return $"{fieldName} alanı zorunludur.";
    }

    public static string GetInvalidFormatErrorMessage(string fieldName)
    {
        return $"{fieldName} alanını 19,34 biçiminde, virgülden sonra en fazla iki basamakla girin.";
    }

    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        ArgumentNullException.ThrowIfNull(bindingContext);

        var valueResult = bindingContext.ValueProvider.GetValue(bindingContext.ModelName);
        if (valueResult == ValueProviderResult.None)
        {
            return Task.CompletedTask;
        }

        bindingContext.ModelState.SetModelValue(bindingContext.ModelName, valueResult);

        var rawValue = valueResult.FirstValue?.Trim();
        if (string.IsNullOrEmpty(rawValue))
        {
            bindingContext.ModelState.TryAddModelError(
                bindingContext.ModelName,
                GetEmptyValueErrorMessage(bindingContext.ModelMetadata.GetDisplayName()));
            return Task.CompletedTask;
        }

        const NumberStyles allowedStyles =
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
        if (!DecimalPattern.IsMatch(rawValue)
            || !decimal.TryParse(rawValue, allowedStyles, TurkishCulture, out var value))
        {
            bindingContext.ModelState.TryAddModelError(
                bindingContext.ModelName,
                GetInvalidFormatErrorMessage(bindingContext.ModelMetadata.GetDisplayName()));
            return Task.CompletedTask;
        }

        bindingContext.Result = ModelBindingResult.Success(value);
        return Task.CompletedTask;
    }
}
