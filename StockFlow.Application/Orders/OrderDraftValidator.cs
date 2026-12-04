using StockFlow.Application.Common;
using StockFlow.Application.Customers;
using StockFlow.Application.Ports;
using StockFlow.Application.Products;
using StockFlow.Application.Suppliers;
using StockFlow.Domain;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.Orders;

/// <summary>
/// Draft oluşturma ve düzenleme isteğini doğrular ve Domain girdisine (taraf + satırlar) çözer. Önce veritabanına
/// gitmeden bütün biçim hatalarını, sonra bulunamayan taraf/ürün kayıtlarını birlikte döner (NFR-ERR-06, DEC-015); son
/// olarak Domain'in kalem/toplam kuralını değiştirmeyen sorgusuyla tipli ön kontrol yapar (DEC-018).
/// </summary>
internal sealed class OrderDraftValidator(
    IProductRepository products,
    ICustomerRepository customers,
    ISupplierRepository suppliers,
    IUserDirectory users)
{
    /// <summary>
    /// Yeni Draft isteğini oluşturan kullanıcıyla birlikte doğrular. Başarıda izlenen taraf ve ürünlerle kurulmuş Domain
    /// girdisini döner.
    /// </summary>
    public async Task<ServiceResult<ValidatedOrderDraft>> ValidateNewAsync(
        OrderDraftRequest? input,
        string createdByUserId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(createdByUserId))
        {
            return ServiceResult<ValidatedOrderDraft>.Failure(OrderServiceErrors.CreatorRequired());
        }

        return await users.ExistsAsync(createdByUserId, cancellationToken)
            ? await ValidateAsync(input, draft: null, cancellationToken)
            : ServiceResult<ValidatedOrderDraft>.Failure(OrderServiceErrors.UserNotFound());
    }

    /// <summary>
    /// Kilitli Draft'ın düzenleme isteğini doğrular; toplamı korunan kalemlerin fiyat snapshot'larıyla denetler.
    /// </summary>
    public Task<ServiceResult<ValidatedOrderDraft>> ValidateChangeAsync(
        OrderDraftRequest? input,
        Order draft,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(draft);
        return ValidateAsync(input, draft, cancellationToken);
    }

    /// <summary>
    /// Biçimi doğrulanmış isteğin artık bulunamayan taraf ve kalem ürünlerini ön kontrolle aynı hatalarla döner; hepsi
    /// varsa boş liste döner. Ön kontrolden sonra, kayıttan önce silinen başvurunun ürettiği kısıt yarışını rollback
    /// sonrasında tipli sonuca çevirmek için kullanılır (DEC-013, NFR-ERR-05).
    /// </summary>
    public async Task<IReadOnlyList<ServiceError>> FindMissingReferencesAsync(
        OrderDraftRequest input,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        return (await ResolveReferencesAsync(input, cancellationToken)).Errors;
    }

    private async Task<ServiceResult<ValidatedOrderDraft>> ValidateAsync(
        OrderDraftRequest? input,
        Order? draft,
        CancellationToken cancellationToken)
    {
        var shapeErrors = ValidateShape(input);
        if (shapeErrors.Count > 0)
        {
            return ServiceResult<ValidatedOrderDraft>.Failure(shapeErrors);
        }

        var request = input!;
        var (party, foundProducts, referenceErrors) = await ResolveReferencesAsync(request, cancellationToken);
        if (referenceErrors.Count > 0)
        {
            return ServiceResult<ValidatedOrderDraft>.Failure(referenceErrors);
        }

        var lines = request.Items
            .Select(item => new OrderLine(foundProducts[item.ProductId], item.Quantity))
            .ToList();
        var violation = draft is null ? Order.FindDraftViolation(lines) : draft.FindReplaceItemsViolation(lines);

        // Biçim ve durum ön kontrolleri diğer kuralları eledi; burada eşlenmeyen bir ihlal kalırsa Domain çağrısında
        // programlama hatası olarak fırlar (DEC-018).
        return violation switch
        {
            DomainRule.OrderTotalOutOfRange => ServiceResult<ValidatedOrderDraft>.Failure(Error(
                ServiceErrorCategory.Validation,
                OrderServiceErrorCodes.TotalOutOfRange,
                "Sipariş toplamı desteklenen tutar aralığını aşıyor.",
                nameof(OrderDraftRequest.Items))),
            DomainRule.OrderItemPriceInvalid => ServiceResult<ValidatedOrderDraft>.Failure(Error(
                ServiceErrorCategory.BusinessRule,
                ProductServiceErrorCodes.PriceInvalid,
                "Sipariş kalemlerinden en az birinin geçerli bir fiyatı bulunmuyor.",
                nameof(OrderDraftRequest.Items))),
            _ => ServiceResult<ValidatedOrderDraft>.Success(new ValidatedOrderDraft(party!, lines))
        };
    }

    // Biçimi geçerli isteğin taraf ve ürün kayıtlarını okur; bulunamayan bütün başvuruları birlikte raporlar (NFR-ERR-06).
    private async Task<ResolvedReferences> ResolveReferencesAsync(
        OrderDraftRequest request,
        CancellationToken cancellationToken)
    {
        var errors = new List<ServiceError>();
        var party = await FindPartyAsync(request, cancellationToken);
        if (party is null)
        {
            errors.Add(PartyNotFound(request));
        }

        var productIds = request.Items.Select(item => item.ProductId).ToList();
        var foundProducts = (await products.FindManyAsync(productIds, cancellationToken))
            .ToDictionary(product => product.Id);
        for (var index = 0; index < productIds.Count; index++)
        {
            if (!foundProducts.ContainsKey(productIds[index]))
            {
                errors.Add(Error(
                    ServiceErrorCategory.NotFound,
                    ProductServiceErrorCodes.ProductNotFound,
                    $"{index + 1}. sipariş kalemine ait ürün bulunamadı.",
                    ItemField(index, nameof(OrderItemRequest.ProductId))));
            }
        }

        return new ResolvedReferences(party, foundProducts, errors);
    }

    // Veritabanına gitmeden belirlenebilen bütün alan hatalarını birlikte toplar (NFR-ERR-06).
    private static List<ServiceError> ValidateShape(OrderDraftRequest? input)
    {
        if (input is null)
        {
            return [Error(ServiceErrorCategory.Validation, OrderServiceErrorCodes.InputRequired, "Sipariş bilgileri zorunludur.")];
        }

        var errors = new List<ServiceError>();
        if (!Enum.IsDefined(input.Type))
        {
            errors.Add(Error(
                ServiceErrorCategory.Validation,
                OrderServiceErrorCodes.InvalidOrderType,
                "Sipariş türü geçersizdir.",
                nameof(OrderDraftRequest.Type)));
        }
        else if (ValidatePartyShape(input) is { } partyError)
        {
            errors.Add(partyError);
        }

        AddItemShapeErrors(input.Items, errors);
        return errors;
    }

    private static ServiceError? ValidatePartyShape(OrderDraftRequest input)
    {
        if (input.Type == OrderType.Sale)
        {
            return input.CustomerId is null or <= 0 || input.SupplierId is not null
                ? Error(
                    ServiceErrorCategory.Validation,
                    OrderServiceErrorCodes.InvalidParty,
                    "Satış siparişi yalnızca geçerli bir müşteri içermelidir.",
                    nameof(OrderDraftRequest.CustomerId))
                : null;
        }

        return input.SupplierId is null or <= 0 || input.CustomerId is not null
            ? Error(
                ServiceErrorCategory.Validation,
                OrderServiceErrorCodes.InvalidParty,
                "Satın alma siparişi yalnızca geçerli bir tedarikçi içermelidir.",
                nameof(OrderDraftRequest.SupplierId))
            : null;
    }

    private static void AddItemShapeErrors(IReadOnlyList<OrderItemRequest>? items, List<ServiceError> errors)
    {
        if (items is null || items.Count == 0)
        {
            errors.Add(Error(
                ServiceErrorCategory.Validation,
                OrderServiceErrorCodes.ItemsRequired,
                "Sipariş en az bir kalem içermelidir.",
                nameof(OrderDraftRequest.Items)));
            return;
        }

        for (var index = 0; index < items.Count; index++)
        {
            if (items[index].ProductId <= 0)
            {
                errors.Add(Error(
                    ServiceErrorCategory.Validation,
                    OrderServiceErrorCodes.InvalidProduct,
                    $"{index + 1}. kalem için geçerli bir ürün seçilmelidir.",
                    ItemField(index, nameof(OrderItemRequest.ProductId))));
            }

            if (items[index].Quantity <= 0)
            {
                errors.Add(Error(
                    ServiceErrorCategory.Validation,
                    OrderServiceErrorCodes.InvalidQuantity,
                    $"{index + 1}. kalemin miktarı sıfırdan büyük olmalıdır.",
                    ItemField(index, nameof(OrderItemRequest.Quantity))));
            }
        }

        if (items.Where(item => item.ProductId > 0)
            .GroupBy(item => item.ProductId)
            .Any(group => group.Count() > 1))
        {
            errors.Add(Error(
                ServiceErrorCategory.Validation,
                OrderServiceErrorCodes.DuplicateProduct,
                "Aynı ürün siparişte birden fazla kalem olarak yer alamaz.",
                nameof(OrderDraftRequest.Items)));
        }
    }

    // Taraf alanlarının biçimi doğrulandıktan sonra kaydı okur; tür ile taraf eşleşmesini yapısal olarak koruyan
    // OrderParty değerini döner, kayıt yoksa null.
    private async Task<OrderParty?> FindPartyAsync(OrderDraftRequest input, CancellationToken cancellationToken)
    {
        if (input.Type == OrderType.Sale)
        {
            var customer = await customers.FindAsync(input.CustomerId!.Value, cancellationToken);
            return customer is null ? null : OrderParty.Sale(customer);
        }

        var supplier = await suppliers.FindAsync(input.SupplierId!.Value, cancellationToken);
        return supplier is null ? null : OrderParty.Purchase(supplier);
    }

    private static ServiceError PartyNotFound(OrderDraftRequest input)
    {
        return input.Type == OrderType.Sale
            ? Error(
                ServiceErrorCategory.NotFound,
                CustomerServiceErrorCodes.CustomerNotFound,
                "Sipariş için seçilen müşteri bulunamadı.",
                nameof(OrderDraftRequest.CustomerId))
            : Error(
                ServiceErrorCategory.NotFound,
                SupplierServiceErrorCodes.SupplierNotFound,
                "Sipariş için seçilen tedarikçi bulunamadı.",
                nameof(OrderDraftRequest.SupplierId));
    }

    private static string ItemField(int index, string propertyName)
    {
        return $"{nameof(OrderDraftRequest.Items)}[{index}].{propertyName}";
    }

    private static ServiceError Error(ServiceErrorCategory category, string code, string message, string? field = null)
    {
        return new ServiceError(category, code, message, field);
    }

    private sealed record ResolvedReferences(
        OrderParty? Party,
        IReadOnlyDictionary<int, Product> Products,
        IReadOnlyList<ServiceError> Errors);
}

/// <summary>Doğrulanmış Draft girdisi: izlenen tarafla kurulmuş <see cref="OrderParty"/> ve istek sırasıyla satırlar.</summary>
internal sealed record ValidatedOrderDraft(OrderParty Party, IReadOnlyList<OrderLine> Lines);
