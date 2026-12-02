# StockFlow — Karar Günlüğü

Bu dosya geliştirme sırasında onaylanan mimari kararları, kütüphane/altyapı seçimlerini ve [DESIGN.md](DESIGN.md) üzerindeki netleştirmeleri kaydeder. `DESIGN.md` ana ürün tanımıdır; ürün davranışını veya kapsamı değiştiren bir karar onaylandığında ilgili `DESIGN.md` bölümü aynı değişiklikte güncellenir.

Kayıtlar hafif **ADR (Architecture Decision Record)** formatındadır; bu dosya repodaki tek karar günlüğüdür ve ayrı bir ADR klasörü açılmaz.

**Ne zaman kayıt açılır:** Kalıcı ve başka görevleri etkileyen bir mimari, kütüphane, şema, test altyapısı veya kapsam kararı gerektiğinde. Günlük görev notu, geçici hata analizi veya backlog kayıt değildir.

**Durumlar:** `Önerildi` (ajanın yazabileceği taslak; uygulama otoritesi değildir), `Onaylandı` (yalnızca kullanıcı onayıyla), `Geçersiz kılındı (DEC-YYY)`. Kayıtlar silinmez.

## Yeni Kayıt Şablonu

```markdown
## DEC-XXX · Kısa karar başlığı
- **Tarih:** YYYY-AA-GG
- **Durum:** Önerildi | Onaylandı | Geçersiz kılındı (DEC-YYY)
- **İlgili DESIGN:** §X.Y, gereksinim kimlikleri
- **Bağlam:** Hangi belirsizlik veya teknik ihtiyaç bu kararı gerektirdi?
- **Karar:** Ne seçildi?
- **Gerekçe ve Alternatifler:** Neden bu seçenek? Hangi alternatifler neden elendi?
```

---

## Kararlar

## DEC-001 · Veritabanı testlerinde test başına izole LocalDB
- **Tarih:** 2026-08-24
- **Durum:** Onaylandı
- **İlgili DESIGN:** §8.3 (NFR-TEST-01, NFR-TEST-03), AC-10
- **Bağlam:** Sipariş ve stok kuralları SQL Server constraint, migration ve transaction davranışına dayanır. EF Core InMemory bunları kanıtlamaz; testlerin geliştirme veya production verisine bağlanması ise veri kaybı ve test sırası riski taşır.
- **Karar:** Veritabanına dokunan xUnit testleri yalnız `(localdb)\MSSQLLocalDB` üzerinde çalışır. Her test `StockFlow_Tests_<guid>` veritabanı oluşturur, migration zincirini uygular ve sonunda veritabanını siler (`SqlServerTestDatabase`, `SqlServerDatabaseTestBase`). Test altyapısı uygulamanın `DefaultConnection`, User Secrets veya ortam bağlantılarını okumaz ve dışarıdan connection string kabul etmez. Migration/silme öncesinde sabit örnek, ad öneki ve GUID son eki doğrulanır; bağlantı Windows tümleşik kimlik doğrulaması kullanır ve pooling kapalıdır. Veritabanı gerektirmeyen testler veritabanı açmaz. LocalDB kullanılamıyorsa testler InMemory'ye veya geliştirme veritabanına düşmeden açıkça başarısız olur.
- **Gerekçe ve Alternatifler:** InMemory hızlıdır fakat ilişkisel davranışı temsil etmez. Paylaşılan test veritabanı reset altyapısı ve sıra bağımlılığı yaratır. Harici SQL Server/Docker çapraz platform için esnektir ancak ek secret ve servis kapsamı gerektirdiği için ilk aşamaya alınmadı. Bedel: testler Windows + LocalDB gerektirir; CI/çapraz platform ihtiyacında bu karar gözden geçirilir ([roadmap.md](roadmap.md) Faz 0).

## DEC-002 · Development ortamına kapılı runtime demo verisi
- **Tarih:** 2026-09-03
- **Durum:** Onaylandı
- **İlgili DESIGN:** §2.1, NFR-OPS-02
- **Bağlam:** Dashboard, filtreleme ve sayfalama akışlarını gösterebilmek için gerçekçi veri gerekiyordu; ancak demo verinin şemaya karışması veya mevcut kayıtları ezmesi kabul edilemezdi.
- **Karar:** Demo veri EF Core `HasData`/migration verisi değildir; Identity seed'inden sonra çalışan `DemoDataSeeder` tarafından runtime'da yüklenir. Yalnızca `Development` ortamında ve `DemoData:Enabled=true` iken çalışır (varsayılan kapalı, Production'da asla). Yedi domain tablosundan herhangi biri doluysa hiçbir kayda dokunmadan atlar. Boş veritabanında bütün katalog tek `Serializable` transaction ve tek `SaveChangesAsync` ile yazılır. Yalnız Confirmed siparişler stok etkisi ve hareket üretir. Bütün kişi/şirket adları kurgusal, iletişim değerleri `@example.com` gibi güvenli örneklerdir.
- **Gerekçe ve Alternatifler:** `HasData` şemayı ve migration zincirini demo veriye bağlar; SQL betiği tekrarlanabilirlik ve stok matematiği garantisi vermez. Runtime seeder idempotent, kapılı ve test edilebilirdir.

## DEC-003 · Otomatik migration yok ve yapılandırmada fail-fast
- **Tarih:** 2026-08-24
- **Durum:** Onaylandı
- **İlgili DESIGN:** SEC-02, SEC-04, NFR-OPS-01, NFR-OPS-02
- **Bağlam:** Bağlantı dizesi ve başlangıç kullanıcı parolaları kaynak kontrolüne girmemeli; şema değişikliği ise sessizce uygulama açılışında gerçekleşmemeliydi.
- **Karar:** Uygulama açılışta migration uygulamaz; şema `dotnet ef database update` ile bilinçli olarak güncellenir. `ConnectionStrings:DefaultConnection` ve dört `IdentitySeed` değeri (Admin/Employee e-posta ve parola) yalnızca User Secrets veya ortam değişkeninden gelir; eksik veya geçersizse uygulama hassas değer göstermeden açılışta durur (`ValidateOnStart`, açıklayıcı exception). Identity seeder idempotenttir; mevcut kullanıcının parolasını değiştirmez veya hesabı silmez.
- **Gerekçe ve Alternatifler:** Açılışta otomatik migration production'da kontrolsüz şema değişikliği riski taşır. Varsayılan/örnek parolalarla açılış güvenlik açığı yaratır. Bedel: kurulum birkaç manuel adım gerektirir (README'de belgelidir).

## DEC-004 · Hafif bağlam sistemi ve DESIGN.md
- **Tarih:** 2026-12-02
- **Durum:** Onaylandı
- **İlgili DESIGN:** Belge başlığı, §2.2
- **Bağlam:** Önceki ajan bağlam sistemi (`docs/ai/` altında yedi belge, `context-manifest.json`, front-matter `review_triggers`, handoff kaydı, `docs/adr/` ve `scripts/validate-agent-context.ps1`) bakım yükü yüksek ve ajan odaklıydı. Proje portföy projesine dönüşüyor; belgelerin insan okuyucu için de anlamlı olması gerekiyor.
- **Karar:** Yalın bir bağlam modeli benimsendi: kısa `AGENTS.md` (değişmez kurallar + referans haritası), Claude Code için `CLAUDE.md` (`AGENTS.md` importu), konu/glob tabanlı `.agents/rules/`, ve dört kanonik belge — `docs/DESIGN.md` (normatif ürün + tasarım; eski `product-spec.md` yerine), `docs/ARCHITECTURE.md` (bugünkü kod haritası; eski `current-state.md`, `architecture.md` ve `database-schema.md` yerine), `docs/DECISIONS.md` (bu dosya; eski ADR klasörü yerine, ADR-0002 → DEC-001), `docs/GLOSSARY.md`. Manifest, handoff ve bağlam doğrulama betiği kaldırıldı. Tarihsel DOCX sözleşmesi ve `docs/presentation/` paketi depodan çıkarıldı (git geçmişinde duruyor). `docs/roadmap.md` kullanıcının kişisel yol haritasıdır: içeriği yalnız kullanıcı değiştirir; ajanlar onu yön için okur. Bu geçişte yalnızca eski belgelere verdiği atıflar yeni yapıya çevrildi.
- **Gerekçe ve Alternatifler:** Ayrıntılı manifest ve doğrulama betiği belge sayısı az olduğunda değer üretmiyor; bunun yerine görev sonunda bağlam belgelerinin ajan tarafından değerlendirilerek güncellenmesi kuralı esas alındı. `PRD.md` yerine `DESIGN.md` adı, ürün gereksinimleriyle birlikte tasarım ödünleşimlerini de taşıdığı ve portföy okuyucusuna hitap ettiği için seçildi. Ayrı bir `PLAN.md` ve `DEPLOYMENT.md` açılmadı: plan rolünü `roadmap.md` üstleniyor, deployment henüz yok.

## DEC-005 · Canlı bağlam yaşam döngüsü ve tek karar günlüğü
- **Tarih:** 2026-12-02
- **Durum:** Onaylandı
- **İlgili DESIGN:** —
- **Bağlam:** DEC-004 ajana görev sonunda yalnızca mevcut bağlam dosyalarını güncelleme yetkisi veriyordu. Roadmap fazları (proje ayrımı, REST API, Docker) kural glob'larını geçersiz kılacak ve yeni bağlam dosyaları gerektirecek; bu yetkiyle bağlam yapısal olarak eskirdi. Ayrıca ADR ve DEC'in aynı repoda birlikte bulunup bulunmayacağı netleştirilmeliydi.
- **Karar:** Ajan görev sonunda bağlam dosyalarını güncellemenin yanında oluşturabilir, bölebilir, birleştirebilir, taşıyabilir ve silebilir (`.agents/rules/workflow-and-docs.md` → Bağlam yaşam döngüsü). Güvenceler: boyut bütçeleri; her dosyanın `AGENTS.md` haritasında (kural dosyalarının ayrıca `CLAUDE.md` eşlemesinde) listelendiği tek dizin kuralı; üç yetki katmanı (serbest / serbest ama raporlanır / kullanıcı onayı); görev sonu sağlık kontrolü ve özetteki "Bağlam değişiklikleri" bölümü; bağlam değişikliklerinin kodla aynı PR'da olması. `DESIGN.md` kapsamı, değişmez kurallar, kısıt gevşetme, `DEC` onayı ve `roadmap.md` kullanıcı onayı gerektirir; ajan kararları `Önerildi` durumunda taslaklayabilir. Repodaki tek karar günlüğü `DECISIONS.md`'dir; ayrı ADR klasörü açılmaz.
- **Gerekçe ve Alternatifler:** Yalnızca güncelleme yetkisi yapısal kaymayı (boş glob, eksik kural dosyası) çözmez. Sınırsız yetki ise bağlam şişmesine ve ajanın kısıtları kendi lehine gevşetmesine açıktır; katmanlı yetki bu iki riski dengeler. Manifest ve doğrulama betiği yeniden eklenmedi (DEC-004); kontrol listesi yetersiz kalırsa link/glob denetleyen küçük bir betik ayrıca değerlendirilir. ADR + DEC birlikte aynı amaca hizmet edip kararları iki yere dağıtacağı için tek günlük seçildi.

## DEC-006 · DESIGN v2: faz kapılı portföy kapsamı
- **Tarih:** 2026-12-02
- **Durum:** Onaylandı
- **İlgili DESIGN:** Belge başlığı, §1, §2.2–§2.4 (GATE-01…04, SCOPE-03), §3.1, §3.3, §10
- **Bağlam:** DESIGN 1.2, staj MVP sözleşmesiydi ve yol haritasının açtığı bileşenlerin (proje ayrımı, çoklu depo, maliyet, REST API, JWT, Docker vb.) çoğunu `[KAPSAM DIŞI]` veya `[BONUS]` sayıyordu. SCOPE-03 gereği hiçbir faz bu kapsam resmîleşmeden koda geçemezdi. Fazların nasıl açılacağı, hangi bileşenlerin kalıcı olarak dışarıda kalacağı ve ayrıntılı gereksinimlerin ne zaman yazılacağı belirsizdi.
- **Karar:** DESIGN 2.0'a yükseltildi. (1) Roadmap Faz 0–6 ve opsiyonel Faz 3.5'in kapsamı onaylıdır ve `[FAZ-n]` olarak etiketlenir. Bir faz; önceki fazın "bittiğinin kanıtı" yeşilken ve fazın dayandığı mimari DEC kayıtları `Onaylandı` iken başlar. Fazın ayrıntılı FR/BR/AC maddeleri fazın ilk PR'ında DESIGN'a eklenir (GATE-01…04). (2) Dışlama iki katmanlıdır: MediatR, CQRS ayrımı, generic Repository/Unit of Work, AutoMapper ve mikroservis **bilinçli olarak eklenmez** (§2.4.1). FluentValidation, mesajlaşma, Redis/caching, background service, SPA/Blazor, SignalR, gRPC, Kubernetes, ödeme ve kargo **açık karar olmadan eklenmez** (§2.4.2). Controller tabanlı veya Minimal API seçimi Faz 4 açılışına bırakıldı. (3) `[BONUS]` etiketi ve bonus backlog kaldırıldı; her bonus maddesi ilgili faza taşındı (optimistic concurrency → Faz 1, stok düzeltmesi → Faz 3, API/OpenAPI → Faz 4, Docker → Faz 6). (4) §10'daki her tercih ve bilinen sınır onu değiştirecek faza bağlandı. (5) `AGENTS.md` Değişmez Kural 7 ile `.agents/rules/` içindeki kapsam ifadeleri faz kapısına göre yeniden yazıldı. Faz 0'ın dört mühendislik kararı (4 projeli mimari, stok eşzamanlılığı, `SaleOrder`/`PurchaseOrder` modeli, hibrit kimlik doğrulama) bu kayda dahil değildir; ayrı DEC kayıtları olarak açılır ve Faz 1–4 kapılarının açılış koşuludur.
- **Gerekçe ve Alternatifler:** Faz 1–6'nın bütün FR/BR/AC maddelerini şimdi yazmak elendi: DESIGN aşırı büyür ve her faz başlarken kod gerçeğine göre yeniden yazılması gerekir. Her faz için ayrıca bir "faz açılış" DEC'i istemek elendi: kapsam zaten bu kayıtla onaylıdır, ek kayıt bilgi üretmeden süreç yükü getirir. Bütün dışlamaları tek kalıcı listede toplamak da elendi: mimari olarak reddedilen kalıplar ile yalnızca henüz ihtiyaç duyulmayan bileşenler farklı kesinlikte kararlardır.
