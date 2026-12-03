---
trigger: glob
globs: "StockFlow/Data/**, StockFlow/Options/**, StockFlow/Program.cs, StockFlow/appsettings*.json, StockFlow/Properties/**"
description: "EF Core kalıcılık, migration, seed ve yapılandırma kuralları: Fluent configuration, constraint'ler, migration disiplini, kapılı seed'ler ve secret yönetimi."
---

# Veri, Migration ve Yapılandırma Kuralları

## EF Core modeli (DESIGN §6, docs/ARCHITECTURE.md §4)
- Mapping yalnızca `Data/Configurations/<Entity>Configuration.cs` içinde Fluent API ile yapılır; entity sınıflarına veri anotasyonu ekleme.
- Para alanları `decimal(18,2)`; uzunluklar mevcut sınırlarla (ViewModel doğrulaması ve Service kurallarıyla aynı) tanımlanır.
- Tek tablo invariant'ları CHECK constraint (`CK_<Tablo>_<Kural>`), benzersizlik `UX_<Tablo>_<Alanlar>`, sorgu indeksleri `IX_<Tablo>_<Alanlar>` adını taşır.
- Bütün FK'lar `DeleteBehavior.Restrict`; cascade silme ekleme. Geçmiş koruması hem FK hem Service kuralıyla sağlanır.
- Kısıt ihlali sınıflandırması yalnız `Data/SqlServerConstraintViolation.cs` içindedir. Bir Service'in yarışabileceği benzersiz indeks veya FK eklenir ya da yeniden adlandırılırsa `Data/DatabaseConstraintNames.cs`, Service eşlemesi ve şema adı testi aynı değişiklikte güncellenir ([DEC-013](../../docs/DECISIONS.md)).
- Zaman damgaları UTC'dir (`SYSUTCDATETIME()` varsayılanı).
- Eşzamanlı yazılan entity'ler (`Product`, `Order`) `byte[] RowVersion` taşır ve configuration'da `IsRowVersion()` ile eşlenir (BR-CONC-01).
- Kilit ipuçlu SQL (`WITH (UPDLOCK, ROWLOCK)`, sayaçta `UPDLOCK, HOLDLOCK`) yalnızca `Data/SqlServerConcurrency.cs` içindedir; Service'ler `LockOrderForUpdateAsync` / `LockProductsForUpdateAsync` / `ReserveNextOrderNumberSequenceAsync` kullanır, ham SQL yazmaz. Bu metotlar açık transaction ister ve önceden izlenen varlığı kilit sonrası yeniden yükler ([DEC-008](../../docs/DECISIONS.md)).

## Migration disiplini
- Uygulanmış migration dosyalarını (`Migrations/2026*.cs`, `*.Designer.cs`) ve model snapshot'ı elle düzenleme. Model değişikliği yeni migration ile yapılır:
  `dotnet ef migrations add <PascalCaseAd> --project StockFlow/StockFlow.csproj --startup-project StockFlow/StockFlow.csproj`
- Üretilen migration'ı oku: beklenmeyen drop/rename, veri kaybı veya yanlış constraint varsa düzelt ve kullanıcıya bildir.
- Uygulama migration'ı otomatik uygulamaz ([DEC-003](../../docs/DECISIONS.md)); `Program.cs`'e `Database.Migrate()` ekleme.
- Şema değiştiğinde `docs/ARCHITECTURE.md` §4 ve gerekiyorsa `docs/DESIGN.md` §6 aynı değişiklikte güncellenir.

## Seed'ler ([DEC-002](../../docs/DECISIONS.md), SEC-02)
- `HasData` veya migration içinde seed verisi yok. Identity ve demo verisi runtime seeder'larla yüklenir. Mevcut satırları yeni şemaya dönüştüren tek seferlik backfill SQL'i yalnız onaylı bir DEC ile migration'a yazılır ve eski şemadan veriyle test edilir (ör. [DEC-014](../../docs/DECISIONS.md) açılış farkı, [DEC-016](../../docs/DECISIONS.md) sipariş numaralarının yeniden numaralandırılması).
- Seeder'lar idempotenttir: tekrar çalıştırma kopya üretmez, mevcut kaydı silmez/ezmez, parola değiştirmez.
- Demo seed yalnız `Development` + `DemoData:Enabled=true`; domain tablolarından biri (sipariş numarası sayaçları dahil) doluysa tamamen atlar; sayaçları siparişlerle birlikte yazar; tek transaction ve tek `SaveChangesAsync`. Demo kişi/şirket verileri kurgusal, iletişim değerleri `@example.com`/güvenli örneklerdir.

## Yapılandırma ve secret'lar (SEC-04, NFR-OPS-02)
- `appsettings*.json` içine connection string, e-posta, parola veya anahtar yazma; değerler User Secrets (`dotnet user-secrets`) veya ortam değişkeninden gelir.
- Zorunlu yapılandırma eksikse açılışta fail-fast; hata mesajı anahtar adını söyler, değeri asla göstermez.
- Yeni options sınıfı `Options/` altında, `SectionName` sabitiyle ve gerekiyorsa `IValidateOptions<T>` + `ValidateOnStart` ile eklenir; yeni anahtar README ve `docs/GLOSSARY.md` §6'ya işlenir.
