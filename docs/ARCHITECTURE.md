# StockFlow — Mevcut Kod Mimarisi

Bu belge kod tabanının **şu anki gerçek yapısını**, modül sorumluluklarını ve dosya konumlarını özetler. Hedef davranış ve kapsam için [DESIGN.md](DESIGN.md), onaylı kararlar için [DECISIONS.md](DECISIONS.md), terim karşılıkları için [GLOSSARY.md](GLOSSARY.md) esas alınır. Bu belge ile kod çelişirse kod doğrudur; belge aynı değişiklikte düzeltilir.

## 1. Çözüm ve Araç Zinciri

- **Çözüm:** `StockFlow.slnx` → dört uygulama projesi ve tek test projesi ([DEC-007](DECISIONS.md#dec-007--yalın-4-projeli-modüler-monolit-ve-aggregatee-özel-portlar)). Proje referansları: Web → Application + Infrastructure; Infrastructure → Application + Domain; Application → Domain. Yön `StockFlow.Tests/Architecture` testleriyle de zorlanır (§3.5).

| Proje | SDK | Paketler / referanslar | Bugünkü içerik |
|---|---|---|---|
| `StockFlow.Domain` | `Microsoft.NET.Sdk` | Paket ve proje referansı yok | Davranış sahibi entity'ler, enum'lar, `DomainRule` / `DomainRuleViolationException`, `StockMovementTypeExtensions`, `OrderNumberFormat` (§3.4) |
| `StockFlow.Application` | `Microsoft.NET.Sdk` | Domain; `Microsoft.Extensions.DependencyInjection.Abstractions`, `Microsoft.Extensions.Logging.Abstractions` (10.0.11) | Use-case Service'leri, Request/Response DTO'ları, `Ports/` arayüzleri, `Common/` politikaları, `Security/AppRoles` (§3.2) |
| `StockFlow.Infrastructure` | `Microsoft.NET.Sdk` | Application, Domain; `Microsoft.AspNetCore.Identity.EntityFrameworkCore`, `Microsoft.EntityFrameworkCore.SqlServer`, `Microsoft.Extensions.Hosting.Abstractions` (10.0.11), `System.Security.Cryptography.Pkcs` 10.0.15 | `Data/` (DbContext, configuration, migration, seeder, port implementasyonları, SQL Server yardımcıları), `Identity/`, `Options/` (§3.3) |
| `StockFlow.Web` | `Microsoft.NET.Sdk.Web` | Application, Infrastructure; `Microsoft.EntityFrameworkCore.Design` 10.0.11 (`dotnet ef` başlangıç projesi) | Tek çalıştırılabilir host: `Program.cs` (composition root), Controllers, Views, ViewModels, Mapping, ModelBinding, Models, wwwroot (§3.1, §3.4); `UserSecretsId` burada |
| `StockFlow.Tests` | `Microsoft.NET.Sdk` | Dört uygulama projesi | xUnit testleri (§3.5) |

- **Platform:** `net10.0`, nullable reference types ve implicit usings açık. Web dışındaki projeler düz SDK kullandığı için `ILogger`/`IHostEnvironment` gibi tipler açık `using` ister.
- **İç tip erişimi:** `InternalsVisibleTo` öğeleri csproj'dadır ve Application, Infrastructure ile Web'de yalnız `StockFlow.Tests`'e verilir. Service'ler ve port implementasyonları `internal`'dır; Web onlara public sözleşmeler ve DI uzantılarıyla erişir.
- JWT, Swagger veya API paketi yoktur.
- **Test paketleri:** xUnit 2.9.3, `xunit.runner.visualstudio`, `Microsoft.AspNetCore.Mvc.Testing` 10.0.11, EF Core SQL Server 10.0.11, `Testcontainers.MsSql` 4.17.0, `NetArchTest.Rules` 1.3.2, `coverlet.collector`. İlişkisel testler çalışan Docker (Linux konteyner) gerektirir.
- **Yerel araç:** `.config/dotnet-tools.json` → `dotnet-ef` 10.0.11.
- **Depo betiği:** `scripts/validate-repository-hygiene.ps1` — staged (yoksa tracked) dosyalarda yasaklı yol (`bin/obj`, `.env`, sertifika, yerel DB, log) ve yüksek güvenli secret desenlerini arar.
- **CI:** `.github/workflows/ci.yml` — `main` push'u ve PR'larda `ubuntu-latest`, .NET 10 SDK (NuGet önbellekli); sırayla `dotnet restore`, `dotnet build --no-restore -warnaserror`, `dotnet test` (Testcontainers, TRX `test-results-trx` artefaktı), `dotnet format --verify-no-changes`, `pwsh` ile `validate-repository-hygiene.ps1`. Uyarı veya format sapması iş akışını kırar.
- **Komutlar:**

```powershell
dotnet restore StockFlow.slnx
dotnet build StockFlow.slnx --no-restore
dotnet test StockFlow.slnx --no-restore
dotnet format StockFlow.slnx --verify-no-changes --no-restore
dotnet ef database update --project StockFlow.Infrastructure/StockFlow.Infrastructure.csproj --startup-project StockFlow.Web/StockFlow.Web.csproj
dotnet run --project StockFlow.Web/StockFlow.Web.csproj --launch-profile https
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/validate-repository-hygiene.ps1
```

## 2. Başlangıç ve Pipeline (`StockFlow.Web/Program.cs`)

- `ApplicationDbContext`, `ConnectionStrings:DefaultConnection` değerini DbContext oluşturulurken çözer; değer yoksa açıklayıcı `InvalidOperationException` ile fail-fast olur. Değer User Secrets veya ortam değişkeninden gelir ([DEC-003](DECISIONS.md#dec-003--otomatik-migration-yok-ve-yapılandırmada-fail-fast)).
- Identity: `AddIdentity<ApplicationUser, IdentityRole>` (benzersiz e-posta zorunlu), cookie `.StockFlow.Auth` (HttpOnly, Secure, SameSite=Lax, 8 saat kayan süre), login `/Account/Login`, erişim reddi `/Account/AccessDenied`.
- Yetki: global fallback policy kimliği doğrulanmış kullanıcı ister; statik dosyalar ve login/hata uçları anonim.
- Kültür: yalnız `tr-TR` request/UI culture; sayı model binding mesajı Türkçe.
- Options: `IdentitySeedOptions` (`ValidateOnStart` + `IdentitySeedOptionsValidator`), `DemoDataOptions`.
- DI: `AddStockFlowPersistence()` (Infrastructure: repository ve sorgu port'ları, transaction ve kullanıcı portu, seeder'lar) ve `AddStockFlowApplication()` (Application: bütün Service'ler, `OrderDraftValidator` ve `OrderTransactionBoundary`) — hepsi `Scoped`; `TimeProvider.System` `Singleton`. `ApplicationDbContext` ve Identity kayıtları `Program.cs`'tedir.
- Açılışta `SeedStockFlowDataAsync()` sırayla `IdentityDataSeeder` ve `DemoDataSeeder` çalıştırır. **Migration otomatik uygulanmaz.**
- Development dışı ortamda `UseExceptionHandler("/Home/Error")` + HSTS; ardından request localization, HTTPS yönlendirme, routing, authentication, authorization, statik varlıklar ve varsayılan `{controller=Home}/{action=Index}/{id?}` route'u.
- `public partial class Program;` — `WebApplicationFactory` testleri için.

## 3. Modül Haritası

Namespace'ler proje ve klasör adını izler (ör. `StockFlow.Domain.Entities`, `StockFlow.Infrastructure.Data`, `StockFlow.Web.Controllers`).

### 3.1 `StockFlow.Web/Controllers/`
Hiçbir controller `ApplicationDbContext` veya Application port'u kullanmaz; InputModel/QueryModel'i `Mapping/` ile `*Request`'e, `*Response`'u ViewModel'e çevirir. Altı kayıt controller'ı `AppControllerBase`'den türer; ortak yardımcılar ve sonuç eşlemesi yalnız oradadır (NFR-ERR-07). Beklenen Service sonucu eşlemesi: `Validation` veya `Field` taşıyan ret → alan bazlı form hatası (hedef HTTP 400; bkz. §7), `NotFound` → domain'e uygun güvenli 404 görünümü, alanı olmayan `BusinessRule` → güncel onay/detay görünümüyle 409, `Conflict` (eşzamanlılık) → model düzeyi hata + güncel veriyle yeniden oluşturulan görünüm, 409 (form girdileri korunur; sipariş artık Draft değilse Details), beklenmeyen tipli sonuç → güvenli 500. Form ve onay görünümleri `result.Errors` içindeki bütün hataları `ModelState`'e yazar (alan anahtarı yalnız `ServiceError.Field`; boşsa model düzeyi). Gerçek exception'lar yakalanmaz, merkezi middleware'e yayılır. Mutasyonlar antiforgery korumalı POST; dönüş URL'leri yalnız yerel URL olarak kabul edilir.

| Dosya | Sorumluluk |
|---|---|
| `AppControllerBase.cs` | Soyut taban: `NotFoundView`, `UnexpectedFailure` (structured log + güvenli 500), `GetLocalReturnUrl`, `MapResult` / `MapFailure`, `DeletionFailureAsync` (`BusinessRule`/`Conflict` → onay sayfası 409), `IsFormError`, `AddFieldErrors` / `AddModelErrors`. Türeyen controller yalnız `NotFoundErrorCode` bildirir. |
| `AccountController.cs` | Login/logout (`lockoutOnFailure: true`, `Url.IsLocalUrl` kontrolü), erişim reddi sayfası. |
| `HomeController.cs` | Dashboard (`IDashboardService`, Admin/Employee), hata sayfası (`ErrorViewModel.For`). |
| `CategoriesController.cs` | Liste/detay Admin+Employee; create/edit/delete yalnız Admin. Bağlı ürünü olan kategoride silme 409. |
| `ProductsController.cs` | `IProductService` + kategori seçimleri için `ICategoryService`. Yazma uçları yalnız Admin. Edit POST modeli `StockQuantity` taşımaz. Create/Edit'te Service'in form hatası (`Validation`, silinmiş kategori) 400. |
| `CustomersController.cs` | Liste/detay/create/edit Admin+Employee; Delete GET/POST yalnız Admin. |
| `SuppliersController.cs` | Sınıf seviyesinde yalnız Admin. |
| `OrdersController.cs` | `IOrderQueryService` (form seçenekleri dahil) ve `IOrderService`. Liste (sipariş no araması dahil)/detay/Draft create-edit Admin+Employee; Confirm/Cancel/Delete GET (onay sayfası) ve POST yalnız Admin. Terminal durum yarışı güncel Details ile 409; eşzamanlılık çakışması sipariş hâlâ Draft ise aynı eylem görünümü, değilse Details ile 409. |
| `StockMovementsController.cs` | Yalnız `Index`/`Details` GET (Admin+Employee); `IStockMovementQueryService`. Ters tarih aralığı 400. |

### 3.2 `StockFlow.Application/`
Her domain klasörü `I<Name>Service`, `internal` `<Name>Service`, `<Name>ServiceErrorCodes`, `<Name>SortOrder` ve `*Request` / `*Response` DTO'larını içerir. DTO'lar MVC tipi veya veri anotasyonu taşımaz; liste istekleri `init` özellikli record'lardır ve özellik adları Web InputModel'leriyle aynıdır (`ServiceError.Field` sözleşmesi). Application EF Core'a bağlanmaz. Category, Product, Customer, Supplier ve sipariş taslağı doğrulamaları bütün alan hatalarını tek sonuçta döner.

| Dosya / klasör | Sorumluluk |
|---|---|
| `Common/ServiceResult.cs`, `ServiceError.cs`, `ServiceErrorCategory.cs`, `ServiceErrorList.cs` | Tipli sonuç: `ServiceResult` / `ServiceResult<T>` (`Success`, `Failure(ServiceError)`, `Failure(IReadOnlyList<ServiceError>)`); `Errors` listesi, `Error` = ilk hata; `ServiceError` isteğe bağlı `Field` taşır; `ServiceErrorList` listenin boş olmamasını ve tek kategoriyi zorlar ([DEC-015](DECISIONS.md#dec-015--çoklu-servicehata-sonucu-ve-bütün-formlarda-alan-hatalarının-biriktirilmesi)). Kategori `Validation = 1`, `NotFound = 2`, `BusinessRule = 3`, `Conflict = 4` (yalnız eşzamanlılık çakışması). |
| `Parties/` | `PartyService<TParty,TResponse>` (`internal` soyut: müşteri/tedarikçi create/update/delete orkestrasyonu ve loglama; repository değildir), `PartyDefinition`, `PartyInputPolicy` (ad + iletişim; `ContactInformationPolicy` üzerine). |
| `Ports/` | Aggregate'e özel yazma port'ları (`ICategoryRepository`, `IProductRepository`, `ICustomerRepository`, `ISupplierRepository`, `IOrderRepository`; hepsi `ITrackedChanges`: kaydet, bırak, çakışma/kısıt sınıflandırma; `IProductRepository.FindManyAsync` taslak fiyatları için izlenen ürünleri kilitsiz yükler, `IOrderRepository.RemoveItem` `ReplaceItems`'ın kaldırdığı kalemleri siler), okuma port'ları (`I*Queries` + normalize `*ListCriteria`, `PagedItems<T>`), `ITransactionManager` / `IApplicationTransaction`, `IUserDirectory`, `PersistenceConstraint` ([DEC-007](DECISIONS.md#dec-007--yalın-4-projeli-modüler-monolit-ve-aggregatee-özel-portlar)). |
| `DependencyInjection.cs` | `AddStockFlowApplication()`: Service kayıtları. |
| `Common/TrackedPersistence.cs` | Transaction dışı kayıt hatasında domain'e özgü structured log, `ITrackedChanges.DiscardChanges` ve yeniden fırlatma. `TrySaveChangesAsync` beklenen hatayı (`ExpectedSaveFailures`) uyarı olarak loglar, değişiklikleri bırakır ve tipli `ServiceError` döner (başarıda `null`). |
| `Common/ExpectedSaveFailures.cs` | İşlem başına beklenen kalıcılaştırma hataları: `PersistenceConstraint` → `ServiceError` sözlüğü ve isteğe bağlı eşzamanlılık `Conflict` hatası ([DEC-013](DECISIONS.md#dec-013--sql-kısıt-ihlallerinin-tipli-sonuca-eşlenmesi)). |
| `Common/ListPagingPolicy.cs` | Ortak sayfalama: varsayılan 20, üst sınır 100, toplam sayfa, taşan sayfayı son sayfaya çekme. |
| `Common/UtcDateTimePolicy.cs` | Saklanan `datetime2` UTC değerinin çıktı `DateTimeOffset`'ine çevrilmesi (`FromStorage`; sorgu implementasyonları kullanır) ve yarı-açık UTC gün sınırları (`StartInclusive`, `EndExclusive`; `DateOnly.MaxValue`'da üst sınır yok) ([DEC-017](DECISIONS.md#dec-017--utc-zaman-damgaları-datetime2-saklama-ve-datetimeoffset-çıktı)). |
| `Common/ContactInformationPolicy.cs` | Customer/Supplier ortak e-posta/telefon/adres trim, boş→`null`, uzunluk ve biçim politikası (`internal`); alan başına bir hatayı birlikte döner. |
| `Common/ListQueryPolicy.cs` | Liste isteklerinin ortak arama terimi trim'i ve whitelist sıralama/filtre enum normalizasyonu (`internal`). |
| `Categories/` | Ad doğrulama/trim, arama, whitelist sıralama, sayfalama, bağlı ürün sayısı, `Id`/`Name` seçim projection'ı; ürünü varsa silme `BusinessRule` (yarışta FK ihlali de aynı sonuç). Ad benzersiz değildir. |
| `Products/` | Ad/SKU arama, kategori ve düşük stok filtresi, sıralama, sayfalama; create (`Product.Create`; başlangıç stoğu > 0 ise aynı `SaveChangesAsync`'te siparişsiz `OpeningBalance` hareketi, `TimeProvider` tarihiyle; açılış hareketli ürün `CanDelete=false`) / update (`Product.UpdateDetails`; stok ve geçmiş snapshot'lar korunur); ad/SKU uzunluğu ve fiyat sınırı Domain sabitlerinden (`Product.Maximum*Length`, `MonetaryAmount`); SKU benzersizliği sorgu + `UX_Products_Sku` (`PersistenceConstraint.ProductSkuUnique`); OrderItem/StockMovement geçmişi varsa silme `BusinessRule`; create/update/delete `TrySaveChangesAsync` ile: SKU ve kategori/geçmiş kısıt yarışları ön kontrolle aynı hatayı, update/delete'te `RowVersion` uyuşmazlığı `Conflict` üretir. `UpdateAsync` değersiz `ServiceResult` döner ve geçmiş sorgusu atmaz. |
| `Customers/`, `Suppliers/` | Ad/şirket adı + iletişim araması, sıralama, sayfalama ve sipariş sayılı detay; yazma akışı `PartyService`'ten gelir, kurallar, hata kodları/mesajları, port çağrıları ve `Create` / `Update` Domain metotları buradadır; sipariş geçmişi varsa silme `BusinessRule` (yarışta FK ihlali de aynı sonuç). Kişisel/iletişim verisi loglanmaz. |
| `Orders/OrderService.cs` | Draft yaşam döngüsünün ince orkestrasyonu (~230 satır): doğrula → yükle/kilitle → Domain davranışı → kalıcılaştır. `CreateDraftAsync` (`OrderDraftValidator.ValidateNewAsync`, ardından açık transaction içinde `IOrderRepository.ReserveNextOrderNumberSequenceAsync` ile tür + UTC yıl sayacından `SO-`/`PO-<yıl>-<sıra>` numarası ve `Order.CreateDraft`; kayıt hatasında sayaç da geri alınır), `UpdateDraftAsync` (kilitli taslakta `ValidateChangeAsync`, `ChangeParty` + `ReplaceItems`, çıkan kalemler `RemoveItem`), `ConfirmDraftAsync` (kalem ürünleri artan `Id` sırasıyla `UPDLOCK` altında; `Order.FindConfirmationStockViolations()` boş değilse her ihlal için tipli `BusinessRule`, değilse `Order.Confirm` + tek `SaveChangesAsync`), `CancelDraftAsync` (`Order.Cancel`), `DeleteDraftAsync` (hareket geçmişi savunma kontrolü + `Order.EnsureDeletable`). Fiyat snapshot'ı, toplam ve stok kuralı Domain'dedir; kalıcı taslak onayda yeniden doğrulanmaz. Veriye yalnız port'larla erişir. |
| `Orders/OrderDraftValidator.cs` | Draft isteğini doğrulayıp `ValidatedOrderDraft` (`OrderParty` + `OrderLine`'lar) üretir: oluşturan kullanıcı (yalnız create), önce bütün biçim hataları (tür, taraf, kalem satırları), sonra bulunamayan taraf/ürün kayıtları birlikte (DEC-015); son olarak `Order.FindDraftViolation` / `FindReplaceItemsViolation` ile toplam taşması `Validation` (`order.total_out_of_range`), geçersiz fiyat `BusinessRule`. |
| `Orders/OrderTransactionBoundary.cs` | Siparişe özel transaction sınırı (generic unit of work değildir): `ExecuteOnLockedDraftAsync` siparişi `LockForUpdateAsync` ile kilitler, yok/Draft değil durumunu kilit altında tipli hataya çevirir, iş hata dönerse rollback + `DiscardChanges`, dönmezse tek `SaveChangesAsync` + commit yapar; RowVersion uyuşmazlığı/SQL 1205 rollback + `Conflict` (`order.concurrency_conflict`), iptal ve beklenmeyen hata rollback + log + yeniden fırlatma. `ExecuteAsync` create akışının sayaç + kayıt transaction'ıdır. |
| `Orders/OrderServiceErrors.cs` | Sipariş yazma hatalarının kod/kategori/Türkçe mesaj fabrikası; `FromStockViolation` her ihlalli kalemi ürün adı, SKU, istenen ve mevcut miktarla `stock.insufficient` veya `stock.quantity_out_of_range` olarak anlatır (FR-STOCK-04). |
| `Orders/OrderQueryService.cs` | Liste isteğini normalize eder (`ListQueryPolicy`, sayfalama), `IOrderQueries` sonucunu döner; terminal siparişte edit sorgusu `BusinessRule`; `GetDraftFormOptionsAsync` müşteri/tedarikçi/ürün sorgu port'larından `OrderDraftFormOptionsResponse` üretir. |
| `Orders/OrderMutationResult.cs` | Başarılı mutasyon sonucu: `OrderId`, `OrderNumber`, nihai `Status`, `TotalAmount`. |
| `StockMovements/StockMovementQueryService.cs` | Filtreleri normalize eder, ters tarih aralığında `Validation` döner, gün filtrelerini yarı-açık UTC sınırlarına (`>= başlangıç`, `< bitiş + 1 gün`) çevirip `IStockMovementQueries`'e verir. |
| `Dashboard/DashboardService.cs` | `IDashboardQueries`'ten metrikleri ve son 5 siparişi alır. |

### 3.3 `StockFlow.Infrastructure/`

| Dosya | Sorumluluk |
|---|---|
| `Data/ApplicationDbContext.cs` | `IdentityDbContext<ApplicationUser>`; 8 domain `DbSet`'i (`OrderNumberCounters` dahil), configuration'ları kendi assembly'sinden uygular (configuration'lar DbContext ile aynı projede kalmalıdır). |
| `Identity/ApplicationUser.cs`, `Identity/UserDirectory.cs` | `IdentityUser` türevi; domain navigasyonu yoktur (`Orders.CreatedByUserId` FK'sı `OrderConfiguration`'da navigasyonsuz eşlenir). `UserDirectory` `IUserDirectory` implementasyonudur. |
| `Options/` | `IdentitySeedOptions` (+ validator: dört değer zorunlu, iki e-posta farklı), `DemoDataOptions`. |
| `Data/Configurations/*Configuration.cs` | Fluent API: uzunluklar, `decimal(18,2)`, enum saklama, FK'lar, `Restrict`, indeksler, CHECK constraint'leri (bkz. §4). |
| `Data/IdentityDataSeeder.cs` | `Admin`/`Employee` rolleri ve iki başlangıç kullanıcısını idempotent oluşturur; mevcut parolayı değiştirmez, eksik rol üyeliğini tamamlar. |
| `Data/DemoDataCatalog.cs` | Deterministik demo kataloğu: 6 kategori, 30 ürün, 10 müşteri, 6 tedarikçi, 24 sipariş (12 Confirmed, 7 Draft, 5 Cancelled; tür + yıl içinde tarih sırasıyla `SO-2026-00001…00014`, `PO-2026-00001…00010`), 54 kalem, 60 hareket (30 `OpeningBalance` + 30 sipariş hareketi; açılışlar ilk siparişten önce `OpeningBalanceDate`), 2 sipariş numarası sayacı; sabit UTC tarihler, `@example.com` iletişim değerleri. Bütün entity'ler Domain factory'leriyle kurulur; stok ve hareketler `Product.Create` ve `Order.Confirm` / `Cancel` ile üretilir, `EnsureExpectedShape` sayıları doğrular. |
| `Data/DemoDataSeeder.cs` | Yalnız `Development` + `DemoData:Enabled=true` iken; 8 domain tablosundan (sayaçlar dahil) biri doluysa hiçbir şeye dokunmadan atlar; aksi hâlde tek `Serializable` transaction + tek `SaveChangesAsync` ([DEC-002](DECISIONS.md#dec-002--development-ortamına-kapılı-runtime-demo-verisi)). |
| `Data/SqlServerConcurrency.cs` | `internal` uzantılar: `LockOrderForUpdateAsync` / `LockProductsForUpdateAsync` (`WITH (UPDLOCK, ROWLOCK)`, ürünlerde artan `Id` sırası, açık transaction zorunlu, önceden izlenen varlığı yeniden yükler), `ReserveNextOrderNumberSequenceAsync` (sayaç satırını `UPDLOCK, HOLDLOCK` ile artırır, yoksa 1 ile ekler; açık transaction zorunlu, [DEC-016](DECISIONS.md#dec-016--sipariş-numarası-tür--yıl-sayacı-ve-yeniden-numaralandırma)) ve `IsConcurrencyConflict` (`DbUpdateConcurrencyException` veya SQL 1205) ([DEC-008](DECISIONS.md#dec-008--stok-eşzamanlılığı-rowversion-ve-sıralı-pesimistik-kilit)). Kilit ipuçlu SQL yalnız buradadır. |
| `Data/SqlServerConstraintViolation.cs` | `internal` sınıflandırıcı: exception zincirinde SQL 2601/2627/547 hatasının kısıt adını döner ([DEC-013](DECISIONS.md#dec-013--sql-kısıt-ihlallerinin-tipli-sonuca-eşlenmesi)). |
| `Data/DatabaseConstraintNames.cs` | Use-case'lerin eşlediği benzersiz indeks ve FK adları ve `ToPersistenceConstraint` karşılıkları; şemayla uyumu testle doğrulanır. |
| `Data/Repositories/` | Yazma port'ları; ortak `TrackedRepository` kayıt, change tracker temizliği ve SQL hata sınıflandırmasını sağlar. Kilit ve sayaç işlemleri `SqlServerConcurrency` uzantılarını açar. |
| `Data/Queries/` | Okuma port'ları: `AsNoTracking` projection, veritabanında filtre/sıralama (kararlı `Id` tie-breaker), `ListPagingPolicy` ile sayfa; düşük stok, Confirmed Sale toplamı ve UTC `DateTimeOffset` çevirisi burada projection'dadır. |
| `Data/EfTransactionManager.cs` | `ITransactionManager`: aynı kapsamdaki `ApplicationDbContext` üzerinde EF Core transaction'ı. |
| `DependencyInjection.cs` | `AddStockFlowPersistence()` port ve seeder kayıtları; `SeedStockFlowDataAsync()` açılış seed'i. |
| `Data/Migrations/` | Namespace `StockFlow.Infrastructure.Data.Migrations`; DbContext ile aynı assembly'de olduğu için `MigrationsAssembly` ayarı gerekmez. `20260818105705_InitialDomainSchema`, `20260824065853_AddIdentitySchema`, `20261202144139_AddRowVersionToProductsAndOrders`, `20261202183125_ExpandStockMovementLedger` (opsiyonel `OrderId`, tür/sipariş bağı CHECK'leri ve açılış farkı backfill'i; negatif farkta `THROW 50001`, [DEC-014](DECISIONS.md#dec-014--stok-hareket-defteri-opsiyonel-sipariş-bağı-genişletilmiş-türler-ve-açılış-bakiyesi-geçişi)), `20261203085946_SequentialOrderNumbers` (`OrderNumberCounters` tablosu; mevcut siparişleri tür + yıl içinde `(OrderDate, Id)` sırasıyla yeniden numaralandırır, hareket açıklamalarını günceller, sayaçları tohumlar; `Down` GUID'leri geri getirmez, [DEC-016](DECISIONS.md#dec-016--sipariş-numarası-tür--yıl-sayacı-ve-yeniden-numaralandırma)) ve model snapshot. |

### 3.4 Domain, Application ve Web'in diğer klasörleri

| Klasör / dosya | Sorumluluk |
|---|---|
| `StockFlow.Domain/DomainRule.cs`, `DomainRuleViolationException.cs`, `DomainGuard.cs` | Kararlı Domain kural kodları, ihlal exception'ı (`Rule` + güvenli Türkçe mesaj) ve `internal` metin trim/zorunluluk/uzunluk yardımcısı ([DEC-018](DECISIONS.md#dec-018--domain-kural-ihlali-exceptionı-ve-service-ön-kontrolleri)). |
| `StockFlow.Domain/Entities/` | `Category`, `Product`, `Customer`, `Supplier`, `Order`, `OrderItem`, `StockMovement`, `OrderNumberCounter`, `DomainEnums.cs` (`OrderType`, `OrderStatus`, 9 değerli `StockMovementType`). Entity'ler `private set`, EF için private parametresiz kurucu ve `private readonly List<T>` backing field'lı salt-okunur koleksiyon taşır; durum factory/davranış metotlarıyla değişir: `Category.Create/Rename`, `Customer`/`Supplier.Create/Update` (trim, boş→`null`, uzunluk; tüm değerler hesaplandıktan sonra atanır), `OrderNumberCounter.Create`, `Product.Create` (`int categoryId` veya `Category` ile; açılış stoğu > 0 ise `OpeningBalance`), `Product.UpdateDetails`, `Product.CanAdjustStock/AdjustStock` (tek stok mutasyonu: hareketi ürün ve varsa sipariş defterine ekler, negatif stok ve `int` taşmasını reddeder), `Order.CreateDraft/ChangeParty/ReplaceItems/Confirm/Cancel/EnsureDeletable` (taraf `OrderParty.Sale/Purchase`, kalemler `OrderLine`; Draft dışında `OrderNotDraft`; snapshot, `checked` toplam ve üst sınır, onayda önce bütün kalemlerin denetimi) ve aynı kod yolunu kullanan değiştirmeyen sorgular `Order.FindDraftViolation` / `FindReplaceItemsViolation` (ilk ihlal edilen `DomainRule` veya `null`) ile `Order.FindConfirmationStockViolations` (uygulanamayan kalemler, `OrderStockViolation`: Sale'de `ProductStockInsufficient`, Purchase'ta `ProductStockOutOfRange`). `OrderItem` ve `StockMovement` yalnız `internal` factory ile aggregate içinden oluşur. Sınır sabitleri: `Maximum*Length` alanları, `ContactInformationLimits`, `MonetaryAmount` (pozitif, ≤ `decimal(18,2)` üst sınırı, en fazla 2 ondalık). `StockMovementTypeExtensions.cs`: türden yön (`IsInbound`, `SignedQuantity`) ve sipariş bağı (`RequiresOrder`) okuyan tek C# kaynağı. `OrderNumberFormat.cs` (`public`): `SO-`/`PO-<yıl>-<en az 5 haneli sıra>` biçiminin tek kaynağı (Service ve demo katalog kullanır). `Order` yalnız `CreatedByUserId` taşır; kullanıcı navigasyonu yoktur. |
| `StockFlow.Web/ViewModels/<Domain>/` | `*InputModel` (DataAnnotations, Türkçe mesaj; uzunluk sınırları Domain sabitlerinden), `*ListQueryModel`, `*ListViewModel`, `*ViewModel`, `*SelectionOptionViewModel`, sayfa modelleri; sıralama enum'ları Application'dandır. Anlar `DateTimeOffset`, filtre günleri `DateOnly`'dir. Siparişte `OrderDraftInputModel` / `OrderItemInputModel` `UnitPrice`/`TotalAmount` taşımaz. `StockMovements/StockMovementTypeDisplay` hareket türü UI etiketleri, rozet sınıfı ve filtre sırasının tek kaynağıdır. |
| `StockFlow.Web/Mapping/<Entity>Mappings.cs` | Elle yazılmış `internal` uzantılar: InputModel/QueryModel → `*Request` (`ToRequest`), `*Response` → ViewModel (`ToViewModel`, `ToViewModels`) ve düzenleme formu doldurma (`ToInputModel`). AutoMapper yok. |
| `StockFlow.Web/ModelBinding/TurkishDecimalModelBinder.cs` | Virgüllü, en fazla iki basamaklı katı Türkçe decimal; nokta/binlik ayırıcıyı reddeder. Hata mesajı alan adını model metadata'sından (`[Display]`, yoksa özellik adı) alır. |
| `StockFlow.Application/Security/AppRoles.cs` | `Admin`, `Employee` sabitleri — tek rol kaynağı. |
| `StockFlow.Web/Models/ErrorViewModel.cs` | Hata sayfası modeli ve tek fabrikası `For(HttpContext)`. |
| `StockFlow.Web/Views/` | Domain başına `Index/Details/Create/Edit/Delete` + `_FormFields` partial'ları, domain'e özgü `NotFound.cshtml`; `Shared/_Layout.cshtml` (rol bazlı menü, TempData bildirimi, POST logout), `Shared/Error.cshtml`. |
| `StockFlow.Web/wwwroot/` | `css/site.css`, `js/order-draft-form.js` (kalem satırı ekle/çıkar, yeniden indeksleme), `js/stockflow-validation.js` (işaretli alanlarda Türkçe decimal istemci doğrulaması), `lib/` (Bootstrap, jQuery, validation — vendor). |

### 3.5 `StockFlow.Tests/`

| Klasör | Kapsam |
|---|---|
| `Architecture/` | `ArchitectureTests` (NetArchTest, DB'siz; AC-20, AC-21): Domain başka projeye, ASP.NET Core'a, EF Core'a, `Microsoft.Extensions`'a ve veri anotasyonlarına bağlı değil, yalnız BCL'ye başvurur; Application Infrastructure/Web/ASP.NET Core/EF Core/SqlClient'a bağlı değil ve Service ile DTO'ları içerir; Request/Response'lar veri anotasyonu ve MVC tipi taşımaz; Infrastructure Web'e ve MVC'ye bağlı değil; Application ve Infrastructure iç tiplerini yalnız teste açar; derlenmiş proje referansları izinli yönde; Web'de Service namespace'i yok; Web sunumu (Controllers, ViewModels, Mapping, Models, ModelBinding, derlenmiş View'lar) kalıcılık tiplerine, entity sınıflarına ve Application port'larına bağlı değil; Domain entity sınıflarında public/`init` setter ve public parametresiz kurucu yok (yansıma, AC-22); kayıt controller'ları `AppControllerBase`'den türer ve ortak yardımcıları yeniden tanımlamaz (NFR-ERR-07). Her kural seçilen tip kümesinin boş olmadığını doğrular; kontrol testi entity eşleyicisinin `OrderService`'i yakaladığını, yalnız `OrderType` kullanan çıktı DTO'sunu yakalamadığını kanıtlar. |
| `Entities/` | DB'siz Domain testleri (AC-22): `OrderTests` (oluşturma snapshot'ı ve toplamı, taraf–tür, kalem kuralları, `ReplaceItems` snapshot koruma ve değişmeden ret, Sale/Purchase onayı ve defter, yetersiz/taşan stokta değişmeme, terminal durumda beş mutasyonun reddi, `Find*Violation(s)` sorgularının bütün ihlalleri kalem sırasıyla ve entity değiştirmeden döndürmesi), `ProductTests` (açılış hareketi, fiyat/minimum/açılış/kategori/metin kuralları, `AdjustStock` defter, negatif, taşma, sipariş bağı), `PartyAndCategoryTests`; `StockMovementTypeExtensionsTests`: saklanan değer, yön ve sipariş bağı; `OrderNumberFormatTests`: biçim, 5+ hane, geçersiz girdi. |
| `Infrastructure/` | `TestEntities` (fixture'ları Domain factory/davranışlarıyla kuran yardımcılar: `NewProduct`, `NewSaleDraft`, `WithStatus`, `NewDraftWithSnapshots`, `SetPrice`), `RawStockMovements` (Domain'in üretmediği hareket satırını ham SQL ile yazar; yalnız şema ve sorgu testleri), `StockLedgerAssertions` (her ürün için hareket net toplamı = stok), `TestTimeProvider`, `TestServices` (Service'leri tek `DbContext` üzerindeki gerçek port implementasyonlarıyla kurar), `SqlServerTestContainer` (koşu başına tek, tembel başlatılan sabit imajlı SQL Server konteyneri; Docker yoksa açık hata), `SqlServerTestDatabase` (konteynerde test başına `StockFlow_Tests_<guid>` veritabanı, migration, silme, konteyner hedefine kilitli güvenlik kontrolleri; DB'siz testler için `AddUninitializedDbContext`), `SqlServerDatabaseTestBase` (`IAsyncLifetime`), `ConcurrentWriteBeforeSaveInterceptor` (ön kontrol ile kayıt arasına yazım sokar), güvenlik ve smoke testleri ([DEC-011](DECISIONS.md#dec-011--testcontainers-mssql-ile-test-başına-izole-veritabanı)). |
| `Services/` | Domain Service testleri (ilişkisel), `Common/` saf politika testleri (DB'siz). `OrderServiceTests.cs`: Draft oluşturma/düzenleme, Purchase/Sale onayında ürün başına tek hareket + fiyat değişse de korunan snapshot ve defter (AC-01, AC-02), yetersiz stokta kalıcı durumun değişmemesi (AC-03). `OrderServiceTests.Rejections.cs`: Confirmed/Cancelled × düzenle/onayla/iptal/sil reddi (AC-04), Purchase stok taşması, create/update toplam taşması; her vakada yeni bağlamla durum, kalemler, `RowVersion`, stoklar, hareket sayısı ve defter. `OrderServiceTests.Concurrency.cs`: iki bağlam + `Task.WhenAll` + `SaveChangesInterceptor` buluşma noktasıyla eşzamanlı satış, çift onay, ters kilit sırası, Draft mutasyonu ∥ Confirm ve RowVersion çakışması (AC-11, AC-12). `OrderServiceTests.OrderNumbers.cs`: tür bağımsız sıra, UTC yıl değişimi, doğrulama/kayıt hatasında numara tüketilmemesi, iki bağlamla eşzamanlı ve çok sayıda paralel oluşturmada benzersiz + ardışık numara (AC-17, AC-18). `ConstraintViolationRaceTests`: SKU ve FK yarışları, eşlenmeyen kısıtın yeniden fırlatılması (AC-13). `MultiFieldValidationServiceTests`: beş formda bütün alan hatalarının tek sonuçta dönmesi (AC-16). |
| `Controllers/` | `AppControllerBaseTests` ortak sonuç eşlemesini; stub Service'li controller testleri controller'a özgü akış, DTO → ViewModel eşlemesi (`ViewModelAssert`), antiforgery ve authorization özniteliklerini kapsar (DB'siz). |
| `Integration/` | `StockFlowWebApplicationFactory` + `MvcAcceptanceTests`: gerçek pipeline, login/logout, rol ayrımı, antiforgery reddi, sayfalama bağlantıları, 404/500 davranışı. `MvcConstraintRaceTests`: kısıt yarışlarında 400/409 (AC-13). `MvcMultiErrorTests`: iki yetersiz kalemin 409 onay ekranında listelenmesi ve çoklu alan hatası (AC-15, AC-16). `MvcDecimalInputTests`: ürün formunda alan adlı decimal mesajı ve virgüllü değerin bütün alanlarla kaydı (AC-21); bütün Application Service'lerinin hosttan çözülmesi. |
| `Data/` | Demo katalog şekli, seeder kapıları ve ilişkisel seed; defter değişmezi kabul testi (demo seed + Draft onayları + yeni ürünler, AC-14); `StockLedgerSchemaTests` (sipariş bağı/tür CHECK'leri, gerçek eski şemadan backfill ve negatif farkta geri alınan migration); Identity seeder yapılandırma ve DB testleri; `SqlServerConcurrencyTests` (kilidin transaction sonuna kadar tutulması, gerçek deadlock 1205 sınıflandırması, sipariş numarası sayacının commit'e kadar kilitli kalması/rollback'te geri alınması ve yılın ilk eşzamanlı rezervlerinde PK çakışmaması); `OrderNumberMigrationTests` (gerçek eski şemadan GUID'li siparişlerin yeniden numaralandırılması, hareket açıklamaları, sayaç tohumlama); demo sayaçları ve seed sonrası sıranın sürmesi; `DatabaseConstraintNamesTests` (DB'siz: ad ↔ `PersistenceConstraint` birebir); `SqlServerConstraintViolationTests` (gerçek 2601/2627/547, yerelleştirilmiş sunucu mesajı, kısıt adlarının şemada varlığı). |
| `ViewModels/`, `ModelBinding/`, `Mapping/` | DataAnnotations testleri; Türkçe decimal binder (fiyat ve fiyat dışı alanlar, gerçek metadata provider); `ViewModelTimestampTypeTests` (ekran modeli ve Application DTO'larında ham `DateTime` yok, AC-19); `ViewModelMappingTests` (bütün eşleyiciler her alanı taşır, InputModel ↔ Request alan kümesi ve varsayılanları aynı). |

## 4. Fiziksel Veri Modeli

8 domain tablosu (7 iş tablosu + `OrderNumberCounters`) + 7 Identity tablosu + `__EFMigrationsHistory`. Bütün FK'lar `Restrict/NoAction`. `OrderDate` ve `MovementDate` offset'siz `datetime2` UTC değerleridir; SQL varsayılanı `SYSUTCDATETIME()`. Enum'lar `int` saklanır (`OrderType` 1–2, `OrderStatus` 1–3, `StockMovementType` 1–9; değerler [GLOSSARY.md](GLOSSARY.md) §2). Identity rol/kullanıcıları migration verisi değildir; seeder oluşturur.

| Tablo | Alanlar | Kurallar |
|---|---|---|
| `Categories` | `Id`, `Name nvarchar(100)` | — |
| `Products` | `Id`, `Name nvarchar(150)`, `Sku nvarchar(64)`, `Price decimal(18,2)`, `StockQuantity int`, `MinimumStockQuantity int`, `CategoryId`, `RowVersion rowversion` | `UX_Products_Sku`; `CK_Products_Price_Positive`, `CK_Products_StockQuantity_NonNegative`, `CK_Products_MinimumStockQuantity_NonNegative`; `IX_Products_CategoryId` |
| `Customers` | `Id`, `Name nvarchar(150)`, `Email nvarchar(256)?`, `Phone nvarchar(32)?`, `Address nvarchar(500)?` | — |
| `Suppliers` | `Id`, `CompanyName nvarchar(200)`, `Email?`, `Phone?`, `Address?` | — |
| `Orders` | `Id`, `OrderNumber nvarchar(32)` (`SO-`/`PO-<yıl>-<sıra>`), `Type`, `Status`, `OrderDate datetime2`, `TotalAmount decimal(18,2)`, `CustomerId?`, `SupplierId?`, `CreatedByUserId nvarchar(450)?`, `RowVersion rowversion` | `UX_Orders_OrderNumber`; `CK_Orders_Type_Valid`, `CK_Orders_Status_Valid`, `CK_Orders_TotalAmount_Positive`, `CK_Orders_PartyMatchesType`; `IX_Orders_Type_Status_OrderDate`, taraf ve kullanıcı FK indeksleri |
| `OrderNumberCounters` | `Type int`, `Year int`, `LastValue int` | `PK_OrderNumberCounters (Type, Year)`; `CK_OrderNumberCounters_Type_Valid` (1, 2), `CK_OrderNumberCounters_Year_Valid` (2000–9999), `CK_OrderNumberCounters_LastValue_Positive`; FK yok |
| `OrderItems` | `Id`, `OrderId`, `ProductId`, `Quantity int`, `UnitPrice decimal(18,2)` | `UX_OrderItems_OrderId_ProductId`; `CK_OrderItems_Quantity_Positive`, `CK_OrderItems_UnitPrice_Positive` |
| `StockMovements` | `Id`, `OrderId?`, `ProductId`, `Type`, `Quantity int`, `Description nvarchar(500)`, `MovementDate datetime2` | `CK_StockMovements_Type_Valid` (1–9), `CK_StockMovements_Quantity_Positive`, `CK_StockMovements_OrderReference_MatchesType` (1, 2, 6, 7 siparişli; 3, 4, 5, 8, 9 siparişsiz); `IX_StockMovements_ProductId_MovementDate`, `IX_StockMovements_OrderId` |

SQL constraint'leri tek satır/tek tablo bütünlüğünü korur. Hareket defteri değişmezi (her ürün için net hareket = `StockQuantity`) çok satırlıdır; stoğu yalnız hareketi de yazan `Product.AdjustStock` değiştirir ve `StockLedgerAssertions` testleri kalıcı durumu doğrular. En az bir kalem, fiyat snapshot'ı, toplam hesabı ve terminal durumlar Domain entity'lerinde; kilit, transaction ve atomik kalıcılaştırma Service katmanındadır. `RowVersion` sütunları EF Core concurrency token'ıdır (`IsRowVersion()`); formlar bu değeri taşımaz ([DESIGN §10.2](DESIGN.md#102-bilinen-sınırlar)).

## 5. Uygulanan Akışlar

```text
Tarayıcı ──▶ Controller (model binding + ViewModel doğrulama + [Authorize(Roles)] + Mapping)
               └─▶ I<Domain>Service (Request/Response) ──▶ Port ──▶ Infrastructure ──▶ ApplicationDbContext ──▶ SQL Server
               ◀── ServiceResult<T> ── (Validation | NotFound | BusinessRule | Conflict)
            ◀── View / Redirect / 400 / 404 / 409 / 500

Confirm (OrdersController POST, yalnız Admin)
  └─▶ OrderService.ConfirmDraftAsync → OrderTransactionBoundary.ExecuteOnLockedDraftAsync
        ├─ ITransactionManager.BeginAsync → IOrderRepository.LockForUpdateAsync; var mı, Draft mı? (kilit altında)
        ├─ kalemleri yükle → IProductRepository.LockForUpdateAsync (artan Id)
        ├─ Order.FindConfirmationStockViolations() → ihlal varsa her kalem için tipli BusinessRule, Rollback
        └─ Order.Confirm(now): yeterliliği yeniden denetler → her kalem için Product.AdjustStock
             (PurchaseIn/SaleOut) → Status=Confirmed → tek SaveChangesAsync → Commit
             (beklenen hata: Rollback; RowVersion/1205: Rollback + Conflict; sipariş Draft kalır)
```

## 6. Doğrulanmış Taban Çizgisi

- **Build (4 Aralık 2026, #114 sonrası):** `dotnet build StockFlow.slnx --no-restore -warnaserror` → 0 hata, 0 uyarı; `dotnet format --verify-no-changes` temiz; `dotnet list package --vulnerable --include-transitive` beş projede temiz (geçişli `System.Security.Cryptography.Pkcs`, `StockFlow.Infrastructure` ve `StockFlow.Tests` projelerinde `10.0.15` olarak doğrudan sabitlenmiştir; Web bu sürümü Infrastructure üzerinden alır). `dotnet ef migrations has-pending-model-changes` → model snapshot ile uyumlu.
- **Testler (4 Aralık 2026, #114 sonrası):** Teori vakalarıyla 607 test. Windows + Docker Desktop'ta `dotnet test` 607/607 yeşil (~90 sn, imaj önceden indirilmiş). `OrderService`'teki stok ön kontrolü veya `OrderDraftValidator`'daki toplam ön kontrolü kaldırıldığında AC-03, Purchase taşması ve toplam testleri Domain exception'ıyla kırmızıya döner (mutasyonla doğrulandı). Mimari testler Domain'e veri anotasyonu, controller'a `ApplicationDbContext` veya entity sınıfı bağımlılığı eklendiğinde kırmızıya döner (mutasyonla doğrulandı). Sipariş numarası eşzamanlılık testleri kilitsiz `COUNT(*) + 1` üretimine karşı kırmızıya döner (mutasyonla doğrulandı). Eşzamanlılık testleri kilit ipuçları kaldırıldığında kırmızıya döner (mutasyonla doğrulandı). #104 öncesi 310 testlik paket Linux'ta (`mcr.microsoft.com/dotnet/sdk:10.0` konteyneri, Docker socket'i bağlı) da yeşildi. Bu düzende `host.docker.internal` yönlendirmesinden kaynaklı aralıklı TCP bağlantı zaman aşımları görüldü; kesin Ubuntu kanıtı GitHub Actions CI koşusudur (§1). İlişkisel testler çalışan Docker gerektirir — testleri çalıştırmadan "geçti" deme.

## 7. Bilinen Boşluklar (koddaki durum)

[DESIGN.md §10.2](DESIGN.md#102-bilinen-sınırlar) sınırlarına ek olarak (onaylı çözüm kararları için bkz. §8):

- View tekrarları: 6 ayrı `NotFound.cshtml`, `Index` view'larındaki sayfalama işaretlemesi, enum etiket yardımcıları ve aktif menü kontrolü (#115). `Customer`/`Supplier` controller'ları rol ve metin farkıyla ayrı eylem tanımları olarak kalır.
- `Categories`, `Customers`, `Suppliers` formları ve bütün formlardaki DataAnnotations (`ModelState`) hataları 400 yerine HTTP 200 ile yeniden gösterilir; yalnız sipariş eylem sayfaları (onay/iptal/silme), StockMovements ve ürün formundaki Service reddi 400 döner; sipariş create/edit formundaki Service reddi de 200 döner.
- UI'da teknik ad sızıntıları (`OrderService`, `Product/Order` ifadeleri) ve stok hareketi filtresinde ham ID girişi.
- Uygulama migration'ları otomatik uygulamaz; çalışma için dört `IdentitySeed` değeri ve bağlantı dizesi zorunludur.

## 8. Onaylı, Henüz Uygulanmamış Kararlar

Aşağıdaki kararlar onaylıdır ancak koda henüz yansımamıştır; yukarıdaki bölümler bugünkü kodu anlatmaya devam eder. Karar uygulandığında ilgili bölüm güncellenir ve satır bu tablodan çıkarılır.

| Karar | Etkileyeceği yapı | Uygulanacağı faz |
|---|---|---|
| [DEC-007](DECISIONS.md#dec-007--yalın-4-projeli-modüler-monolit-ve-aggregatee-özel-portlar) · 4 projeli modüler monolit, aggregate'e özel port'lar | **Büyük ölçüde uygulandı (#110–#113):** projeler, referans yönü, DTO'lar, port'lar, Service'lerin Application'a taşınması, invariant/durum geçişlerinin Domain davranışına taşınması ve ince `OrderService`. Kalan: `/api/v1` uçlarının aynı Application Service'lerini çağırması (§2, `StockFlow.Web`) | Faz 4 |
| [DEC-009](DECISIONS.md#dec-009--sipariş-modeli-tek-tablo-ve-tph-saleorder--purchaseorder) · Tek tablo + TPH `SaleOrder` / `PurchaseOrder` | §3.4 `Entities/`, §4 `Orders` tablosu (`Type` ayırıcı sütun) | Faz 3 (#117) |
| [DEC-010](DECISIONS.md#dec-010--hibrit-kimlik-doğrulama-mvc-için-cookie-apiv1-için-jwt-bearer-ve-refresh-token) · MVC Cookie + `/api/v1` JWT Bearer + Refresh Token | §2 kimlik doğrulama ve yetki, §4 yeni `RefreshTokens` tablosu | Faz 4 (#127) |
