# StockFlow — Agent Rehberi

## Proje Özeti
**StockFlow**, küçük ve orta ölçekli işletmeler için kategori, ürün, müşteri, tedarikçi, satış/satın alma siparişi ve stok hareketlerini yöneten bir mini ERP'dir; staj MVP'sinden .NET Backend / Fullstack-Lite portföy projesine, DESIGN v2'nin faz kapılarıyla (§2.2–§2.3) dönüştürülmektedir. Temel değeri: Draft siparişler stoğu etkilemez, Confirm işlemi sipariş durumunu, stokları ve hareket geçmişini tek SQL transaction'da tutarlı biçimde değiştirir.

- **Tek doğru kaynak:** `docs/DESIGN.md` (ürün + tasarım). Normatiftir: kod ondan saparsa hatalı olan koddur. Yalnız belgedeki "Değişiklik kuralı"nın üç yoluyla güncellenir (kullanıcının açık onayı, faz PR'ının ayrıntılı gereksinimleri (GATE-03), anlamı değiştirmeyen düzeltme); her değişiklik PR açıklamasında listelenir.
- **Teknoloji (DESIGN §3.1):** .NET 10 · ASP.NET Core MVC + Razor + Bootstrap · EF Core 10 + SQL Server (geliştirmede LocalDB) · cookie tabanlı ASP.NET Core Identity · xUnit + `Microsoft.AspNetCore.Mvc.Testing` + NetArchTest.
- **Çözüm:** `StockFlow.slnx` → `StockFlow.Domain/` (entity'ler), `StockFlow.Application/` (Service'ler, DTO'lar, port'lar), `StockFlow.Infrastructure/` (EF Core, port implementasyonları, migration, Identity, seeder), `StockFlow.Web/` (tek MVC host: Controllers, ViewModels, Mapping, Views) ve `StockFlow.Tests/`. Bağımlılık yönü proje referansları ve NetArchTest ile zorlanır ([DEC-007](docs/DECISIONS.md)).
- **Yol haritası:** `docs/roadmap.md` kullanıcının kişisel planıdır; yön için okunur, kullanıcı açıkça istemedikçe düzenlenmez.

## Değişmez Kurallar

1. **DESIGN'a sadakat:** DESIGN'da çelişki, eksiklik, belirsizlik ya da daha iyi bir alternatif görürsen sessizce varsayım yapma ve sessizce uygulama; gerekçesiyle kullanıcıya sor veya öner. Onaylanan kararları `docs/DECISIONS.md`'ye kaydet; karar ürün davranışını veya kapsamı etkiliyorsa ilgili `docs/DESIGN.md` bölümünü de aynı değişiklikte güncelle.
2. **Dil ayrımı:** Kod, dosya/dizin adları, tip/metot/değişken isimleri, tablo/sütun, enum ve hata kodları **İngilizce**dir (`docs/GLOSSARY.md`). Kullanıcıya görünen arayüz metinleri, doğrulama mesajları ve belgeler **Türkçe**dir; enum/sınıf adları UI'a sızdırılmaz.
3. **Katman sınırları (DESIGN §3.2):** Controller → Service → port → `ApplicationDbContext`. Controller port veya `ApplicationDbContext` kullanmaz ve iş kuralı içermez; invariant'lar ve durum geçişleri `StockFlow.Domain` entity metotlarındadır (public setter yok); `StockFlow.Application`'daki Service girdiyi doğrular, kayıtları yükler, kilit/transaction sınırını yönetir, Domain davranışını çağırıp kalıcılaştırır; Service veriye yalnız port'larla erişir ve DTO ile konuşur. Form girdisi ve ekran çıktısı ViewModel'dir; Entity kullanıcı girdisi veya response modeli olamaz.
4. **Sunucu yetkili kaynaktır:** Birim fiyat (`Product.Price` snapshot'ı), sipariş toplamı, stok yeterliliği ve durum geçişi yalnızca sunucuda hesaplanır; istemciden gelen değerlere güvenilmez. Yetki hem UI'da hem endpoint seviyesinde (`AppRoles`) uygulanır.
5. **Sipariş ve stok bütünlüğü (DESIGN §7):** Draft stok değiştirmez. Confirm; doğrulamalar tamamlandıktan sonra stokları, `StockMovement` kayıtlarını ve `Order.Status`'u tek atomik transaction'da yazar; herhangi bir hata kısmi değişiklik bırakmaz. `Confirmed` ve `Cancelled` terminaldir. Geçmişi olan kayıt fiziksel olarak silinmez.
6. **Güvenlik ve gizlilik:** Secret, parola, connection string, token veya gereksiz kişisel veri kaynak koda, `appsettings*.json`'a, belgeye, örnek çıktıya ya da loga yazılmaz; mevcut hassas değerler cevaplarda tekrarlanmaz, yalnızca konum ve risk türü belirtilir. Kullanıcıya güvenli mesaj, loga sorgulanabilir structured bağlam; production'da stack trace yok.
7. **Kapsam disiplini (DESIGN §2):** Bir bileşen yalnızca DESIGN §2'deki faz kapısı açıldığında eklenir (önceki fazın kanıtı yeşil + fazın DEC kayıtları `Onaylandı`). MediatR, CQRS, generic Repository/Unit of Work, AutoMapper ve mikroservis bilinçli olarak eklenmez; DESIGN §2.4'teki diğer bileşenler açık kapsam kararı olmadan eklenmez. Kapı dışı bir ihtiyaç önce DESIGN + `DEC` ile açılır, sonra koda geçilir.
8. **Oturum disiplini ve canlı bağlam:** Her kodlama oturumuna `docs/ARCHITECTURE.md` ile `docs/DECISIONS.md` dizinini okuyarak başla ve dokunduğun alanın DEC kayıtlarını aç; dokunduğun yolun `.agents/rules/` dosyasını oku ve kodu doğrudan inceleyerek belgeleri doğrula. Tek görevin kapsamından taşma. Bağlam kodla birlikte yaşar: görevi kapatmadan önce testleri çalıştır, değişikliklerine bakarak `AGENTS.md`, `CLAUDE.md`, `docs/` ve `.agents/rules/` dosyalarını kendi değerlendirmenle gözden geçir ve gerekirse yalnızca güncelleme değil, bağlam dosyası **oluşturma, bölme, birleştirme, taşıma ve silme** de yap; değişiklik kodla aynı PR'a girer ve görev özetinde "Bağlam değişiklikleri" olarak raporlanır. Her bağlam dosyası aşağıdaki Hızlı Referans Haritası'nda (kural dosyaları ayrıca `CLAUDE.md` eşlemesinde) listelenir. `docs/DESIGN.md` kapsamı, bu Değişmez Kurallar, kısıtları gevşeten değişiklikler, `DEC` onayı ve `docs/roadmap.md` kullanıcı onayı gerektirir. Ayrıntı, boyut bütçeleri ve sağlık kontrolü: `.agents/rules/workflow-and-docs.md`.

## Git Akışı
- `main`'e doğrudan commit atılmaz; `type/kisa-aciklama` biçiminde branch (`feat/`, `fix/`, `docs/`, `test/`, `chore/`, `refactor/`) açılır ve değişiklik PR ile birleştirilir.
- Commit mesajları Conventional Commits: `type(scope): açıklama` (ör. `fix(orders): reject confirm on terminal status`).
- Commit/push öncesinde `scripts/validate-repository-hygiene.ps1` staged içerikle geçmelidir.

## Doğrulama Komutları

```powershell
dotnet restore StockFlow.slnx
dotnet build StockFlow.slnx --no-restore
dotnet test StockFlow.slnx --no-restore
dotnet format StockFlow.slnx --verify-no-changes --no-restore
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/validate-repository-hygiene.ps1
```

İlişkisel testler çalışan Docker (Linux konteyner modu) gerektirir; SQL Server'ı Testcontainers başlatır ([DEC-011](docs/DECISIONS.md)). Çalıştırılamayan testleri başarılı gibi raporlama.

CI (`.github/workflows/ci.yml`) her `main` push'unda ve PR'da Ubuntu üzerinde aynı sırayı koşar; build `-warnaserror` ile yapılır, yani uyarı ve format sapması CI'ı kırar. Yerelde PR öncesi build'i `-warnaserror` ile de çalıştır.

## Hızlı Referans Haritası

| Konu | Kaynak |
|---|---|
| Ürün özeti, faz kapıları ve kapsam dışı | `docs/DESIGN.md` §1–§2 |
| Teknoloji ve katman sorumlulukları | `docs/DESIGN.md` §3 |
| Rol ve erişim matrisi, güvenlik kuralları | `docs/DESIGN.md` §4 |
| Fonksiyonel gereksinimler (FR-*) | `docs/DESIGN.md` §5 |
| Entity, enum, invariant, silme politikası | `docs/DESIGN.md` §6 |
| Sipariş durumları, atomik onay ve eşzamanlılık (BR-*) | `docs/DESIGN.md` §7 |
| Doğrulama katmanları, hata, logging, test (NFR-*) | `docs/DESIGN.md` §8 |
| Kabul senaryoları (AC-01…AC-24) | `docs/DESIGN.md` §9 |
| Tasarım ödünleşimleri ve bilinen sınırlar | `docs/DESIGN.md` §10 |
| Mevcut kod yapısı, fiziksel şema, build/test taban çizgisi | `docs/ARCHITECTURE.md` |
| Onaylı kararlar (DEC-*) | `docs/DECISIONS.md` |
| Terimler, kod karşılıkları, UI etiketleri | `docs/GLOSSARY.md` |
| Gelecek fazlar (salt-okunur) | `docs/roadmap.md` |
| Kurulum, secret anahtarları, çalıştırma | `README.md` |
| Konu bazlı kodlama kuralları | `.agents/rules/` (`web-mvc`, `services-domain`, `data-persistence`, `testing`, `workflow-and-docs`) |
