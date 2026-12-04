using Microsoft.Extensions.Logging;
using StockFlow.Application.Common;
using StockFlow.Application.Ports;

namespace StockFlow.Application.Parties;

/// <summary>
/// Müşteri ve tedarikçinin ortak yazma akışı: doğrula → yükle → Domain davranışı → kalıcılaştır; sipariş geçmişi olan
/// taraf silinmez. Port çağrıları, Domain factory'leri, hata kodları, mesajlar ve kısıt eşlemesi türeyen Service'tedir;
/// bu sınıf bir repository değildir. Taraf adı ve iletişim verisi loglanmaz.
/// </summary>
internal abstract class PartyService<TParty, TResponse>(PartyDefinition definition, ILogger logger)
    where TParty : class
{
    public async Task<ServiceResult> DeleteAsync(
        int partyId,
        CancellationToken cancellationToken = default)
    {
        using var scope = BeginPartyScope(partyId);
        var party = await FindTrackedAsync(partyId, cancellationToken);
        if (party is null)
        {
            return ServiceResult.Failure(definition.NotFound);
        }

        if (await HasOrdersAsync(partyId, cancellationToken))
        {
            logger.LogWarning(
                "{PartyType} {PartyId} deletion rejected because order history exists.",
                definition.PartyType,
                partyId);
            return ServiceResult.Failure(definition.HasOrders);
        }

        Remove(party);
        var saveError = await TrackedPersistence.TrySaveChangesAsync(
            Changes,
            new ExpectedSaveFailures(new Dictionary<PersistenceConstraint, ServiceError>
            {
                [definition.OrderReference] = definition.HasOrders
            }),
            (exception, error) => logger.LogWarning(
                exception,
                "{PartyType} {PartyId} deletion rejected with error code {ErrorCode}.",
                definition.PartyType,
                partyId,
                error.Code),
            exception => LogPersistenceFailure(exception, "delete", partyId),
            cancellationToken);
        if (saveError is not null)
        {
            return ServiceResult.Failure(saveError);
        }

        logger.LogInformation("{PartyType} {PartyId} deleted.", definition.PartyType, partyId);
        return ServiceResult.Success();
    }

    protected abstract ITrackedChanges Changes { get; }

    /// <summary>Kaydı izlemeye alarak okur; yoksa <c>null</c> döner.</summary>
    protected abstract Task<TParty?> FindTrackedAsync(int partyId, CancellationToken cancellationToken);

    protected abstract Task<int> CountOrdersAsync(int partyId, CancellationToken cancellationToken);

    protected abstract Task<bool> HasOrdersAsync(int partyId, CancellationToken cancellationToken);

    protected abstract void Add(TParty party);

    protected abstract void Remove(TParty party);

    protected abstract int IdOf(TParty party);

    /// <summary>Doğrulanmış girdiyle Domain factory'sini çağırır.</summary>
    protected abstract TParty CreateEntity(PartyInput input);

    /// <summary>Doğrulanmış girdiyle Domain güncelleme davranışını çağırır.</summary>
    protected abstract void UpdateEntity(TParty party, PartyInput input);

    protected abstract TResponse ToResponse(TParty party, int orderCount);

    /// <param name="input">İstek yoksa <c>null</c>.</param>
    protected async Task<ServiceResult<TResponse>> CreatePartyAsync(
        PartyInput? input,
        CancellationToken cancellationToken)
    {
        var validation = Validate(input);
        if (!validation.IsSuccess)
        {
            return Rejected("create", validation.Errors, partyId: 0);
        }

        var party = CreateEntity(validation.Value!);
        Add(party);
        await PersistAsync("create", party, cancellationToken);

        using var scope = BeginPartyScope(IdOf(party));
        logger.LogInformation("{PartyType} {PartyId} created.", definition.PartyType, IdOf(party));
        return ServiceResult<TResponse>.Success(ToResponse(party, orderCount: 0));
    }

    /// <param name="partyId">Güncellenecek kayıt; yoksa girdi doğrulanmadan <c>NotFound</c> döner.</param>
    /// <param name="input">İstek yoksa <c>null</c>.</param>
    protected async Task<ServiceResult<TResponse>> UpdatePartyAsync(
        int partyId,
        PartyInput? input,
        CancellationToken cancellationToken)
    {
        using var scope = BeginPartyScope(partyId);
        var party = await FindTrackedAsync(partyId, cancellationToken);
        if (party is null)
        {
            return ServiceResult<TResponse>.Failure(definition.NotFound);
        }

        var validation = Validate(input);
        if (!validation.IsSuccess)
        {
            return Rejected("update", validation.Errors, partyId);
        }

        var orderCount = await CountOrdersAsync(partyId, cancellationToken);
        UpdateEntity(party, validation.Value!);
        await PersistAsync("update", party, cancellationToken);

        logger.LogInformation("{PartyType} {PartyId} updated.", definition.PartyType, partyId);
        return ServiceResult<TResponse>.Success(ToResponse(party, orderCount));
    }

    private ServiceResult<PartyInput> Validate(PartyInput? input)
    {
        return input is null
            ? ServiceResult<PartyInput>.Failure(definition.InputRequired)
            : PartyInputPolicy.ValidateAndNormalize(input, definition.NameRule, definition.ContactErrorCodes);
    }

    private ServiceResult<TResponse> Rejected(string operation, IReadOnlyList<ServiceError> errors, int partyId)
    {
        foreach (var error in errors)
        {
            logger.LogWarning(
                "{PartyType} operation {Operation} rejected with error code {ErrorCode} for party {PartyId}.",
                definition.PartyType,
                operation,
                error.Code,
                partyId);
        }

        return ServiceResult<TResponse>.Failure(errors);
    }

    private Task PersistAsync(string operation, TParty party, CancellationToken cancellationToken)
    {
        return TrackedPersistence.SaveChangesAsync(
            Changes,
            exception => LogPersistenceFailure(exception, operation, IdOf(party)),
            cancellationToken);
    }

    private void LogPersistenceFailure(Exception exception, string operation, int partyId)
    {
        logger.LogError(
            exception,
            "{PartyType} persistence operation {Operation} failed for party {PartyId}.",
            definition.PartyType,
            operation,
            partyId);
    }

    // Kayıtlar CustomerId / SupplierId alanıyla da sorgulanabilir kalır (NFR-LOG-01).
    private IDisposable? BeginPartyScope(int partyId)
    {
        return logger.BeginScope(new Dictionary<string, object> { [definition.IdLogProperty] = partyId });
    }
}

/// <summary>Bir taraf türünün ortak akışa verdiği kararlı sözleşme: log adları, kurallar ve beklenen hatalar.</summary>
internal sealed record PartyDefinition(
    string PartyType,
    string IdLogProperty,
    PartyNameRule NameRule,
    ContactInformationErrorCodes ContactErrorCodes,
    ServiceError InputRequired,
    ServiceError NotFound,
    ServiceError HasOrders,
    PersistenceConstraint OrderReference);
