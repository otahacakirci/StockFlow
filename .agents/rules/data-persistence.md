---
trigger: glob
globs: "StockFlow.Infrastructure/**, StockFlow.Web/Program.cs, StockFlow.Web/appsettings*.json, StockFlow.Web/Properties/**"
description: "EF Core kalıcılık, migration, seed ve yapılandırma kuralları: Fluent configuration, constraint'ler, migration disiplini, kapılı seed'ler ve secret yönetimi."
---

# Veri, Migration ve Yapılandırma Kuralları

## EF Core modeli (DESIGN §6, docs/ARCHITECTURE.md §4)
- `ApplicationDbContext`, configuration'lar, migration'lar, Identity (`ApplicationUser`), seeder'lar, options ve SQL Server yardımcıları `StockFlow.Infrastructure`'dadır (aşağıdaki `Data/` yolları bu projeye görelidir); Infrastructure Web'e ve MVC'ye bağlanmaz (ARCH-06). Domain `ApplicationUser`'ı bilmez; kullanıcı FK'sı navigasyonsuz eşlenir. Port implementasyonları `internal`'dır ve `DependencyInjection.AddStockFlowPersistence()` ile kaydedilir; Web'e `InternalsVisibleTo` verilmez. Composition root `StockFlow.Web/Program.cs`'tir.
- Mapping yalnızca `Data/Configurations/<Entity>Configuration.cs` içinde Fluent API ile yapılır; entity sınıflarına veri anotasyonu ekleme. Entity'ler private kurucu, `private set` ve `private readonly List<T>` backing field'lı (`items`, `stockMovements`…) salt-okunur koleksiyonlarla EF konvansiyonuna göre eşlenir; eşleme için setter'ı açma ([DEC-018](../../docs/DECISIONS.md)).
- Para alanları `decimal(18,2)`; uzunluklar Domain sabitleriyle (`Maximum*Length`, `ContactInformationLimits`; ViewModel doğrulaması ve Service kurallarıyla aynı) tanımlanır.
- Tek tablo invariant'ları CHECK constraint (`CK_<Tablo>_<Kural>`), benzersizlik `UX_<Tablo>_<Alanlar>`, sorgu indeksleri `IX_<Tablo>_<Alanlar>` adını taşır.
- Bütün FK'lar `DeleteBehavior.Restrict`; cascade silme ekleme. Geçmiş koruması hem FK hem Service kuralıyla sağlanır.
- Kısıt ihlali sınıflandırması yalnız `Data/SqlServerConstraintViolation.cs` içindedir. Bir Service'in yarışabileceği benzersiz indeks veya FK eklenir ya da yeniden adlandırılırsa `Data/DatabaseConstraintNames.cs` (ad + `PersistenceConstraint` eşlemesi), Service eşlemesi ve şema adı testi aynı değişiklikte güncellenir ([DEC-013](../../docs/DECISIONS.md)).
- Zaman damgaları UTC'dir (`SYSUTCDATETIME()` varsayılanı).
- Eşzamanlı yazılan entity'ler (`Product`, `Order`) `byte[] RowVersion` taşır ve configuration'da `IsRowVersion()` ile eşlenir (BR-CONC-01). Okuma projection'ları sürümü `RowVersionToken.Format(entity.RowVersion)` ile form token'ı olarak verir (son projection'da istemci tarafında değerlendirilir; BR-CONC-07).
- Kilit ipuçlu SQL (`WITH (UPDLOCK, ROWLOCK)`, sayaçta `UPDLOCK, HOLDLOCK`) yalnızca `Data/SqlServerConcurrency.cs` içindedir; Repository'ler `LockOrderForUpdateAsync` / `LockProductsForUpdateAsync` / `ReserveNextOrderNumberSequenceAsync` uzantılarını port olarak açar; Service'ler EF Core veya SQL görmez. Bu metotlar açık transaction ister ve önceden izlenen varlığı kilit sonrası yeniden yükler ([DEC-008](../../docs/DECISIONS.md)).

## Port implementasyonları (ARCH-09, DEC-007)
- Yazma port'ları `Data/Repositories/` altında `TrackedRepository`'den türer; sorgu port'ları `Data/Queries/` altındadır. İş kararı ve kullanıcı mesajı yazma.
- Salt-okunur sorgular `AsNoTracking` + yalnız gereken alanlara projection kullanır; entity grafiği açma. Sayfa penceresi `ListPagingPolicy.Resolve`, zaman damgası çevirisi `UtcDateTimePolicy.FromStorage` iledir; her sıralamaya kararlı `Id` tie-breaker eklenir.
- Düşük stok `StockQuantity <= MinimumStockQuantity`, satış toplamı yalnız Confirmed Sale'dir.

## Migration disiplini
- Uygulanmış migration dosyalarını (`Migrations/2026*.cs`, `*.Designer.cs`) ve model snapshot'ı elle düzenleme. Model değişikliği yeni migration ile yapılır:
  `dotnet ef migrations add <PascalCaseAd> --project StockFlow.Infrastructure/StockFlow.Infrastructure.csproj --startup-project StockFlow.Web/StockFlow.Web.csproj`
- Üretilen migration'ı oku: beklenmeyen drop/rename, veri kaybı veya yanlış constraint varsa düzelt ve kullanıcıya bildir.
- Uygulama migration'ı otomatik uygulamaz ([DEC-003](../../docs/DECISIONS.md)); `Program.cs`'e `Database.Migrate()` ekleme.
- Şema değiştiğinde `docs/ARCHITECTURE.md` §4 ve gerekiyorsa `docs/DESIGN.md` §6 aynı değişiklikte güncellenir.

## Seed'ler ([DEC-002](../../docs/DECISIONS.md), SEC-02)
- `HasData` veya migration içinde seed verisi yok. Identity ve demo verisi runtime seeder'larla yüklenir. Mevcut satırları yeni şemaya dönüştüren tek seferlik backfill SQL'i yalnız onaylı bir DEC ile migration'a yazılır ve eski şemadan veriyle test edilir (ör. [DEC-014](../../docs/DECISIONS.md) açılış farkı, [DEC-016](../../docs/DECISIONS.md) sipariş numaralarının yeniden numaralandırılması).
- Seeder'lar idempotenttir: tekrar çalıştırma kopya üretmez, mevcut kaydı silmez/ezmez, parola değiştirmez.
- Demo kataloğu (`Data/DemoDataCatalog.cs`) entity'leri yalnız Domain factory ve davranışlarıyla kurar: açılış stoğu `Product.Create`, Confirmed/Cancelled siparişler `Order.Confirm` / `Cancel` ile; stok veya hareketi elle hesaplama.
- Demo seed yalnız `Development` + `DemoData:Enabled=true`; domain tablolarından biri (sipariş numarası sayaçları dahil) doluysa tamamen atlar; sayaçları siparişlerle birlikte yazar; tek transaction ve tek `SaveChangesAsync`. Demo kişi/şirket verileri kurgusal, iletişim değerleri `@example.com`/güvenli örneklerdir.

## Yapılandırma ve secret'lar (SEC-04, NFR-OPS-02)
- `appsettings*.json` içine connection string, e-posta, parola veya anahtar yazma; değerler User Secrets (`dotnet user-secrets`) veya ortam değişkeninden gelir.
- Zorunlu yapılandırma eksikse açılışta fail-fast; hata mesajı anahtar adını söyler, değeri asla göstermez.
- Yeni options sınıfı `Options/` altında, `SectionName` sabitiyle ve gerekiyorsa `IValidateOptions<T>` + `ValidateOnStart` ile eklenir; yeni anahtar README ve `docs/GLOSSARY.md` §6'ya işlenir.
