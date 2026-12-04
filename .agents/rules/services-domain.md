---
trigger: glob
globs: "StockFlow.Domain/**, StockFlow.Application/**"
description: "Service katmanı ve domain: sipariş yaşam döngüsü, atomik onay, fiyat snapshot'ı, silme politikası, tipli hata sonuçları, sorgu ve logging kuralları."
---

# Service ve Domain Kuralları

## Sorumluluk (DESIGN §3.2)
- Invariant'lar, durum geçişleri, fiyat snapshot'ı, toplam ve stok/defter kuralı Domain entity metotlarındadır; Service girdi doğrulaması, yükleme, kilit/transaction ve kalıcılaştırmayı yönetir ([DEC-018](../../docs/DECISIONS.md)). Controller veya View'a iş kuralı taşıma.
- Entity'ler `private set`, gizli parametresiz kurucu ve salt-okunur koleksiyon taşır; durum yalnız factory/davranış metoduyla değişir (`Architecture/ArchitectureTests`). Yeni alan veya kural önce entity metoduna eklenir; Service entity alanı yazmaz.
- Domain ihlalde kararlı `DomainRule` kodlu `DomainRuleViolationException` fırlatır. Service aynı kuralın tipli ön kontrolünü korur, böylece normal akışta exception oluşmaz; Service bu exception'ı yakalayıp `ServiceResult`'a çevirmez. Ön kontrol için entity'nin değiştirmeyen sorgusu varsa onu kullan (`Product.CanAdjustStock`, `Order.FindDraftViolation` / `FindReplaceItemsViolation` / `FindConfirmationStockViolations`); kural aritmetiğini Service'te yeniden yazma. Sınırlar (`MonetaryAmount`, `Maximum*Length`, `ContactInformationLimits`) Domain'de tek kaynaktır; Service bunlara başvurur.
- Rol sınırı HTTP katmanının işidir; Service'e rol kontrolü ekleme (audit için kullanıcı kimliği parametre olarak alınabilir).
- Zaman için `DateTime.UtcNow` yerine enjekte edilen `TimeProvider` kullan; testler deterministik kalmalı.
- Proje sınırları (DEC-007, ARCH-04/05): `StockFlow.Domain` hiçbir pakete veya projeye bağlanmaz (veri anotasyonu dahil); `StockFlow.Application` MVC'ye, EF Core'a, Infrastructure'a ve Web'e bağlanmaz. Service'ler `StockFlow.Application/<Domain>/` altındadır; entity kuralını Domain'e ekle.
- Service sözleşmesi `*Request` / `*Response` DTO'larıdır (ARCH-08): MVC tipi, veri anotasyonu veya ViewModel girmez; girdi doğrulaması Service'te yapılır. Alana ait **her** hata (başvuru kaydı ve kısıt yarışı dahil) `Field` taşır; değer istek özelliğinin adıdır ve Web InputModel'inde aynı adla bulunur. Web alanı başka yerden çıkarmaz (NFR-ERR-07).
- Customer ve Supplier yazma akışı `Parties/PartyService` ile ortaktır (ad + iletişim: `PartyInputPolicy`); port çağrıları, Domain factory'leri, hata kodları, mesajlar ve kısıt eşlemesi kendi Service'indedir. Ortak akış repository'ye veya generic port'a dönüşmez.
- Veri erişimi yalnız `Ports/` altındaki aggregate'e özel arayüzlerledir (ARCH-09). Port'a yalnız use-case'in kullandığı işlemi ekle; generic repository, `IQueryable` sızdıran port veya genel unit of work ekleme.

## Sipariş yaşam döngüsü (DESIGN §5.4, §7)
- Yalnız `Draft → Confirmed` ve `Draft → Cancelled` geçişleri vardır. `Confirmed` ve `Cancelled` terminaldir: düzenleme, kalem değişikliği, yeniden onay, iptal ve silme Service'te kilit altında `BusinessRule` ile, entity'de `DomainRule.OrderNotDraft` ile reddedilir (BR-STATE-01/02, AC-04).
- Draft oluşturma/düzenleme stok veya `StockMovement` değiştirmez (FR-STOCK-01).
- Sale yalnız Customer, Purchase yalnız Supplier taşır (FR-ORD-04); en az bir kalem, her kalemde var olan Product ve pozitif miktar (FR-ORD-02/03).
- `UnitPrice` yalnızca sunucuda `Product.Price`'tan kopyalanır; mevcut Draft kalemlerinde önceki snapshot korunur. `TotalAmount` her yazımda yeniden hesaplanır (FR-ORD-05/06). Bunu `Order.CreateDraft` / `ReplaceItems` yapar; taraf `OrderParty.Sale/Purchase` ile verilir. `ReplaceItems`'ın döndürdüğü kaldırılan kalemler `IOrderRepository.RemoveItem` ile silinir (FK'lar Restrict).

## Atomik onay ve eşzamanlılık (DESIGN §7.1–§7.2, BR-ATOM-*, BR-CONC-*, DEC-008)
1. `ITransactionManager` ile transaction aç; siparişi `IOrderRepository.LockForUpdateAsync` ile kilitleyerek oku; var mı ve Draft mı? (Durum kontrolü kilit altında yapılır; `OrderTransactionBoundary.ExecuteOnLockedDraftAsync`.)
2. Kalemleri yükle; kalem ürünlerini `IProductRepository.LockForUpdateAsync` ile **artan `Id` sırasıyla** kilitle. Ürünleri kilitten önce izlemeye alan sorgu (`Include(Product)` vb.) yazma.
3. Kalıcı taslağı yeniden doğrulama: taraf, kalem, miktar ve fiyat snapshot'ı Draft yazılırken Domain invariant'larıyla ve şema kısıtlarıyla korunur.
4. `order.FindConfirmationStockViolations()` ile stok uygunluğunu **herhangi bir entity'yi değiştirmeden önce** denetle; Sale'de tek bir yetersiz kalem bütün işlemi reddeder ve her ihlalli kalem `OrderServiceErrors.FromStockViolation` ile raporlanır.
5. `order.Confirm(now)` çağır: Domain yeterliliği koruma olarak yeniden denetler, her kalem için `Product.AdjustStock` ile tek `PurchaseIn`/`SaleOut` yazar ve `Confirmed` yapar; ardından tek `SaveChangesAsync` + commit.
6. Herhangi bir hatada rollback; sipariş Draft, stoklar ve hareket geçmişi değişmemiş kalır. `ITrackedChanges.IsConcurrencyConflict` (RowVersion uyuşmazlığı, SQL 1205) → `Conflict`.
- **Form token'ı (DEC-019, BR-CONC-07):** Draft düzenleme ve eylem istekleri sayfanın açıldığı andaki `RowVersion` token'ını taşır (`OrderDraftRequest.RowVersion`, `OrderDraftActionRequest`); `OrderTransactionBoundary` onu kilit ve Draft kontrolünden sonra, işten önce `RowVersionToken.Matches` ile karşılaştırır (uyuşmazlık `order.concurrency_conflict`; terminal durum önce gelir). Başarılı Draft düzenlemesi `IOrderRepository.MarkUpdated` ile sipariş sürümünü her zaman ilerletir. Ürün güncellemesi token'ı girdi doğrulamasından önce karşılaştırır ve uyuşmazlıkta tracker'ı bırakır.
- Draft düzenleme, iptal ve silme de aynı sınırda önce sipariş satırını kilitler (`OrderTransactionBoundary.ExecuteOnLockedDraftAsync`); Draft girdisi `OrderDraftValidator` ile doğrulanır. Kilit sırası her akışta Order → Product (artan `Id`); Faz 3'te depo stokları ürünlerden sonra gelir.
- Sipariş numarası yalnız `CreateDraftAsync` transaction'ında `IOrderRepository.ReserveNextOrderNumberSequenceAsync` ile ayrılır ve `OrderNumberFormat` ile biçimlenir ([DEC-016](../../docs/DECISIONS.md)); numara elle üretilmez, sonradan değiştirilmez. Bu akış sayaç dışında kilit almaz; sayaç kilidini başka bir kilit akışının içine taşıma.
- Mevcut stok mutasyonu yalnızca bu akıştadır; yeni ürünün başlangıç stoğu ise `Product.Create` ile siparişsiz `OpeningBalance` olarak üretilir ve `ProductService.CreateAsync`'te ürünle aynı `SaveChangesAsync` içinde yazılır (stok 0 → hareket yok). Yeni bir stok değiştiren akış (düzeltme, iade, transfer) ancak Faz 3 kapısı açıldığında eklenir ve aynı atomiklik ve kilit sözleşmesine uyar.
- **Defter değişmezi (FR-STOCK-08, DEC-014):** `StockQuantity` yalnız `Product.AdjustStock` ile değişir; aynı çağrı eşleşen `StockMovement`'ı ürünün (ve varsa siparişin) defterine ekler, negatif stoğu ve `int` taşmasını reddeder; her ürün için işaretli net hareket = stok. Yön/sipariş bağı `StockMovementTypeExtensions`'tan okunur; türün sipariş bağı `CK_StockMovements_OrderReference_MatchesType` ile uyumlu olmalıdır.

## Silme politikası (DESIGN §6.3)
- Category: bağlı Product yoksa. Product: OrderItem ve StockMovement (`OpeningBalance` dahil) geçmişi yoksa. Customer/Supplier: bağlı Order yoksa. Order: yalnız Draft.
- Kural, UI'da gizlense bile silme anında yarış koşuluna karşı Service'te yeniden doğrulanır.

## Hata sonuçları (NFR-ERR-01…07)
- Beklenen hatalar exception değil, `ServiceResult.Failure(new ServiceError(category, code, message))` döner. Kategori: `Validation`, `NotFound`, `BusinessRule`, `Conflict` (yalnız eşzamanlılık çakışması: RowVersion uyuşmazlığı veya deadlock kurbanı; kilit sonrası görülen terminal durum ve stok yetersizliği `BusinessRule` kalır).
- `code` kararlı `domain.reason` biçimindedir ve yalnızca sahibi olan domain'in `*ServiceErrorCodes` kataloğunda tanımlanır (bkz. `ServiceErrorCodeOwnershipTests`). `message` güvenli Türkçe kullanıcı mesajıdır.
- Girdi doğrulaması ilk hatada durmaz: bütün alan hataları `Field` (`nameof` ile girdi modeli yolu) taşıyarak `ServiceResult.Failure(errors)` ile birlikte döner; bir sonuçtaki hatalar aynı kategoridedir ([DEC-015](../../docs/DECISIONS.md), NFR-ERR-06). Onay stok denetimi de bütün ihlalli kalemleri raporlar.
- Transaction dışı beklenmeyen kalıcılaştırma hataları `TrackedPersistence` ile loglanır, tracker temizlenir ve yeniden fırlatılır. `RowVersion` taşıyan entity'lerin (`Product`, `Order`) transaction dışı güncelleme/silmesi `TrackedPersistence.TrySaveChangesAsync` kullanır ve `ExpectedSaveFailures.ConcurrencyConflict` olarak domain'in `Conflict` hatasını verir.
- Ön kontrolü benzersiz indeks veya FK ile yarışabilen yazım/silme, ihlal edilen `PersistenceConstraint` değerini ön kontrolle aynı `ServiceError`'a `ExpectedSaveFailures` ile eşler ([DEC-013](../../docs/DECISIONS.md)). Kısıt adı ve `SqlException` Application'a girmez; eşlenmeyen hata yeniden fırlar. Sipariş transaction'ındaki yazım bunu `OrderTransactionBoundary`'ye verilen `ExpectedConstraintRace` ile yapar: hata, rollback sonrasında ön kontrolün yeniden çalıştırılmasıyla üretilir (ör. silinen kalem ürünü `Items[i].ProductId`); sabit bir "bir kalem" hatası yazma.

## Sorgular (FR-QUERY-01…05, FR-DASH-*)
- Sorgu Service'i isteği normalize edip (`ListQueryPolicy`: arama terimi, whitelist enum) `*ListCriteria` olarak sorgu port'una verir; iş kararı (tarih aralığı doğrulaması, düzenlenebilirlik) Service'te kalır.
- Başarısız olamayan salt-okunur sorgu (liste, seçim seçenekleri, dashboard) DTO'yu doğrudan döner; `ServiceResult` yalnız beklenen bir hatası olan işlemde kullanılır.
- Filtre, arama ve sıralama veritabanında uygulanır (implementasyon kuralları: `data-persistence.md`); sıralama whitelist `*SortOrder` enum'uyla seçilir.
- Sayfalama için `ListPagingPolicy` kullan (varsayılan 20, üst sınır 100); kendi sayfalama hesabını yazma.
- Zaman damgaları çıktı DTO'suna `DateTimeOffset` (`*Utc` alanı) olarak `UtcDateTimePolicy.FromStorage` ile geçer; ham `DateTime` taşınmaz. Tarih aralığı filtresi `StartInclusive` / `EndExclusive` ile yarı-açıktır (`>=` / `<`); `23:59:59…` üst sınırı yazma ([DEC-017](../../docs/DECISIONS.md)).
- Ortak iletişim alanı kuralları `ContactInformationPolicy`'dedir; Customer/Supplier'a özgü kurallar kendi Service'lerinde kalır.
- Bir ekranın birden çok seçim listesine ihtiyacı varsa sorgu Service'i tek DTO döner (`IOrderQueryService.GetDraftFormOptionsAsync`); controller'a bağımlılık ekleme.
- Düşük stok her yerde `StockQuantity <= MinimumStockQuantity`; satış toplamı yalnız Confirmed Sale.

## Logging (NFR-LOG-01, NFR-LOG-02)
- Structured logging kullan: `OrderId`, `ProductId`, `CategoryId` gibi sorgulanabilir alanlar; mesaj şablonu, string birleştirme değil.
- Parola, secret, connection string, e-posta, telefon, adres veya müşteri/tedarikçi adı loglanmaz.
