# StockFlow — Karar Günlüğü

Bu dosya geliştirme sırasında onaylanan mimari kararları, kütüphane/altyapı seçimlerini ve [DESIGN.md](DESIGN.md) üzerindeki netleştirmeleri kaydeder. `DESIGN.md` ana ürün tanımıdır; ürün davranışını veya kapsamı değiştiren bir karar onaylandığında ilgili `DESIGN.md` bölümü aynı değişiklikte güncellenir.

Kayıtlar hafif **ADR (Architecture Decision Record)** formatındadır; bu dosya repodaki tek karar günlüğüdür ve ayrı bir ADR klasörü açılmaz.

**Ne zaman kayıt açılır:** Ölçüt kararın yeni ya da değişiklik olması değil, gerekçesinin ileride hatırlanması gerekip gerekmediğidir. Şunlardan biri geçerliyse kayıt açılır: (1) değişen karar bir DEC'e dayanıyor; (2) gerçek alternatifler ve bir bedel var, yani karar ileride yeniden sorgulanabilir; (3) karar birden çok alanı veya fazı etkiliyor (mimari, kütüphane, şema, test altyapısı, kapsam). Bunlar dışındaki küçük değişiklikler (etiket, eşik, ifade) kullanıcı onayıyla doğrudan DESIGN'da yapılır ve onay PR açıklamasında belirtilir (DESIGN "Değişiklik kuralı"). Günlük görev notu, geçici hata analizi veya backlog kayıt değildir.

**Kayıt sonradan nasıl değişir:** Kararın anlamını değiştiren gelişme `Netleştirme (tarih, #issue)` maddesi olarak eklenir; anlam tersine dönerse yeni DEC açılır ve eskisi `Geçersiz kılındı (DEC-YYY)` olur. Uygulama durumu (ne nereye taşındı, hangi iş kaldı) kayda yazılmaz; yeri [ARCHITECTURE.md](ARCHITECTURE.md) (§8 onaylı, henüz uygulanmamış kararlar dahil) ve git geçmişidir. Bir maddedeki dosya veya tip yolu eskidiyse anlam değişmeden güncellenir.

**Okuma:** Oturum başında aşağıdaki dizin okunur; yalnız dokunulan alanın kayıtları açılır.

**Durumlar:** `Önerildi` (ajanın yazabileceği taslak; uygulama otoritesi değildir), `Onaylandı` (yalnızca kullanıcı onayıyla), `Geçersiz kılındı (DEC-YYY)`. Kayıtlar silinmez.

## Dizin

| Kayıt | Durum | Özet |
|---|---|---|
| [DEC-001](#dec-001--veritabanı-testlerinde-test-başına-izole-localdb) | Geçersiz kılındı (DEC-011) | Testler LocalDB'de test başına izole veritabanı (yerini DEC-011 aldı). |
| [DEC-002](#dec-002--development-ortamına-kapılı-runtime-demo-verisi) | Onaylandı | Demo verisi yalnız Development + `DemoData:Enabled` iken runtime seeder ile; idempotent. |
| [DEC-003](#dec-003--otomatik-migration-yok-ve-yapılandırmada-fail-fast) | Onaylandı | Açılışta migration yok; secret ve bağlantı yalnız User Secrets/ortamdan, eksikse fail-fast. |
| [DEC-004](#dec-004--hafif-bağlam-sistemi-ve-designmd) | Onaylandı | Hafif bağlam sistemi: AGENTS/CLAUDE, `.agents/rules/`, dört kanonik belge; roadmap kullanıcının. |
| [DEC-005](#dec-005--canlı-bağlam-yaşam-döngüsü-ve-tek-karar-günlüğü) | Onaylandı | Ajan bağlam dosyalarını oluşturup bölebilir; katmanlı yetki ve tek karar günlüğü. |
| [DEC-006](#dec-006--design-v2-faz-kapılı-portföy-kapsamı) | Onaylandı | DESIGN v2: faz kapıları (GATE-01…04), iki katmanlı kapsam dışı listesi. |
| [DEC-007](#dec-007--yalın-4-projeli-modüler-monolit-ve-aggregatee-özel-portlar) | Onaylandı | Domain / Application / Infrastructure / Web projeleri ve aggregate'e özel port'lar; generic repository, MediatR, AutoMapper yok. |
| [DEC-008](#dec-008--stok-eşzamanlılığı-rowversion-ve-sıralı-pesimistik-kilit) | Onaylandı | `Product`/`Order` RowVersion, Order → Product artan `Id` sıralı UPDLOCK; çakışma `Conflict` (409). |
| [DEC-009](#dec-009--sipariş-modeli-tek-tablo-ve-tph-saleorder--purchaseorder) | Onaylandı | Tek `Orders` tablosu + TPH `SaleOrder`/`PurchaseOrder` (Faz 3). |
| [DEC-010](#dec-010--hibrit-kimlik-doğrulama-mvc-için-cookie-apiv1-için-jwt-bearer-ve-refresh-token) | Onaylandı | MVC cookie, `/api/v1` JWT + rotasyonlu refresh token (Faz 4). |
| [DEC-011](#dec-011--testcontainers-mssql-ile-test-başına-izole-veritabanı) | Onaylandı | Testler Testcontainers MSSQL'de, koşu başına tek konteyner, test başına veritabanı; Docker şart. |
| [DEC-012](#dec-012--faz-gereksinimlerinin-ilgili-prda-eklenmesi) | Onaylandı | Fazın ayrıntılı FR/BR/AC maddeleri ilgili kapsamı uygulayan PR'da eklenir. |
| [DEC-013](#dec-013--sql-kısıt-ihlallerinin-tipli-sonuca-eşlenmesi) | Onaylandı | SQL unique/FK ihlalleri ön kontrolle aynı tipli `ServiceError`'a eşlenir; kategori adı benzersiz değil. |
| [DEC-014](#dec-014--stok-hareket-defteri-opsiyonel-sipariş-bağı-genişletilmiş-türler-ve-açılış-bakiyesi-geçişi) | Onaylandı | Stok defteri: dokuz hareket türü, opsiyonel sipariş bağı, `OpeningBalance` ve backfill. |
| [DEC-015](#dec-015--çoklu-serviceerror-sonucu-ve-bütün-formlarda-alan-hatalarının-biriktirilmesi) | Onaylandı | `ServiceResult` çoklu hata ve `Field` taşır; bütün formlar alan hatalarını biriktirir. |
| [DEC-016](#dec-016--sipariş-numarası-tür--yıl-sayacı-ve-yeniden-numaralandırma) | Onaylandı | Sipariş numarası `SO/PO-<yıl>-<5 hane>`, kilitli tür + yıl sayacı. |
| [DEC-017](#dec-017--utc-zaman-damgaları-datetime2-saklama-ve-datetimeoffset-çıktı) | Onaylandı | Zaman damgaları `datetime2` UTC saklanır, `DateTimeOffset` olarak çıkar; tarih filtresi yarı-açık. |
| [DEC-018](#dec-018--domain-kural-ihlali-exceptionı-ve-service-ön-kontrolleri) | Onaylandı | Domain ihlalde `DomainRuleViolationException`; Service tipli ön kontrolü korur. |
| [DEC-019](#dec-019--form-düzeyi-iyimser-eşzamanlılık-rowversion-tokenı) | Onaylandı | Ürün ve Draft formlarında form düzeyi RowVersion token'ı; çakışmada 409 (Faz 1 tamamlayıcısı). |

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
- **Durum:** Geçersiz kılındı ([DEC-011](#dec-011--testcontainers-mssql-ile-test-başına-izole-veritabanı))
- **İlgili DESIGN:** §8.3 (NFR-TEST-01, NFR-TEST-03), AC-10
- **Bağlam:** Sipariş ve stok kuralları SQL Server constraint, migration ve transaction davranışına dayanır. EF Core InMemory bunları kanıtlamaz; testlerin geliştirme veya production verisine bağlanması ise veri kaybı ve test sırası riski taşır.
- **Karar:** Veritabanına dokunan xUnit testleri yalnız `(localdb)\MSSQLLocalDB` üzerinde çalışır. Her test `StockFlow_Tests_<guid>` veritabanı oluşturur, migration zincirini uygular ve sonunda veritabanını siler (`SqlServerTestDatabase`, `SqlServerDatabaseTestBase`). Test altyapısı uygulamanın `DefaultConnection`, User Secrets veya ortam bağlantılarını okumaz ve dışarıdan connection string kabul etmez. Migration/silme öncesinde sabit örnek, ad öneki ve GUID son eki doğrulanır; bağlantı Windows tümleşik kimlik doğrulaması kullanır ve pooling kapalıdır. Veritabanı gerektirmeyen testler veritabanı açmaz. LocalDB kullanılamıyorsa testler InMemory'ye veya geliştirme veritabanına düşmeden açıkça başarısız olur.
- **Gerekçe ve Alternatifler:** InMemory hızlıdır fakat ilişkisel davranışı temsil etmez. Paylaşılan test veritabanı reset altyapısı ve sıra bağımlılığı yaratır. Harici SQL Server/Docker çapraz platform için esnektir ancak ek secret ve servis kapsamı gerektirdiği için ilk aşamaya alınmadı. Bedel: testler Windows + LocalDB gerektirir; CI/çapraz platform ihtiyacında bu karar gözden geçirilir ([roadmap.md](roadmap.md) Faz 0).
- **Gözden geçirme sonucu (2026-12-02):** Faz 0'daki Testcontainers (MSSQL) geçişiyle (#102) [DEC-011](#dec-011--testcontainers-mssql-ile-test-başına-izole-veritabanı) bu kaydın yerini aldı. Gerçek SQL Server, test başına izole veritabanı ve uygulama bağlantısının test sürecine yüklenmemesi ilkeleri korundu; LocalDB test hedefi kaldırıldı.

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
- **Netleştirme (2026-12-02):** (1) numaralı maddedeki "ayrıntılı maddeler fazın ilk PR'ında eklenir" ifadesi [DEC-012](#dec-012--faz-gereksinimlerinin-ilgili-prda-eklenmesi) ile netleştirildi: maddeler ilgili kapsamı uygulayan PR'da eklenir.

## DEC-007 · Yalın 4 projeli modüler monolit ve aggregate'e özel port'lar
- **Tarih:** 2026-12-02
- **Durum:** Onaylandı
- **İlgili DESIGN:** §2.3 Faz 2, §2.4.1, §3.3 (ARCH-04…07), §10.1, AC-20
- **Netleştirme (2026-12-03, #110–#113):** Namespace'ler proje ve klasör adını izler; uygulanmış migration'larda ve snapshot'ta yalnız `namespace`/`using` satırları tek seferlik değiştirildi (Up/Down ve string CLR adları korundu). Repository port'ları ortak `ITrackedChanges`'ten türer ama generic CRUD sunmaz; aynı istek kapsamındaki repository'ler tek değişiklik izleyicisini paylaşır. Web ViewModel'leri korunur ve DTO'lara elle eşlenir. Onayda kalıcı taslağın yeniden doğrulanması kaldırıldı; bu kurallar Domain invariant'ları ve şema kısıtlarıyla korunur.
- **Bağlam:** Tek MVC host'ta katmanlar yalnızca namespace düzeyinde; bağımlılık yönünü derleyici zorlamıyor ve 16 Service dosyası `StockFlow.ViewModels.*` tiplerine bağımlı. Faz 2 çözümü projelere bölecek; Faz 4'te Razor UI ve `/api/v1` aynı uygulama çekirdeğini çağıracak. Application'ın veriye EF Core'a bağlanmadan nasıl erişeceği ve hangi kalıpların bilinçli olarak kullanılmayacağı karara bağlanmalıydı ([DEC-006](#dec-006--design-v2-faz-kapılı-portföy-kapsamı)).
- **Karar:** Çözüm dört uygulama projesine ve tek test projesine bölünür:
  - `StockFlow.Domain`: dış NuGet bağımlılığı yok. Entity'ler, invariant'lar, durum geçişleri, stok ve maliyet kuralları burada. `ApplicationUser`'ı bilmez; yalnız `CreatedByUserId` değerini taşır.
  - `StockFlow.Application`: use-case servisleri, request/response DTO'ları ve port arayüzleri. ASP.NET Core MVC ve EF Core'a bağlı değildir.
  - `StockFlow.Infrastructure`: `ApplicationDbContext`, configuration'lar, migration'lar, Identity (`ApplicationUser`), seeder'lar ve port implementasyonları.
  - `StockFlow.Web`: controller'lar, ViewModel'ler, `TurkishDecimalModelBinder`, `/api/v1` uçları ve composition root.
  - Referans yönü: Web → Application + Infrastructure; Infrastructure → Application + Domain; Application → Domain. NetArchTest kurallarıyla test edilir.
  - Veri erişimi aggregate'e özel dar port'larla yapılır. Yazma tarafı için `IOrderRepository`, `IProductRepository` gibi aggregate başına arayüzler, okuma tarafı için DTO döndüren sorgu port'ları (ör. `IProductQueries`) Application'da tanımlanır. Infrastructure bunları EF Core ile uygular; salt-okunur sorgular `AsNoTracking` ve projection kullanmaya devam eder. Transaction sınırı use-case'te kalır ve dar bir transaction port'uyla sağlanır; bu port repository veya genel unit of work değildir.
  - Testler tek `StockFlow.Tests` projesinde kalır (domain, Application, mimari, ilişkisel ve HTTP entegrasyon testleri).
- **Gerekçe ve Alternatifler:**
  - *Tek host'u korumak* elendi: bağımlılık yönü yalnızca gözden geçirmeyle korunur. Mevcut Service → ViewModel bağımlılığı bunun yetmediğini gösterdi.
  - *Application'da `IApplicationDbContext`* elendi: daha az kod gerektirir, ama Application'ı EF Core'a bağlar ve ARCH-05'i gevşetir.
  - *Generic `IRepository<T>` / `IUnitOfWork`* elendi: `DbContext`'i değer üretmeden tekrar eder ve sorgu yeteneğini daraltır. Aggregate'e özel port'lar yalnızca use-case'in ihtiyaç duyduğu işlemleri açar.
  - *MediatR / CQRS ayrımı* elendi: tek süreçli bir uygulamada akış izlenebilirliğini azaltır ve seremoni ekler. Okuma ve yazma port'larının ayrılması ayrı modeller veya veri deposu gerektirmez.
  - *AutoMapper* elendi: açık ve derleyicinin denetlediği mapping tercih edildi.
  - *Mikroservis* elendi: problem boyutu ve tek veritabanı transaction'ı gerektiren atomik onay sözleşmesi buna uygun değil.
  - Bedel: port arayüzleri, implementasyonları ve elle yazılmış mapping kodu.

## DEC-008 · Stok eşzamanlılığı: RowVersion ve sıralı pesimistik kilit
- **Tarih:** 2026-12-02
- **Durum:** Onaylandı
- **İlgili DESIGN:** §2.3 Faz 1, §7.1 (BR-ATOM-01…06), §7.2 (BR-CONC-01…06), §8.2 (NFR-ERR-01, NFR-ERR-04), AC-11, AC-12, §10.2
- **Netleştirme (2026-12-02, #104; 2026-12-04):** #104'te kullanıcı kararıyla formlar `RowVersion` taşımadı ve formlar arası "son yazan kazanır" bilinen sınır olarak kaldı. 2026-12-04'te kullanıcı sınırı çözmeye karar verdi; kapsam, faz ve çakışma davranışı [DEC-019](#dec-019--form-düzeyi-iyimser-eşzamanlılık-rowversion-tokenı)'dadır. Bu kayıttaki kilit ve `Conflict` kararları değişmez.
- **Bağlam:** `OrderService.ConfirmDraftAsync` varsayılan `READ COMMITTED` ile stoğu okuyor, bellekte hesaplıyor ve mutlak değer olarak geri yazıyor. `Product` ve `Order` üzerinde concurrency token veya kilit yok. Aynı ürünü içeren eşzamanlı satış onayları kayıp güncellemeye (overselling), aynı taslağın eşzamanlı çift onayı çift stok düşüşüne ve çift harekete yol açabilir. Faz 3'teki transfer, düzeltme, iade ve maliyet güncellemesi de aynı oku-hesapla-yaz kalıbını kullanacak.
- **Karar:**
  - `Product` ve `Order` `RowVersion` (`IsRowVersion()`) taşır. Düzenleme formlarında son yazanın kazanmasını önler ve Faz 4'teki `ETag`/`If-Match` desteğinin temelidir.
  - Onay ve bütün stok değiştiren akışlar tek transaction içinde önce siparişi, sonra ilgili ürünleri **artan `Id` sırasıyla** `UPDLOCK, ROWLOCK` ipucuyla kilitler. Draft durumu ve stok yeterliliği kilit altında yeniden doğrulanır; ardından entity değiştirmeyen stok denetimi (#113'ten beri `Order.FindConfirmationStockViolations`), entity değişiklikleri, tek `SaveChangesAsync` ve commit gelir. İkinci istek kilidi bekler ve güncel veriyi görür.
  - Deadlock önleme: her akış aynı sırayla kilitler (Order → Product `Id` artan). Faz 3'te depo stokları (ProductId, WarehouseId) artan sırayla, ürünlerden sonra kilitlenir. Kilit ipuçlu sorgular Infrastructure'da kalır.
  - Yeni `ServiceErrorCategory.Conflict` eklenir. `RowVersion` uyuşmazlığı (`DbUpdateConcurrencyException`) ve deadlock kurbanı hatası (SQL 1205) bu kategoriye eşlenir: MVC'de güncel veriyle yeniden oluşturulan güvenli 409, API'de 409 (`If-Match` uyuşmazlığı Faz 4'te 412). Kilit alındıktan sonra fark edilen "sipariş artık Draft değil" ve "stok yetersiz" durumları mevcut `BusinessRule` (409) olarak kalır.
  - Kanıt: gerçek SQL Server üzerinde paralel `Task.WhenAll` testleri. Aynı ürünü içeren iki satış onayı stoğu aşamaz; aynı taslağın iki onayından yalnızca biri başarılı olur. Başarısız tarafta kalıcı durum yeni bir `DbContext` ile doğrulanır.
- **Gerekçe ve Alternatifler:**
  - *Koşullu `UPDATE … WHERE StockQuantity >= @q`* elendi: kilit süresi en kısadır, ama change tracker ve Faz 2 zengin domain modelinin dışında çalışır. Faz 3'teki ağırlıklı ortalama maliyet gibi oku-hesapla-yaz kurallarını zorlaştırır.
  - *Yalnız optimistic concurrency* elendi: kilit yoktur, ama yoğun satılan ürünlerde kullanıcılar sık 409 görür ya da yeniden deneme mantığı gerekir.
  - *`SERIALIZABLE` izolasyon* elendi: range kilitleri ve deadlock olasılığı gereğinden fazladır.
  - Bedel: Infrastructure'da kilit ipuçlu sorgular ve kilit bekleme süresi; bekleme yalnızca aynı ürünleri içeren eşzamanlı onaylarda oluşur.

## DEC-009 · Sipariş modeli: tek tablo ve TPH `SaleOrder` / `PurchaseOrder`
- **Tarih:** 2026-12-02
- **Durum:** Onaylandı
- **İlgili DESIGN:** §2.3 Faz 3, §5.4 (FR-ORD-04/05), §6, §7
- **Bağlam:** Sale ve Purchase bugün tek `Orders` tablosunda; nullable `CustomerId`/`SupplierId` ve `CK_Orders_PartyMatchesType` ile ayrılıyor. Davranış farkları `OrderType` üzerinden dallanan Service koduyla yönetiliyor. Faz 3'te alış maliyeti (Purchase kaleminde kullanıcı girdili birim maliyet), ağırlıklı ortalama maliyet, depo seçimi ve iade davranışları iki tür arasında daha fazla ayrışacak.
- **Karar:**
  - Veritabanında tek `Orders` ve `OrderItems` tablosu korunur; `OrderType` sütunu EF Core TPH ayırıcısı olur (mevcut `Sale = 1`, `Purchase = 2` değerleri).
  - Domain'de soyut `Order` ile `SaleOrder` (Customer zorunlu, satış fiyatı sunucu snapshot'ı) ve `PurchaseOrder` (Supplier zorunlu; Faz 3'te kullanıcı girdili alış birim maliyeti) alt tipleri bulunur. Tipe özel kurallar alt tiplerin davranışındadır.
  - Tipe özel alanlar nullable sütun ve `CK_<Tablo>_<Kural>` constraint'leriyle korunur; `CK_Orders_PartyMatchesType` kalır.
  - `StockMovement.OrderId` FK'sı, birleşik sipariş listesi ve dashboard sorguları ile `UX_Orders_OrderNumber` değişmez.
  - `OrderItem` tek tip kalır; satış fiyatı ile alış maliyeti arasındaki sütun düzeyindeki ayrım Faz 3 Paket 1'in açılışında tanımlanır.
  - Onaylı sipariş iadesi, orijinal siparişe bağlı ayrı bir kayıt olarak modellenir; orijinal sipariş ve hareketleri değişmez. İade durum modeli Faz 3 Paket 4'ün açılışında belirlenir.
- **Gerekçe ve Alternatifler:**
  - *Bugünkü tek entity* elendi: Faz 3 ile birlikte tipe özel kurallar `if`/`switch` dallarına dağılır ve tip bazlı invariant'lar entity tarafından korunamaz.
  - *Ayrı tablolar / aggregate'ler* elendi: en sıkı şemayı verir (non-null taraf FK'ları), ama büyük veri migration'ı gerektirir, `StockMovement` referansını ikiye böler, birleşik liste ve dashboard için UNION ister, Service ve View tekrarını artırır.
  - Bedel: TPH'de tipe özel sütunlar nullable olur; tutarlılık CHECK constraint'leri ve domain invariant'larıyla korunur.

## DEC-010 · Hibrit kimlik doğrulama: MVC için Cookie, `/api/v1` için JWT Bearer ve Refresh Token
- **Tarih:** 2026-12-02
- **Durum:** Onaylandı
- **İlgili DESIGN:** §2.3 Faz 4, §4 (SEC-01…06), §5.1 (FR-AUTH-01)
- **Bağlam:** MVC ekranları cookie tabanlı ASP.NET Core Identity kullanıyor (`.StockFlow.Auth`, 8 saat kayan süre). Faz 4'teki `/api/v1` istemcileri token tabanlı kimlik doğrulama gerektirir. İki şemanın birbirine karışmaması, API'nin login yönlendirmesi ve CSRF yüzeyi taşımaması, token iptal ve saklama politikasının netleşmesi gerekiyordu.
- **Karar:**
  - Policy scheme: `/api/v1/*` istekleri JWT Bearer ile, diğer bütün istekler mevcut Identity cookie'siyle doğrulanır. API cookie kabul etmez ve login sayfasına yönlendirmez; kimliksiz istek 401, yetkisiz istek 403 döner.
  - Access token: JWT, HS256, 15 dakika ömür; `sub`, `role` ve `jti` claim'leri. İmza anahtarı `Jwt:SigningKey` (en az 32 bayt), `Jwt:Issuer` ve `Jwt:Audience` yalnız User Secrets veya ortam değişkeninden gelir; eksik veya geçersizse uygulama `ValidateOnStart` ile değer göstermeden açılışta durur ([DEC-003](#dec-003--otomatik-migration-yok-ve-yapılandırmada-fail-fast) ile uyumlu).
  - Refresh token: 256 bit kriptografik rastgele değer, 7 gün **mutlak** ömür. `RefreshTokens` tablosunda yalnızca SHA-256 özeti saklanır (kullanıcı, aile kimliği, oluşturma/bitiş/iptal zamanı, yerine geçen token).
  - Rotasyon: her yenileme yeni bir token üretir, eskisini iptal eder. İptal edilmiş bir token yeniden kullanılırsa aynı ailedeki bütün token'lar iptal edilir.
  - İptal: `/revoke` ucu; parola sıfırlama, rol değişikliği ve hesap kilitlenmesi kullanıcının bütün refresh token'larını iptal eder.
  - `AppRoles` yetkileri ve Identity lockout politikası API uçlarında da uygulanır. Token, refresh token ve imza anahtarı loglanmaz, yanıtlarda tekrarlanmaz.
- **Gerekçe ve Alternatifler:**
  - *RS256 asimetrik anahtar* elendi: token'ları yalnızca aynı uygulama doğruluyor; anahtar çifti yönetimi ek yük getirir. Harici bir doğrulayıcı ihtiyacı doğarsa yeniden değerlendirilir.
  - *ASP.NET Core Identity'nin opak bearer token'ları (`MapIdentityApi`)* elendi: daha az kod gerektirir, ama Minimal API uçlarına bağlar, JWT hedefinden sapar ve süre, rotasyon ve iptal politikası üzerindeki kontrolü azaltır.
  - *API'de cookie kimlik doğrulaması* elendi: CSRF koruması gerektirir ve tarayıcı dışı istemcilere uygun değildir.
  - Bedel: refresh token tablosu, rotasyon ve iptal mantığı ile ek yapılandırma anahtarları.

## DEC-011 · Testcontainers MSSQL ile test başına izole veritabanı
- **Tarih:** 2026-12-02
- **Durum:** Onaylandı
- **İlgili DESIGN:** §2.3 Faz 0, §8.3 (NFR-TEST-01, NFR-TEST-03), AC-10, §10
- **Bağlam:** [DEC-001](#dec-001--veritabanı-testlerinde-test-başına-izole-localdb) ilişkisel testleri Windows `(localdb)\MSSQLLocalDB`'ye bağlıyordu. Faz 0'ın bitiş kanıtı Ubuntu CI'da bütün testlerin yeşil olmasını istiyor (#102, #103). Gerçek SQL Server ve test başına izolasyon ilkeleri korunarak test altyapısının çapraz platform çalışması gerekiyordu.
- **Karar:**
  - Veritabanına dokunan testler `Testcontainers.MsSql` ile başlatılan bir SQL Server konteynerinde çalışır. İmaj sabit bir etikettir (`SqlServerTestContainer.Image`, şu an `mcr.microsoft.com/mssql/server:2022-CU28-ubuntu-22.04`).
  - Test koşusu başına tek konteyner vardır. İlk veritabanı testi konteyneri tembel olarak başlatır; süreç sonunda Testcontainers kaynak temizleyicisi (Ryuk) konteyneri kaldırır. Veritabanı gerektirmeyen testler konteyner başlatmaz.
  - İzolasyon modeli değişmez: her test `StockFlow_Tests_<guid>` veritabanı oluşturur, migration zincirini uygular ve sonunda yalnız bu veritabanını siler (`SqlServerTestDatabase`, `SqlServerDatabaseTestBase`).
  - Bağlantı bilgisi yalnızca konteyner nesnesinden gelir. Test altyapısı uygulamanın `DefaultConnection`'ını, User Secrets'ı veya ortamdan connection string'i okumaz; kodda parola yazılmaz. Migration ve silme öncesinde hedefin bu koşunun konteyner adresi olduğu, ad öneki ve GUID son eki, tümleşik kimlik doğrulamanın ve pooling'in kapalı olduğu doğrulanır.
  - Docker erişilemezse veritabanı testleri InMemory'ye, SQLite'a veya geliştirme veritabanına düşmeden, Docker gereksinimini söyleyen açık bir Türkçe mesajla başarısız olur; atlanmaz.
  - LocalDB'ye geri dönüş yoktur. Yerel geliştirmede de Docker (Linux konteyner modu) gerekir. Uygulamanın kendi geliştirme veritabanı LocalDB olarak kalabilir; bu karar yalnızca testleri kapsar.
- **Gerekçe ve Alternatifler:**
  - *LocalDB'yi korumak* elendi: Linux ve CI'da çalışmaz.
  - *Ortam değişkeniyle isteğe bağlı LocalDB geri dönüşü* elendi: iki yol ve iki güvenlik doğrulaması bakımı gerektirir, test sürecinin ortamdan yapılandırma okumasına yol açar ve yerel koşu ile CI arasında motor farkı yaratır.
  - *Dışarıdan verilen paylaşılan SQL Server (CI servis konteyneri)* elendi: bağlantı secret'ı ve ortam yapılandırması gerektirir; yerel ve CI kurulumları ayrışır.
  - *Test başına ayrı konteyner* elendi: izolasyonu artırmaz (veritabanı zaten test başına ayrı), her test için onlarca saniyelik başlatma maliyeti getirir.
  - *EF Core InMemory / SQLite* elendi: constraint, transaction ve migration davranışını kanıtlamaz.
  - Bedel: testler çalışan Docker gerektirir ve ilk koşuda imaj indirilir.

## DEC-012 · Faz gereksinimlerinin ilgili PR'da eklenmesi
- **Tarih:** 2026-12-02
- **Durum:** Onaylandı
- **İlgili DESIGN:** §2.2 (GATE-03), belge başlığı "Değişiklik kuralı"
- **Bağlam:** GATE-03, fazın ilk PR'ının fazın bütün ayrıntılı FR/BR/AC maddelerini DESIGN'a eklemesini istiyordu. Faz 1 altı bağımsız işten oluşuyor (#104–#109). İlk iş (#104, eşzamanlılık) yalnız kendi maddelerini kanıtlayabiliyordu. Diğer maddeleri önceden yazmak ek karar gerektiriyordu (ör. sipariş numarası biçimi, `DateTimeOffset` şema geçişi) ve bu maddeler kanıtsız kalacaktı.
- **Karar:** Bir fazın ayrıntılı FR/BR/AC maddeleri, ilgili kapsamı uygulayan PR'da DESIGN'a eklenir ve aynı PR'daki kod ve testlerle kanıtlanır. Fazın ilk PR'ı ayrıca bağlam dosyalarının faz boyunca nasıl değişeceğini planlar (kural glob'ları, yeni kural dosyası/belge). Faz kapsamı [DEC-006](#dec-006--design-v2-faz-kapılı-portföy-kapsamı) ile onaylı kalır. Kapı koşulları (GATE-01, GATE-02) değişmez.
- **Gerekçe ve Alternatifler:**
  - *GATE-03'ü harfiyen uygulamak* elendi: ilk PR, uygulamadığı işlerin gereksinimlerini kanıtsız yazar ve henüz verilmemiş kararları öne çeker. DESIGN de kod gerçeğinden kopar.
  - *GATE-03 metnine dokunmadan yalnız ilgili maddeleri eklemek* elendi: kural ile uygulama sessizce ayrışırdı.
  - Bedel: fazın bütün gereksinimleri, fazın son PR'ı birleşene kadar DESIGN'da tek seferde görünmez. Faz kapsamı §2.3 tablosunda özetli olarak durmaya devam eder.

## DEC-013 · SQL kısıt ihlallerinin tipli sonuca eşlenmesi
- **Tarih:** 2026-12-02
- **Durum:** Onaylandı
- **İlgili DESIGN:** §2.3 Faz 1, §8.2 (NFR-ERR-02, NFR-ERR-05), AC-13, §10.2
- **Netleştirme (2026-12-03, #111):** Kısıt adı ve `SqlException` Application'a girmez: Infrastructure adı `PersistenceConstraint` değerine çevirir, her işlem beklediği değerleri `ExpectedSaveFailures` ile `ServiceError`'a eşler.
- **Bağlam:** Service ön kontrolleri (`AnyAsync`) ile yazım arasındaki yarışta SQL Server benzersizlik (2601/2627) veya FK (547) hatası veriyor ve istek HTTP 500 dönüyordu (#105). İş tanımı kategori adını da örnek veriyordu; oysa kategori adında benzersizlik kuralı yok. Ayrıca FK ihlali yalnız silmede değil, ürün yazılırken kategorinin silinmesinde de oluşuyor.
- **Karar:**
  - Eşleme `SqlError.Number` ile türü, kısıt adıyla (`UX_*`, `FK_*`) alan ve hata kodunu belirler. `SqlError` kısıt adını ayrı alanda taşımadığı için ad, mesajdaki ilk kısıt tanımlayıcısından okunur (`Data/SqlServerConstraintViolation.cs`); mesaj cümleleri karşılaştırılmaz.
  - Her işlem yalnız beklediği kısıtları tipli hataya eşler (`ExpectedSaveFailures`). Listede olmayan kısıt (CHECK dahil) ve diğer SQL hataları loglanıp yeniden fırlatılır.
  - Yarışın sonucu ön kontrolle aynıdır: yinelenen SKU `Validation`; geçmişi oluşan kaydın silinmesi `BusinessRule`; ürün yazılırken silinen kategori `category.not_found` (NotFound, formda alan hatası, 400).
  - Kategori adı benzersiz yapılmaz; şema ve ürün davranışı değişmez.
- **Gerekçe ve Alternatifler:**
  - *`UX_Categories_Name` eklemek* elendi: DESIGN böyle bir kural istemiyor; migration mevcut yinelenen adlarda başarısız olur.
  - *Her FK ihlalini `BusinessRule` yapmak* elendi: yazım sırasında kaybolan kategori "geçmişi olan kayıt silinemez" kuralı değildir ve ön kontrolden farklı bir sonuç üretirdi.
  - *Kısıt ihlallerini ortak bir exception filtresiyle HTTP katmanında çevirmek* elendi: hata kodu ve alan seçimi domain bilgisidir ve Service sözleşmesinde kalmalıdır (DESIGN §3.2).
  - Bedel: eşlenen kısıt adları kodda sabittir (`Data/DatabaseConstraintNames`); şemayla uyum testle korunur. Yeni benzersiz indeks veya FK ekleyen iş eşlemesini de eklemelidir.

## DEC-014 · Stok hareket defteri: opsiyonel sipariş bağı, genişletilmiş türler ve açılış bakiyesi geçişi
- **Tarih:** 2026-12-02
- **Durum:** Onaylandı
- **İlgili DESIGN:** §2.3 Faz 1, §5.2 (FR-PROD-06/07), §5.5 (FR-STOCK-02…08), §6, §6.1, §6.3, AC-14, §10.2
- **Bağlam:** Ürün açılış stoğu hareket üretmiyordu ve `StockMovement.OrderId` zorunluydu; hareket toplamı `Product.StockQuantity`'yi kanıtlayamıyordu (#106). Yeni türlerin saklanan değerleri, türe göre sipariş bağı, açılış hareketinin silme politikasına etkisi ve mevcut verinin deftere taşınma biçimi karara bağlanmalıydı.
- **Karar:**
  - `StockMovementType` dokuz değer taşır ve saklanan `int` değerleri kalıcı sözleşmedir: `PurchaseIn = 1`, `SaleOut = 2` (eski `StockIn`/`StockOut`'un yeniden adlandırılması; mevcut satırlar güncellenmez), `OpeningBalance = 3`, `AdjustmentIn = 4`, `AdjustmentOut = 5`, `ReturnIn = 6`, `ReturnOut = 7`, `TransferIn = 8`, `TransferOut = 9`. Yön ve sipariş bağı `Entities/StockMovementTypeExtensions` içinde tek C# kaynağındadır.
  - `StockMovement.OrderId` opsiyoneldir (FK `Restrict` korunur). `CK_StockMovements_OrderReference_MatchesType`: alış, satış ve iade (1, 2, 6, 7) siparişe bağlıdır; açılış, düzeltme ve transfer (3, 4, 5, 8, 9) siparişsizdir. İade hareketinin orijinal siparişe bağlanması [DEC-009](#dec-009--sipariş-modeli-tek-tablo-ve-tph-saleorder--purchaseorder) ile uyumludur; Faz 3 Paket 4 farklı bir bağ gerektirirse yeni migration ile değişir.
  - Yeni ürünün başlangıç stoğu > 0 ise ürünle aynı `SaveChangesAsync` (tek transaction) içinde siparişsiz bir `OpeningBalance` hareketi yazılır; stok 0 ise hareket yazılmaz.
  - Silme politikası katıdır: `OpeningBalance` dahil her hareket ürünün fiziksel silinmesini engeller (FR-PROD-06 değişmez). Stoğu 0 açılan ve geçmişi olmayan ürün silinebilir kalır.
  - Backfill (`ExpandStockMovementLedger` migration'ı): her ürün için fark = `StockQuantity − (giriş toplamı − çıkış toplamı)`. Fark > 0 ise tek siparişsiz `OpeningBalance` yazılır (tarih: ürünün en eski hareketi, hareketi yoksa migration anı; açıklama "Defter geçişi: açılış bakiyesi."). Fark < 0 yalnız elle bozulmuş veride oluşur; migration `THROW 50001` ile durur, transaction geri alınır ve veri elle incelenir. Bu, seed verisi değil mevcut satırları dönüştüren tek seferlik geçiştir ([DEC-002](#dec-002--development-ortamına-kapılı-runtime-demo-verisi) seed yasağı korunur).
  - Migration'ın `Down`'u eski şemaya dönerken siparişsiz veya yeni türlü hareketleri siler (eski şema bunları temsil edemez).
- **Gerekçe ve Alternatifler:**
  - *Issue sırasıyla yeniden numaralandırma (`OpeningBalance = 1` …)* elendi: mevcut satırları `UPDATE` ile yeniden eşlemeyi gerektirir, ek risk getirir ve değer üretmez.
  - *Yalnız açılışı olan ürünün hareketiyle birlikte silinmesi* elendi: "geçmişi olan kayıt silinmez" kuralını gevşetir ve defter kaydını fiziksel olarak yok eder.
  - *Negatif farkı `AdjustmentOut` ile kapatmak* elendi: tutarsız veriyi sessizce "düzeltir"; sorunun kaynağı görünmez olur.
  - *İade hareketinde sipariş bağını serbest bırakmak* elendi: kısıt Faz 3'e kadar zayıf kalırdı.
  - Bedel: açılış stoklu ürün oluşturulduğu anda silinemez; yanlış girilen açılış stoğu Faz 3'teki düzeltme akışıyla giderilir.

## DEC-015 · Çoklu `ServiceError` sonucu ve bütün formlarda alan hatalarının biriktirilmesi
- **Tarih:** 2026-12-03
- **Durum:** Onaylandı
- **İlgili DESIGN:** §2.3 Faz 1, §5.5 (FR-STOCK-04), §8.2 (NFR-ERR-06, NFR-ERR-07), AC-15, AC-16, §10.1
- **Netleştirme (2026-12-04, #114):** Kullanıcı kararıyla aşağıdaki "`Field` boşsa controller hata kodundan alana eşler" kuralı kaldırıldı: forma ait her hata `Field`'ı Service'te doldurur, alanı olmayan hata model düzeyinde gösterilir. Formla düzeltilebilen ret `Validation` veya `Field` taşıyan hatadır. HTTP durum kodları bu adımda kullanıcı kararıyla değiştirilmedi (#161). Başarısız olamayan salt-okunur sorgular `ServiceResult` yerine DTO döner.
- **Bağlam:** `ServiceResult` tek hata taşıyordu ve onay reddi eksik ürün bilgisini gizliyordu (#107). İş tanımı çoklu hata desteğini istiyor, ama hangi Service'lerin hataları biriktireceğini söylemiyordu.
- **Karar:** Kategori, ürün, müşteri, tedarikçi ve sipariş taslağı doğrulamalarının tamamı alan hatalarını biriktirir (kullanıcı kararı). Sözleşme: `ServiceResult` / `ServiceResult<T>` bir `Errors` listesi taşır; `Error` ilk öğedir ve tek hatalı `Failure(ServiceError)` aynen kalır. `ServiceError` isteğe bağlı `Field` (girdi modeline göre alan yolu) alır; boşsa controller hata kodundan alana eşler. Bir sonuçtaki hatalar aynı kategoridedir.
- **Gerekçe ve Alternatifler:**
  - *Yalnız sipariş taslağı* ve *sipariş + ürün* kapsamları elendi: formlar arasında farklı davranış bırakırdı.
  - *Karışık kategorili sonuç* elendi: HTTP durumu ve görünüm seçimi hataların sırasına bağlı olurdu.
  - Bedel: farklı kategorideki hatalar (ör. biçim hatası ile bulunamayan kategori) aynı yanıtta görünmez.
- **Netleştirme (2026-12-04, #161):** Sipariş taslağı formunda bulunamayan taraf veya kalem ürünü (`NotFound` kategorisi, alan adlı) form reddidir: aynı form girilen değerler ve seçim listeleriyle HTTP 400 döner (NFR-ERR-06). Silinmiş kategori için ürün formundaki davranışla (NFR-ERR-05) aynıdır; kaydın kendisinin bulunamaması 404 kalır.

## DEC-016 · Sipariş numarası: tür + yıl sayacı ve yeniden numaralandırma
- **Tarih:** 2026-12-03
- **Durum:** Onaylandı
- **İlgili DESIGN:** §2.3 Faz 1, §5.4 (FR-ORD-09), §5.6 (FR-QUERY-06), §6, §6.2, AC-17, AC-18, §10.1
- **Bağlam:** Sipariş numarası 32 karakterlik hex GUID'di; okunamıyor ve konuşulamıyordu (#108). İş tanımı `SO-<yıl>-<5 hane>` / `PO-<yıl>-<5 hane>` biçimini, eşzamanlı oluşturmada benzersiz ve boşluksuza yakın üretimi ve mevcut kayıtlar için bir karar istiyordu; üretim mekanizması, mevcut veri, "arama" kapsamı ve demo verisi açık bırakılmıştı.
- **Karar (kullanıcı seçimleri):**
  - Üretim kilitli sayaç tablosuyladır: `OrderNumberCounters (Type, Year, LastValue)`, PK `(Type, Year)`. Draft oluşturma transaction'ı içinde satır `UPDLOCK, HOLDLOCK` ile artırılır; satır yoksa 1 ile eklenir (`HOLDLOCK` anahtar aralığını kilitlediği için yılın ilk eşzamanlı istekleri çakışmaz). Kilit ipuçlu SQL `Data/SqlServerConcurrency.ReserveNextOrderNumberSequenceAsync` içindedir. Rollback sırayı da geri alır; yalnız fiziksel silinen Draft boşluk bırakır.
  - Yıl, sipariş tarihiyle aynı andaki `TimeProvider` UTC yılıdır; yeni yıl yeni sayaç satırıdır (yıllık sıfırlama). Sıra en az beş hanedir; 99999'dan sonra hane sayısı büyür ve hata verilmez (`nvarchar(32)` yeter). Biçim `Entities/OrderNumberFormat` içindedir.
  - Mevcut siparişler `SequentialOrderNumbers` migration'ında tür + `YEAR(OrderDate)` içinde `(OrderDate, Id)` sırasıyla yeniden numaralanır; siparişe bağlı hareketlerin açıklamasındaki eski numara yenisiyle değiştirilir; sayaçlar son değerle tohumlanır. `Down` sayaç tablosunu düşürür, eski GUID'leri geri getirmez. Bu, mevcut satırları dönüştüren tek seferlik geçiştir ([DEC-002](#dec-002--development-ortamına-kapılı-runtime-demo-verisi) seed yasağı korunur).
  - Sipariş listesine sipariş numarasıyla kısmi arama eklenir (FR-QUERY-06).
  - Demo katalog aynı biçime geçer; demo seeder sayaç satırlarını aynı transaction'da yazar ve sayaç tablosu doluysa da atlar.
- **Gerekçe ve Alternatifler:**
  - *SQL `SEQUENCE`* elendi: kilitsizdir, ama rollback numara yakar (boşluk) ve yıllık sıfırlama tür ve yıl başına dinamik sequence ya da zamanlanmış iş gerektirir.
  - *`MAX(OrderNumber) + 1`* elendi: kilitsiz okumada yarışır; kilitli hâli sipariş tablosunda aralık kilidi gerektirir ve numarayı metinden ayrıştırır.
  - *GUID'leri korumak* elendi: ekranlarda kalıcı olarak iki biçim kalırdı.
  - *Demo için `DEMO-` önekini korumak* elendi: demo ekranları üretimden farklı görünürdü.
  - Bedel: aynı tür ve yıldaki Draft oluşturmaları commit'e kadar birbirini bekler; geçmiş GUID'ler geri alınamaz.

## DEC-017 · UTC zaman damgaları: `datetime2` saklama ve `DateTimeOffset` çıktı
- **Tarih:** 2026-12-03
- **Durum:** Onaylandı
- **İlgili DESIGN:** §2.3 Faz 1, §5.6 (FR-QUERY-07), §5.8 (FR-UX-04), §6.2, AC-19
- **Bağlam:** Stok hareketi çıktısı UTC `DateTimeOffset` taşırken sipariş ve dashboard modelleri `DateTimeKind.Unspecified` ham `DateTime` taşıyordu; bitiş tarihi filtresi `<= 23:59:59.9999999` idi (#109). `DateTimeOffset`'in veritabanı şemasına da taşınıp taşınmayacağı açık bir karardı ([DEC-012](#dec-012--faz-gereksinimlerinin-ilgili-prda-eklenmesi)).
- **Karar (kullanıcı seçimi: saklama değişmez):**
  - `Order.OrderDate` ve `StockMovement.MovementDate` entity'de `DateTime`, veritabanında `datetime2` kalır; saklanan değer UTC sözleşmesidir (yazımlar `TimeProvider`'dan, SQL varsayılanı `SYSUTCDATETIME()`). Migration yoktur.
  - Bütün sipariş, dashboard ve stok hareketi çıktı modelleri anı `DateTimeOffset` (`*Utc` adlı alan) olarak taşır. Çeviri yalnız `UtcDateTimePolicy.FromStorage` ile sorgu projection'ında yapılır.
  - Tarih aralığı filtreleri `UtcDateTimePolicy.StartInclusive` / `EndExclusive` ile yarı-açıktır; `DateOnly.MaxValue` bitişinde üst sınır yoktur.
- **Gerekçe ve Alternatifler:**
  - *Sütunları ve entity'leri `datetimeoffset`'e geçirmek* elendi: bütün değerler zaten UTC olduğu için offset sütunu bilgi eklemez; iki sütun, indeksler, varsayılanlar ve mevcut veri için migration gerektirir ve iş tanımının kapsamını aşar.
  - *EF Core value converter ile `DateTimeKind.Utc` işaretlemek* elendi: garanti tipte görünmez; yeni bir çıktı modeli yine offset'siz `DateTime` taşıyabilirdi. `DateTimeOffset` alanları testle zorlanır (`ViewModelTimestampTypeTests`).
  - Bedel: UTC garantisi veritabanı tipinde değil yazım sözleşmesindedir; yeni zaman damgası alanı aynı çeviriyi kullanmalıdır.

## DEC-018 · Domain kural ihlali exception'ı ve Service ön kontrolleri
- **Tarih:** 2026-12-03
- **Durum:** Onaylandı
- **İlgili DESIGN:** §2.3 Faz 2, §3.2 (ARCH-01), §3.3 (ARCH-04), §6.2, §8.1, §10.1, AC-04, AC-22
- **Netleştirme (2026-12-03, #113):** Kullanıcı kararıyla sipariş kalemlerinin ve onay stoklarının ön kontrolü Domain'in değiştirmeyen sorgularından okunur (`Order.FindDraftViolation` / `FindReplaceItemsViolation`, `Order.FindConfirmationStockViolations`, `Product.CanAdjustStock`); fırlatan metotlar aynı kod yolunu kullanır ve Service kural aritmetiğini tekrarlamaz, yalnız sorgu sonucunu tipli `ServiceResult`'a çevirir.
- **Bağlam:** #112 entity'leri veri taşıyıcısından davranış sahibi modele çeviriyor. Domain'in ihlali nasıl bildireceği, Service'in mevcut tipli `ServiceResult` sözleşmesinin ([DEC-015](#dec-015--çoklu-serviceerror-sonucu-ve-bütün-formlarda-alan-hatalarının-biriktirilmesi)) nasıl korunacağı ve `private set` sonrasında test fixture'ları ile demo verisinin nasıl kurulacağı karara bağlanmalıydı.
- **Karar (kullanıcı seçimleri):**
  - Invariant'lar ve durum geçişleri Domain entity metotlarındadır (`Order.CreateDraft/ChangeParty/ReplaceItems/Confirm/Cancel/EnsureDeletable`, `Product.Create/UpdateDetails/AdjustStock`, `Category`/`Customer`/`Supplier` `Create` + güncelleme, `OrderNumberCounter.Create`). Stok yalnız `Product.AdjustStock` ile değişir ve aynı çağrı eşleşen `StockMovement`'ı yazar.
  - Domain ihlalde kararlı `DomainRule` değeri taşıyan `DomainRuleViolationException` fırlatır; mesaj güvenli Türkçe metindir. Domain'in kendi kuralları için `ServiceResult` kullanılmaz.
  - Service girdi doğrulaması, kayıt yükleme, kilit/transaction ve kalıcılaştırmadan sorumludur; bütün mevcut tipli ön kontrollerini (çoklu alan hataları, stok planlaması, durum kontrolü) korur. Normal akışta Domain exception'ı oluşmaz; oluşursa programlama hatasıdır ve merkezi hata middleware'ine bırakılır.
  - Entity'lerde public veya `init` setter ve public parametresiz kurucu yoktur (NetArchTest dışı yansıma testi, AC-22). Test fixture'ları ve demo kataloğu Domain factory'leriyle kurulur; Confirmed fixture'lar `Confirm` ile stok ve hareket üretir. Domain'in bilinçli olarak reddettiği satırları deneyen şema/CHECK testleri ve keyfi hareket satırı isteyen sorgu testleri ham SQL kullanır.
- **Gerekçe ve Alternatifler:**
  - *Domain'in `Result` döndürmesi* elendi: her davranışın çağrısına sonuç denetimi ekler ve Service'in zaten ürettiği tipli hatayı ikinci kez kurar; Domain'in `ServiceResult`'ı bilmesi katman yönünü bozar.
  - *Yalnız exception, Service ön kontrolsüz* elendi: exception'ı `ServiceError`'a çevirmek için ek eşleme gerekir ve DEC-015'in çoklu alan hatası davranışı kaybolur.
  - *Fixture'lar için `internal set` + `InternalsVisibleTo`* elendi: kapsülleme testlerde delinir ve uygulamanın üretemeyeceği durumlar fixture'larda yaşamaya devam ederdi.
  - Bedel: aynı kural Service ön kontrolünde ve Domain korumasında iki kez ifade edilir; sınırlar (`MonetaryAmount`, uzunluk sabitleri) Domain'de tek kaynaktır ve Service bunlara başvurur. Sipariş toplamı ve onay stok yeterliliği için bu çift ifade #113'te Domain sorgularıyla kaldırıldı (uygulama notu).

## DEC-019 · Form düzeyi iyimser eşzamanlılık: `RowVersion` token'ı
- **Tarih:** 2026-12-04
- **Durum:** Onaylandı
- **İlgili DESIGN:** §2.3 Faz 1, §7.2 (BR-CONC-01, BR-CONC-06), §8.2 (NFR-ERR-04), §10.2
- **Bağlam:** [DEC-008](#dec-008--stok-eşzamanlılığı-rowversion-ve-sıralı-pesimistik-kilit) `Product` ve `Order`'a `RowVersion` ekledi, ancak #104'te formlar bu token'ı taşımadı. Satır sürümü yalnız aynı istek içinde doğrulanıyor: iki kullanıcı aynı kaydı farklı zamanlarda açıp kaydederse son kaydeden ilkinin değişikliğini uyarısız eziyor; onay da sayfa açıldığından beri değişmiş kalemleri uyguluyor. Bu durum DESIGN §10.2'de bilinen sınırdı.
- **Karar (kullanıcı seçimleri):**
  - Sınır kabul edilmez, çözülür (#163). Kapsam: ürün düzenleme formu, Draft düzenleme formu ve Draft onay / iptal / silme sayfaları. Category, Customer ve Supplier `RowVersion` taşımadığı için kapsam dışıdır; şema değişmez.
  - GET, kaydın `RowVersion`'ını forma koyar; POST bunu geri getirir ve Service beklenen sürümü `*Request` ile alır. Uyuşmazlık mevcut `Conflict` kategorisidir (`product.concurrency_conflict`, `order.concurrency_conflict`; MVC'de 409). Sipariş akışlarında kilit sırası (Order → Product) değişmez.
  - Düzenleme formunda çakışma: "kayıt siz açtıktan sonra değişti" uyarısı; girilen değerler korunur, güncel değerler gösterilir ve token güncellenir; ikinci gönderim bilinçli olarak üzerine yazar. Eylem sayfası güncel sipariş verisiyle yeniden gösterilir; sipariş artık Draft değilse Details gösterilir.
  - Faz: Faz 1'in tamamlayıcısıdır ve Faz 3 kapısı açılmadan kapanır. Faz 4'teki `ETag`/`If-Match` (#131) aynı token'ı kullanır. Ayrıntılı BR/AC maddeleri uygulayan PR'da eklenir (GATE-03).
- **Gerekçe ve Alternatifler:**
  - *Bilinen sınır olarak bırakmak* elendi: sessiz veri kaybı ve görülmeden onaylanan sipariş, stok bütünlüğü iddiasıyla çelişir.
  - *Yalnız düzenleme formları* elendi: onay sayfası, kullanıcının görmediği kalemleri stoğa yansıtabilirdi.
  - *Bütün kayıtlar (Category/Customer/Supplier dahil)* elendi: bu tablolar eşzamanlı stok etkisi taşımaz; migration ve ek token yükü değer üretmez.
  - *Faz 4'te #131 ile birlikte* elendi: MVC'deki sınır API fazına kadar sürerdi; token biçimi yine de ortak kalır.
  - *Çakışmada güncel veriyi yükleyip girdiyi atmak* elendi: kullanıcının emeğini kaybettirir ve mevcut `Conflict` kuralıyla (form girdileri korunur) çelişir.
  - Bedel: ilgili InputModel'lerde gizli alan, Service isteklerinde beklenen sürüm ve ek ilişkisel/pipeline testleri.
