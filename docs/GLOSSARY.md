# StockFlow — Terim Sözlüğü (Türkçe Kavram → Kod)

**Kural:** Kod, dosya/dizin adları, tip/metot/değişken isimleri, veritabanı tablo ve sütunları, enum değerleri, hata kodları ve log alanları **İngilizce** yazılır. Kullanıcıya görünen bütün arayüz metinleri, doğrulama mesajları ve belgeler **Türkçe**dir. Yeni tip, enum, sütun veya hata kodu eklemeden önce bu dosyaya bak; yeni bir kavram eklediysen aynı değişiklikte buraya da ekle.

> **UI sızıntısı yasağı:** Enum değerleri (`PurchaseIn`, `Confirmed` …) ve sınıf adları (`OrderService` …) arayüzde gösterilmez; aşağıdaki "UI etiketi" sütunu kullanılır.

## 1. Temel Kavramlar

| Kavram (Türkçe) | Kod (İngilizce) | Not |
|---|---|---|
| Kategori | `Category` | Ürün gruplaması |
| Ürün | `Product` | `Name`, `Sku`, `Price`, `StockQuantity`, `MinimumStockQuantity` |
| Stok kodu | `Sku` | Benzersiz (`UX_Products_Sku`) |
| Mevcut stok | `StockQuantity` | ≥ 0; yalnız eşleşen hareketi de yazan `Product.AdjustStock` ile (bugün sipariş onayı) ve ürün oluşturmadaki açılış stoğuyla değişir |
| Minimum stok | `MinimumStockQuantity` | Düşük stok eşiği |
| Düşük stok | `StockQuantity <= MinimumStockQuantity` (`LowStockOnly` filtresi, `LowStockProductCount`) | Dashboard ve ürün filtresi |
| Müşteri | `Customer` | Sale siparişinin tarafı |
| Tedarikçi | `Supplier` (`CompanyName`) | Purchase siparişinin tarafı |
| Sipariş | `Order` (`OrderNumber`) | Sale veya Purchase |
| Sipariş no | `Order.OrderNumber` (`OrderNumberFormat`) | `SO-<UTC yıl>-<en az 5 haneli sıra>` / `PO-…`; UI etiketi "Sipariş no"; listede `SearchTerm` ile aranır |
| Sipariş numarası sayacı | `OrderNumberCounter` (`OrderNumberCounters`) | Tür + yıl başına `LastValue`; `SqlServerConcurrency.ReserveNextOrderNumberSequenceAsync` ile `UPDLOCK, HOLDLOCK` altında artar |
| Sipariş tarafı | `OrderParty` (`Sale(Customer)`, `Purchase(Supplier)`) | Siparişin türünü taraf belirler; Domain factory girdisi |
| Taraf (müşteri/tedarikçi ortak akışı) | `PartyService`, `PartyDefinition`, `PartyInput`, `PartyInputPolicy` | `StockFlow.Application/Parties`; log alanları `PartyType`, `PartyId` ve scope'ta `CustomerId` / `SupplierId` |
| Sipariş satırı (girdi) | `OrderLine(Product, Quantity)` | `Order.CreateDraft` / `ReplaceItems` girdisi; fiyat Domain'de `Product.Price`'tan alınır |
| Sipariş kalemi | `OrderItem` | `ProductId`, `Quantity`, `UnitPrice` |
| Fiyat snapshot'ı | `OrderItem.UnitPrice` | Kalem eklenirken `Product.Price` değerinin sunucu kopyası |
| Sipariş toplamı | `Order.TotalAmount` | Σ(Quantity × UnitPrice), sunucuda hesaplanır |
| Stok hareketi | `StockMovement` | Pozitif `Quantity`; yön `Type` ile; `OrderId` türe göre zorunlu veya boş |
| Açılış stoğu | `StockMovementType.OpeningBalance` | Ürün oluşturulurken başlangıç stoğu > 0 ise yazılan siparişsiz ilk hareket |
| Stok defteri değişmezi | `StockLedgerAssertions` (test) | Her ürün için Σ(giriş) − Σ(çıkış) = `Product.StockQuantity` |
| Atomik onay | `ConfirmDraftAsync` | Stok + hareket + durum tek transaction'da |
| Onay stok denetimi | `Order.FindConfirmationStockViolations` → `OrderStockViolation` | Entity değiştirmeden uygulanamayan kalemleri döner |
| Satır sürümü | `Product.RowVersion`, `Order.RowVersion` (`rowversion`) | EF Core concurrency token; her yazımda SQL Server değiştirir |
| Satır sürümü token'ı (form token'ı) | `RowVersionToken` (`Format` / `Matches`); `*InputModel.RowVersion`, `*Request.RowVersion`, `*Response.RowVersion` | Sayfanın açıldığı andaki sürümün base64 metni; eksik, bozuk veya bayat token `Conflict` (BR-CONC-07); UI'da gösterilmez, gizli alandır |
| Güncelleme kilidi | `IOrderRepository.LockForUpdateAsync` / `IProductRepository.LockForUpdateAsync` → `SqlServerConcurrency.LockOrderForUpdateAsync` / `LockProductsForUpdateAsync` | `UPDLOCK, ROWLOCK`; sıra Order → Product (artan `Id`); Draft oluşturma yalnız sipariş numarası sayacını kilitler |
| Eşzamanlılık çakışması | `SqlServerConcurrency.IsConcurrencyConflict` | RowVersion uyuşmazlığı veya SQL 1205 (deadlock kurbanı) |
| Kısıt ihlali | `SqlServerConstraintViolation.FindConstraintName` | SQL 2601/2627 (benzersizlik) ve 547 (kısıt çakışması); adlar `DatabaseConstraintNames` |
| Beklenen kayıt hataları | `ExpectedSaveFailures` | `PersistenceConstraint` → `ServiceError`; isteğe bağlı eşzamanlılık hatası |
| Beklenen kısıt yarışı (sipariş) | `ExpectedConstraintRace` | `OrderTransactionBoundary`'de rollback sonrası ön kontrolle aynı hataları üreten çözümleyici |
| Veritabanı kuralı (port dili) | `PersistenceConstraint` | Kısıt adı eşlemesi `DatabaseConstraintNames.ToPersistenceConstraint` |
| Oluşturan kullanıcı | `Order.CreatedByUserId` | `ApplicationUser` audit bağı |
| Zaman damgası (UTC) | `Order.OrderDate`, `StockMovement.MovementDate` (`datetime2`); çıktıda `OrderDateUtc`, `MovementDateUtc` (`DateTimeOffset`) | Çeviri ve yarı-açık gün sınırları `UtcDateTimePolicy`; UI saati "UTC" ekiyle gösterir |
| Kullanıcı | `ApplicationUser` | Identity kullanıcısı |

## 2. Enum'lar ve UI Etiketleri

### `OrderType`
Etiketler ve taraf etiketi `OrderTypeDisplay` (`GetLabel`, `GetPartyLabel`, `GetCssClass`) içindedir.

| Kod | Değer | UI etiketi | Taraf etiketi |
|---|---|---|---|
| `Sale` | 1 | Satış | Müşteri |
| `Purchase` | 2 | Satın alma | Tedarikçi |

### `OrderStatus`
Etiketler ve rozet sınıfı `OrderStatusDisplay` (`GetLabel`, `GetBadgeClass`) içindedir.

| Kod | Değer | UI etiketi | Not |
|---|---|---|---|
| `Draft` | 1 | Taslak | Stok etkisi yok; düzenlenebilir |
| `Confirmed` | 2 | Onaylandı | Terminal |
| `Cancelled` | 3 | İptal edildi | Terminal; hareket üretmez |

### `StockMovementType`
Değerler kalıcı sözleşmedir ([DEC-014](DECISIONS.md#dec-014--stok-hareket-defteri-opsiyonel-sipariş-bağı-genişletilmiş-türler-ve-açılış-bakiyesi-geçişi)); yön ve sipariş bağı `StockMovementTypeExtensions.IsInbound` / `RequiresOrder`, etiketler `StockMovementTypeDisplay` içindedir.

| Kod | Değer | UI etiketi | Yön | Sipariş bağı |
|---|---|---|---|---|
| `PurchaseIn` | 1 | Satın alma girişi | Giriş | Zorunlu |
| `SaleOut` | 2 | Satış çıkışı | Çıkış | Zorunlu |
| `OpeningBalance` | 3 | Açılış stoğu | Giriş | Yok |
| `AdjustmentIn` | 4 | Düzeltme girişi | Giriş | Yok |
| `AdjustmentOut` | 5 | Düzeltme çıkışı | Çıkış | Yok |
| `ReturnIn` | 6 | İade girişi | Giriş | Zorunlu |
| `ReturnOut` | 7 | İade çıkışı | Çıkış | Zorunlu |
| `TransferIn` | 8 | Transfer girişi | Giriş | Yok |
| `TransferOut` | 9 | Transfer çıkışı | Çıkış | Yok |

## 3. Roller

| Kavram | Kod | Kaynak |
|---|---|---|
| Yönetici | `Admin` | `StockFlow.Application/Security/AppRoles.cs` |
| Çalışan | `Employee` | `StockFlow.Application/Security/AppRoles.cs` |

## 4. Service Sözleşmesi ve Hatalar

| Kavram (Türkçe) | Kod | HTTP karşılığı (MVC) |
|---|---|---|
| Hizmet sonucu | `ServiceResult` / `ServiceResult<T>` | Başarısızlıkta `Errors` (aynı kategoride bir veya daha çok hata); `Error` ilk hata |
| Hizmet hatası | `ServiceError(Category, Code, Message, Field?)` | `Field`: girdi modeline göre alan yolu (ör. `Items[1].Quantity`); form alanı bilgisinin tek kaynağı |
| Sonuç → HTTP eşleyicisi | `AppControllerBase` (`MapResult`, `MapFailure`, `DeletionFailureAsync`, `RejectForm`) | Kayıt controller'larının ortak tabanı |
| Doğrulama hatası | `ServiceErrorCategory.Validation` | 400 + alan bazlı form hatası |
| Kayıt bulunamadı | `ServiceErrorCategory.NotFound` | 404 güvenli görünüm |
| İş kuralı ihlali | `ServiceErrorCategory.BusinessRule` | 409 güncel görünüm |
| Eşzamanlılık çakışması | `ServiceErrorCategory.Conflict` (`order.concurrency_conflict`, `product.concurrency_conflict`) | 409 güncel görünüm + yeniden deneme mesajı; asla 500 |
| Domain kural ihlali | `DomainRuleViolationException` (`Rule`: `DomainRule`, ör. `OrderNotDraft`, `ProductStockInsufficient`) | Beklenen sonuç değildir: Service tipli ön kontrolle önler; ulaşırsa merkezi middleware güvenli 500 gösterir ([DEC-018](DECISIONS.md#dec-018--domain-kural-ihlali-exceptionı-ve-service-ön-kontrolleri)) |
| Hata kodu kataloğu | `<Domain>ServiceErrorCodes` | Kararlı `domain.reason` biçimli kodlar (ör. `product.price_invalid`); her kod tek domain kataloğuna aittir |
| Sayfalama politikası | `ListPagingPolicy` | Varsayılan 20, en fazla 100 |
| Liste normalizasyonu | `ListQueryPolicy` | Arama terimi trim; tanımsız sıralama varsayılana, tanımsız filtre boşa düşer |
| İzlenen kalıcılaştırma | `TrackedPersistence` | Hata: log + tracker temizliği + yeniden fırlat; `TrySaveChangesAsync` beklenen hatada tipli `ServiceError` döner |
| Yazma portu | `I<Entity>Repository` (`ITrackedChanges`'ten türer) | `StockFlow.Application/Ports`; implementasyon `Infrastructure/Data/Repositories` |
| Okuma portu | `I<Entity>Queries` (`IDashboardQueries` dahil) | Normalize `<Entity>ListCriteria` alır, `PagedItems<T>` veya DTO döner; implementasyon `Infrastructure/Data/Queries` |
| Transaction portu | `ITransactionManager` / `IApplicationTransaction` | Sınır use-case'tedir |
| Kullanıcı varlığı portu | `IUserDirectory` | Implementasyon `Infrastructure/Identity/UserDirectory` |

## 5. DTO ve Ekran Modeli Adlandırması

| Kavram | Kod kalıbı |
|---|---|
| Form girdisi | `<Entity>InputModel` (Product'ta `ProductCreateInputModel` / `ProductUpdateInputModel`, siparişte `OrderDraftInputModel` + `OrderItemInputModel`; Draft onay/iptal/silme sayfasında `OrderDraftActionInputModel`) |
| Liste sorgusu | `<Entity>ListQueryModel` |
| Liste sonucu | `<Entity>ListViewModel` |
| Detay/satır çıktısı | `<Entity>ViewModel` |
| Açılır liste seçeneği | `<Entity>SelectionOptionViewModel` |
| Sıralama | `<Entity>SortOrder` enum'u (whitelist; `StockFlow.Application`) |
| Sayfa modeli | `<Entity><Page>PageViewModel` (ör. `ProductEditPageViewModel`) |
| Application girdisi | `<Entity>Request` (Product'ta `CreateProductRequest` / `UpdateProductRequest`, siparişte `OrderDraftRequest` + `OrderItemRequest`; Draft eylemlerinde `OrderDraftActionRequest`) |
| Application liste isteği | `<Entity>ListRequest` |
| Application çıktısı | `<Entity>Response`, `<Entity>ListResponse`, `<Entity>SelectionOptionResponse`; sipariş formu seçenekleri `OrderDraftFormOptionsResponse` |
| Eşleme | `StockFlow.Web/Mapping/<Entity>Mappings`: `ToRequest`, `ToViewModel`, `ToViewModels`, `ToInputModel` |
| Enum görünüm yardımcısı | `<Enum>Display` (`StockFlow.Web/ViewModels/<Domain>`) |
| 404 sayfa modeli | `NotFoundViewModel` (`AppControllerBase.NotFoundPage`) → `Views/Shared/NotFound.cshtml` |
| Sayfalama çubuğu | `PaginationViewComponent` (`<vc:pagination>`) + `PaginationViewModel` |
| Aktif menü bağlantısı | `ActiveNavTagHelper` (`active-nav`, `active-nav-match-action`) |

## 6. Yapılandırma Anahtarları

| Anahtar | Anlam |
|---|---|
| `ConnectionStrings:DefaultConnection` | SQL Server bağlantısı (yalnız User Secrets / ortam değişkeni) |
| `IdentitySeed:Admin:Email`, `IdentitySeed:Admin:Password` | Başlangıç Admin hesabı |
| `IdentitySeed:Employee:Email`, `IdentitySeed:Employee:Password` | Başlangıç Employee hesabı |
| `DemoData:Enabled` | Development demo seed bayrağı (varsayılan `false`) |
