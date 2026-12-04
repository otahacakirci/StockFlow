---
trigger: glob
globs: "StockFlow.Tests/**"
description: "xUnit test kuralları: Testcontainers SQL Server üzerinde izole test veritabanları, test türü seçimi, kritik iş kuralı kapsamı ve sonuç raporlama. Test yazarken veya incelerken uygula."
---

# Test Kuralları

## Test veritabanı ([DEC-011](../../docs/DECISIONS.md), NFR-TEST-01, NFR-TEST-03)
- Veritabanına dokunan testler `SqlServerDatabaseTestBase`'den türetilir ve `CreateDbContext()` / `AddTestDbContext()` kullanır; her test, koşu başına tek SQL Server konteynerinde (`SqlServerTestContainer`) kendi `StockFlow_Tests_<guid>` veritabanını alır.
- EF Core InMemory, SQLite, LocalDB veya geliştirme veritabanı kullanma; uygulama connection string'ini, User Secrets'ı veya ortamdan bağlantı değerini test sürecine yükleme. Bağlantı yalnızca konteynerden gelir. Docker yoksa test açıkça başarısız olmalı, atlanmamalı.
- Veritabanı gerektirmeyen testler (saf politika, Domain entity, ViewModel doğrulama, controller stub) veritabanı açmaz ve konteyner başlatmaz; DI kaydı gerekiyorsa `SqlServerTestDatabase.AddUninitializedDbContext` kullanılır.
- Testler birbirinden bağımsızdır; paylaşılan statik durum veya sıra bağımlılığı yok.

## Hangi test türü
| Değişiklik | Test |
|---|---|
| Domain invariant'ı, durum geçişi, stok/defter kuralı | `Entities/<Entity>Tests` (DB'siz; ihlalde `DomainRule` ve entity'nin değişmediği doğrulanır) |
| Service iş kuralı / sorgu | `Services/<Domain>ServiceTests` — ilişkisel, gerçek constraint ve transaction ile; Service'i `Infrastructure/TestServices` ile gerçek port implementasyonlarıyla kur |
| ViewModel ↔ DTO eşlemesi | `Mapping/ViewModelMappingTests` (DB'siz; yeni eşleyici ve alan otomatik taranır, alt küme eşlemesine ayrı test) |
| Saf hesap/politika | DB'siz birim testi (`Services/Common/*`) |
| ViewModel doğrulaması | `ViewModels/<Domain>/*InputModelTests` |
| Ortak sonuç → HTTP eşlemesi | `Controllers/AppControllerBaseTests` (DB'siz); controller testlerinde ortak eşlemeyi yeniden kanıtlama |
| Yeni controller eylemi, rol veya antiforgery | `Controllers/ControllerAccessMatrix` satırı; `ControllerSecurityTests` (öznitelik) ve `Integration/MvcAuthorizationTests` (gerçek pipeline) aynı tabloyu kullanır. İptal belirteci iletimi ve exception yayılımını `ControllerServiceCallTests` tablodan tarar |
| Ortak tabanda olmayan, HTTP'den üretilemeyen controller dalı (sonuç → görünüm) | `Controllers/ControllerFailureMappingTests` (DB'siz, parametrik, `ServiceStub`) |
| Kullanıcı akışı (oluştur/düzenle/sil, sipariş yaşam döngüsü, bildirim, dönüş URL'si) | `Integration/MvcRecordLifecycleTests`, `Integration/MvcOrderLifecycleTests` |
| Diğer pipeline davranışı (login/logout, 404/500, arama/filtre, dashboard) | `Integration/MvcAcceptanceTests` + `StockFlowWebApplicationFactory` |
| Form reddi (400, korunan girdi ve seçim listeleri) | `Integration/MvcFormRejectionTests` (gerçek HTTP; yeni kayıt formu buraya eklenir) |
| Ortak görünüm bileşeni (404, sayfalama, aktif menü, enum etiketi) | `Integration/MvcSharedViewTests` (gerçek Razor çıktısı); etiket eşlemesi `ViewModels/<Domain>/*DisplayTests` (DB'siz) |
| Seed davranışı | `Data/*SeederTests` |
| Proje bağımlılık yönü, yeni proje, port veya namespace | `Architecture/ArchitectureTests` (NetArchTest, DB'siz); yeni proje/namespace kuralları ve seçim korumalarını aynı değişiklikte güncelle |

Ağırlığı Domain, Service (eşzamanlılık dahil) ve gerçek HTTP entegrasyon testlerine ver.

## Controller ve entegrasyon testleri
- Controller başına test sınıfı veya elle yazılmış `Stub*Service` ekleme; yalnız çağrı, eşleme veya yönlendirme etkileşimini doğrulayan test yazma. HTTP'den üretilebilen davranış `Integration` testidir.
- `Integration` testleri `MvcIntegrationTestBase` (`CreateAdminClientAsync` / `CreateEmployeeClientAsync`, `QueryAsync`, `SaveAsync`) ve `MvcTestClient` (`ReadAsync`, `SubmitAsync`, `PostWithTokenAsync`) yardımcılarını kullanır; kopya yardımcı yazma.
- Her test vakası kendi veritabanını ve hostunu açar: aynı kurulumu paylaşan uç taramaları vaka başına değil tek testte döngüyle yapılır.

## Fixture'lar ([DEC-018](../../docs/DECISIONS.md))
- Entity'ler yalnız Domain factory ve davranışlarıyla kurulur: `Infrastructure/TestEntities` (`NewProduct`, `NewSaleDraft`, `WithStatus`, `NewDraftWithSnapshots`, `SetPrice`…). Stoklu ürün açılış hareketi taşır, Confirmed sipariş stok ve hareket üretir; beklentileri buna göre kur (ör. sipariş hareketlerini `OrderId != null` ile ayır).
- Sipariş oluştururken ürün ve tarafı aynı `DbContext`'e yükle veya aynı grafikte ekle; ayrı bağlamdan gelen entity yeniden eklenir.
- Ürün güncelleme ve Draft düzenle/onayla/iptal/sil çağrıları sayfanın açıldığı andaki token'ı taşır (DEC-019): Service testlerinde güncel token `Infrastructure/RowVersions` ile okunur (eşzamanlı testlerde yarıştan önce), HTTP testlerinde gizli alan GET sayfasından `MvcTestClient.ExtractInputValue` ile geri gönderilir. Bayat token davranışı `Services/OrderServiceTests.FormTokens.cs`, `ProductServiceTests` ve `Integration/MvcRowVersionTokenTests`'tedir (AC-24).
- Domain'in bilinçli olarak üretmediği durum yalnız o kuralı yalıtan testte ve gerekçe yorumuyla Domain atlanarak kurulur: hareket satırı `Infrastructure/RawStockMovements`, tek alan `ExecuteUpdateAsync` veya EF `Property(...).CurrentValue`. Entity'ye test için setter açma.

## Zorunlu kapsam (DESIGN §9, NFR-TEST-02, NFR-TEST-04)
- Sipariş/stok davranışını değiştiren her iş AC-01…AC-05, AC-11/AC-12 ve AC-14 senaryolarından etkilenenleri test eder; stok değiştiren akışın testleri `Infrastructure/StockLedgerAssertions` ile her ürün için net hareket = stok değişmezini de doğrular.
- Başarısızlık testleri yalnızca sonucu değil **kalıcı durumu** doğrular: yeni bir `DbContext` ile sipariş durumu, ürün stokları ve `StockMovement` sayısının değişmediğini kanıtla.
- Rol değişikliğinde hem öznitelik/policy testi hem gerçek pipeline testi (AC-06); `ControllerAccessMatrix` satırı ikisini de besler. Admin eylemi gösteren yeni ekran `MvcAuthorizationTests` görünürlük listesine eklenir.
- Hata sonucu testlerinde kategori ve kararlı hata kodu doğrulanır; mesaj metnine bağlanma.
- Namespace veya assembly tarayan testler seçtikleri tip kümesinin boş olmadığını doğrular; aksi hâlde taşınan namespace testi sessizce geçirir (`ArchitectureTests`, `ViewModelTimestampTypeTests`).

## Eşzamanlılık testleri (DESIGN §7.2, AC-11, AC-12)
- Yarış, aynı test veritabanına bağlı **iki ayrı** `DbContext` ve iki Service örneğiyle `Task.WhenAll` içinde kurulur; tek bağlamı paylaşma.
- Zamanlamaya `Task.Delay` ile güvenme; `SaveChangesInterceptor` tabanlı buluşma noktası (`OrderServiceTests.Concurrency.cs` → `SavingChangesRendezvous`, zaman aşımlı) kullan. Kilitsiz uygulamada iki işlem buluşup yazar ve test kırmızıya döner; kilitli uygulamada ikinci işlem SQL kilidinde bekler.
- Beklenen sonuç tam olarak bir başarı ve bir tipli hatadır (`BusinessRule` veya `Conflict`); ardından yeni bir `DbContext` ile stok, durum ve `StockMovement` sayısının tek geçişi yansıttığı doğrulanır.
- RowVersion uyuşmazlığı ve deadlock dalları interceptor ile üretilen `DbUpdateConcurrencyException` veya gerçek SQL hatasıyla (`Data/SqlServerConcurrencyTests`) kanıtlanır; tracker'ın temizlendiğini ve kalıcı durumun değişmediğini doğrula.

## Kısıt yarışı testleri (DESIGN NFR-ERR-05, AC-13)
- Ön kontrol ile kayıt arasındaki yarış `Infrastructure/ConcurrentWriteBeforeSaveInterceptor` ile üretilir: interceptor hedef kayıt kaydedilirken çakışan satırı ayrı bağlamla bir kez yazar. Testte interceptor'ın tetiklendiğini (`HasFired`) doğrula.

## Çalıştırma ve raporlama
- Önce değişikliğe en yakın testleri çalıştır (`dotnet test StockFlow.slnx --no-restore --filter "FullyQualifiedName~<Sınıf>"`), sonra tam paket.
- Docker'a erişilememesi gibi ortam sorunlarında testleri "geçti" diye raporlama; hangi testlerin çalıştırılamadığını ve nedenini açıkça yaz.
