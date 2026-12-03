namespace StockFlow.Domain;

/// <summary>
/// Bir entity metodu kendi değişmezini veya izinli durum geçişini ihlal edecek bir çağrıyı reddettiğinde fırlatılır
/// (DEC-018). Application Service'leri beklenen hataları bu çağrıdan önce tipli sonuçla döndürdüğünden normal akışta
/// oluşmaz; oluşursa programlama hatasıdır ve merkezi hata yönetimine yayılır.
/// </summary>
public sealed class DomainRuleViolationException : Exception
{
    public DomainRuleViolationException(DomainRule rule, string message)
        : base(message)
    {
        Rule = rule;
    }

    public DomainRule Rule { get; }
}
