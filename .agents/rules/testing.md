---
trigger: glob
globs: "StockFlow.Tests/**"
description: "xUnit test kuralları: Testcontainers SQL Server üzerinde izole test veritabanları, test türü seçimi, kritik iş kuralı kapsamı ve sonuç raporlama. Test yazarken veya incelerken uygula."
---

# Test Kuralları

## Test veritabanı ([DEC-011](../../docs/DECISIONS.md), NFR-TEST-01, NFR-TEST-03)
- Veritabanına dokunan testler `SqlServerDatabaseTestBase`'den türetilir ve `CreateDbContext()` / `AddTestDbContext()` kullanır; her test, koşu başına tek SQL Server konteynerinde (`SqlServerTestContainer`) kendi `StockFlow_Tests_<guid>` veritabanını alır.
- EF Core InMemory, SQLite, LocalDB veya geliştirme veritabanı kullanma; uygulama connection string'ini, User Secrets'ı veya ortamdan bağlantı değerini test sürecine yükleme. Bağlantı yalnızca konteynerden gelir. Docker yoksa test açıkça başarısız olmalı, atlanmamalı.
- Veritabanı gerektirmeyen testler (saf politika, planner, ViewModel doğrulama, controller stub) veritabanı açmaz ve konteyner başlatmaz; DI kaydı gerekiyorsa `SqlServerTestDatabase.AddUninitializedDbContext` kullanılır.
- Testler birbirinden bağımsızdır; paylaşılan statik durum veya sıra bağımlılığı yok.

## Hangi test türü
| Değişiklik | Test |
|---|---|
| Service iş kuralı / sorgu | `Services/<Domain>ServiceTests` — ilişkisel, gerçek constraint ve transaction ile |
| Saf hesap/politika | DB'siz birim testi (`OrderStockConfirmationPlannerTests`, `Services/Common/*`) |
| ViewModel doğrulaması | `ViewModels/<Domain>/*InputModelTests` |
| Controller sonuç/hata eşlemesi, yetki öznitelikleri | `Controllers/*ControllerTests` (stub Service) |
| Gerçek pipeline davranışı (auth, antiforgery, routing, 404/500) | `Integration/MvcAcceptanceTests` + `StockFlowWebApplicationFactory` |
| Seed davranışı | `Data/*SeederTests` |

Ağırlığı Service ve gerçek HTTP entegrasyon testlerine ver; yalnızca stub etkileşimini doğrulayan kırılgan controller testlerini çoğaltma.

## Zorunlu kapsam (DESIGN §9, NFR-TEST-02, NFR-TEST-04)
- Sipariş/stok davranışını değiştiren her iş AC-01…AC-05 senaryolarından etkilenenleri test eder.
- Başarısızlık testleri yalnızca sonucu değil **kalıcı durumu** doğrular: yeni bir `DbContext` ile sipariş durumu, ürün stokları ve `StockMovement` sayısının değişmediğini kanıtla.
- Rol değişikliğinde hem öznitelik/policy testi hem gerçek pipeline testi (AC-06).
- Hata sonucu testlerinde kategori ve kararlı hata kodu doğrulanır; mesaj metnine bağlanma.

## Çalıştırma ve raporlama
- Önce değişikliğe en yakın testleri çalıştır (`dotnet test StockFlow.slnx --no-restore --filter "FullyQualifiedName~<Sınıf>"`), sonra tam paket.
- Docker'a erişilememesi gibi ortam sorunlarında testleri "geçti" diye raporlama; hangi testlerin çalıştırılamadığını ve nedenini açıkça yaz.
