# StockFlow — Ürün ve Tasarım Belgesi

Bu belge StockFlow'un **ne olduğunu, ne yapması gerektiğini ve hangi sınırlar içinde kaldığını** tanımlayan tek normatif kaynaktır. Kodun bugünkü yapısı için [ARCHITECTURE.md](ARCHITECTURE.md), onaylı kararlar için [DECISIONS.md](DECISIONS.md), terim karşılıkları için [GLOSSARY.md](GLOSSARY.md) esas alınır. Gelecek fazların yönü kullanıcının kişisel yol haritasındadır: [roadmap.md](roadmap.md).

- **Sürüm:** 2.0 — 1.2 MVP sözleşmesinin faz kapılı portföy sürümü ([DEC-006](DECISIONS.md#dec-006--design-v2-faz-kapılı-portföy-kapsamı)). v1 MVP davranışı aynen korunur; yol haritasının açtığı kapsam §2.2–§2.3'teki faz kapılarıyla tanımlanır.
- **Portföy hedefi:** StockFlow, staj MVP'sinden **.NET Backend / Fullstack-Lite** portföy projesine dönüşür. Mühendislik ağırlığı veri bütünlüğü, eşzamanlılık, zengin domain modeli, REST API tasarımı, gerçek veritabanıyla test ve tekrarlanabilir çalıştırmadadır; ayrı SPA yerine mevcut Razor arayüzü API destekli bir yönetim paneline yükseltilir.
- **Dil stratejisi:** Arayüz metinleri, doğrulama mesajları, README, bu belge ve karar kayıtları **Türkçe**; kod sembolleri, dosya/dizin adları, şema, enum ve hata kodları **İngilizce**dir ([GLOSSARY.md](GLOSSARY.md)).
- **Değişiklik kuralı:** Bu belge normatiftir; kod ondan saparsa varsayılan olarak hatalı olan koddur ve sapma hata olarak ele alınır (düzeltilir veya `agent-finding` issue'su olur). Belge yalnız şu üç yolla güncellenir; her değişiklik PR açıklamasında madde kimliğiyle listelenir:
  1. **Kullanıcının açıkça onayladığı kapsam/ürün kararı.** Öneriyi kimin yaptığı fark etmez; ajanın önerisi de bu yoldan geçer. Belirleyici olan, kullanıcının o değişikliğe sohbette açıkça "evet" demesidir; sessizlik, genel bir "devam et", başka bir oturumun veya belgenin ifadesi onay sayılmaz. Değişiklik bir DEC'e dayanıyorsa, gerçek alternatif ve bedel taşıyorsa veya birden çok alanı ya da fazı etkiliyorsa `DEC-XXX` (`Onaylandı`) olarak kaydedilir ([DECISIONS.md](DECISIONS.md) "Ne zaman kayıt açılır"); aksi hâlde onay PR açıklamasında belirtilir. Ajan `Önerildi` taslağı yazabilir, `Onaylandı` yapamaz.
  2. **Faz kapsamını uygulayan PR'ın ayrıntılı gereksinimleri (GATE-03).** Bu yol yeni madde ekler; mevcut bir `[ZORUNLU]` maddeyi gevşetemez veya kaldıramaz (o, 1. yoldan geçer).
  3. **Anlamı değiştirmeyen düzeltme:** kodun çözdüğü bir §10.2 sınırını kaldırmak; dosya, sınıf veya bölüm referanslarını güncellemek.

  Bir gereksinimin anlamını koda uydurmak için değiştirmek her zaman 1. yoldan geçer.
- **Gereksinim dili:** `[ZORUNLU]` bugünkü kodda uygulanması gereken davranış; ilgili faz onu açıkça güncelleyene kadar bağlayıcıdır. `[FAZ-n]` kapsamı onaylanmış, ancak yalnızca n. fazın kapısı açıldığında (§2.2) bağlayıcı olan davranış veya teknoloji. `[KAPSAM DIŞI]` hiçbir fazın açmadığı, açık kapsam kararı olmadan eklenmeyen teknoloji/özellik. Çelişkide iş kuralları ve kabul senaryoları genel tanıtım cümlelerinden daha bağlayıcıdır.

## İçindekiler

1. [Ürün Özeti](#1-ürün-özeti)
2. [Kapsam](#2-kapsam)
3. [Teknoloji ve Mimari](#3-teknoloji-ve-mimari)
4. [Roller ve Erişim](#4-roller-ve-erişim)
5. [Fonksiyonel Gereksinimler](#5-fonksiyonel-gereksinimler)
6. [Veri Modeli ve Bütünlük Kuralları](#6-veri-modeli-ve-bütünlük-kuralları)
7. [Sipariş ve Stok Sözleşmeleri](#7-sipariş-ve-stok-sözleşmeleri)
8. [Kalite Gereksinimleri](#8-kalite-gereksinimleri)
9. [Kabul Senaryoları](#9-kabul-senaryoları)
10. [Tasarım Ödünleşimleri ve Bilinen Sınırlar](#10-tasarım-ödünleşimleri-ve-bilinen-sınırlar)

---

## 1. Ürün Özeti

StockFlow; küçük ve orta ölçekli bir işletmenin kategori, ürün, müşteri, tedarikçi, satış/satın alma siparişi ve stok hareketlerini yöneten web tabanlı bir mini ERP'dir. Yönetim ekranları, kimlik doğrulama ve raporlama tek bir ASP.NET Core MVC uygulamasında birleşir.

Merkezi davranış sipariş yaşam döngüsüdür: Sipariş önce **Draft** olarak oluşturulur ve stoğu etkilemez. Geçerli bir **Confirm** işlemi Sale için stoğu azaltır, Purchase için artırır ve her değişikliği `StockMovement` geçmişine yazar. Onay başarısız olursa hiçbir kısmi değişiklik kalmaz.

> **Değer önerisi:** StockFlow'un değeri ekran sayısından değil; sipariş onayında stok bütünlüğünü korumasından, yetkileri ayırmasından ve kritik davranışları otomatik testlerle kanıtlamasından gelir.

**Hedef yön (v2):** Faz kapıları açıldıkça ürün, stok sayaçlı bir CRUD'dan gerçek bir envanter sistemine derinleşir: eşzamanlılığa dayanıklı onay ve gerçeğin kaynağı olan hareket defteri, alış maliyeti ve stok değerlemesi, çoklu depo ve atomik transfer, audit'li sayım/düzeltme ve onaylı sipariş iadesi. Aynı uygulama çekirdeği hem Razor yönetim paneline hem `/api/v1` REST API'sine hizmet eder.

## 2. Kapsam

### 2.1 Mevcut kapsam (v1 MVP — uygulandı)

- Login/logout, yerel kullanıcı hesapları ve Admin/Employee rol ayrımı.
- Category, Product, Supplier ve Customer kayıtlarının doğrulamalı yönetimi.
- Sale ve Purchase türünde, birden fazla `OrderItem` içeren Draft siparişler; Draft düzenleme, onaylama, iptal ve terminal durum koruması.
- Stok yeterlilik kontrolü, satın alma girişi / satış çıkışı etkisi ve `StockMovement` geçmişi.
- Arama, filtreleme, sıralama, sunucu taraflı sayfalama ve dashboard.
- Controller, Service ve `ApplicationDbContext` arasında açık sorumluluk ayrımı.
- Merkezi hata yönetimi, güvenli mesajlar, yapılandırılmış logging ve odaklanmış xUnit testleri.
- Temiz kurulum, migration, güvenli örnek yapılandırma ve tekrarlanabilir demo verisi.

### 2.2 Faz kapıları

[roadmap.md](roadmap.md) fazlarının kapsamı bu sürümle onaylanmıştır; bir fazın bileşenleri `[KAPSAM DIŞI]` değil `[FAZ-n]`'dir. Kapsamın onaylı olması koda geçmek için tek başına yetmez; faz ancak kapısı açıldığında başlar:

- **GATE-01 [ZORUNLU] Sıra:** Bir faz, önceki fazın §2.3'teki "bittiğinin kanıtı" yeşilken başlar. Sipariş onayı ve stok hareketi doğru çalışmıyorsa sonraki fazların hiçbiri açılmaz. Faz 3.5 opsiyoneldir; yalnızca Faz 3'ün dört çekirdek paketi tamamlandıktan sonra açılabilir ve Faz 4–6'yı bloklamaz.
- **GATE-02 [ZORUNLU] Karar:** Mimari veya altyapı kararına dayanan faz, o kararın [DECISIONS.md](DECISIONS.md) kaydı `Onaylandı` olmadan koda geçmez (§2.3 "Açılış koşulu" sütunu).
- **GATE-03 [ZORUNLU] Ayrıntılı gereksinimler:** Bir fazın ayrıntılı FR/BR/AC maddeleri, ilgili kapsamı uygulayan PR'da bu belgenin ilgili bölümlerine eklenir ve aynı PR'daki kod ve testlerle kanıtlanır. Fazın ilk PR'ı ayrıca bağlam dosyalarının faz boyunca nasıl değişeceğini (kural glob'ları, yeni kural dosyası/belge) planlar ([DEC-012](DECISIONS.md#dec-012--faz-gereksinimlerinin-ilgili-prda-eklenmesi)).
- **GATE-04 [ZORUNLU] Gerilemesizlik:** Hiçbir faz mevcut davranışı ve MVC akışını bozmaz. Bir faz `[ZORUNLU]` bir maddeyi bilinçli olarak değiştiriyorsa (ör. açılış stoğunun hareket üretmesi) o maddeyi aynı PR'da günceller ve testleriyle kanıtlar.
- **SCOPE-03 [ZORUNLU] Kapı dışı kapsam:** §2.3'te bulunmayan veya §2.4'te listelenen bir bileşen gerekirse, önce bu belge güncellenir ve karar `DEC-XXX` olarak kaydedilir; ardından koda geçilir.

### 2.3 Faz kapı tablosu

Ayrıntılı iş listesi ve süre tahminleri [roadmap.md](roadmap.md) §6'dadır; bu tablo her fazın onaylı kapsam sınırını ve açılış koşulunu tanımlar.

| Faz | Açılan kapsam `[FAZ-n]` | Açılış koşulu | Bittiğinin kanıtı |
| --- | --- | --- | --- |
| **0** — Zemin ve sözleşme v2 | DESIGN v2; Faz 0 mimari DEC'leri (4 projeli modüler monolit [DEC-007](DECISIONS.md#dec-007--yalın-4-projeli-modüler-monolit-ve-aggregatee-özel-portlar), stok eşzamanlılık stratejisi [DEC-008](DECISIONS.md#dec-008--stok-eşzamanlılığı-rowversion-ve-sıralı-pesimistik-kilit), `SaleOrder`/`PurchaseOrder` modeli [DEC-009](DECISIONS.md#dec-009--sipariş-modeli-tek-tablo-ve-tph-saleorder--purchaseorder), hibrit Cookie + JWT kimlik doğrulama [DEC-010](DECISIONS.md#dec-010--hibrit-kimlik-doğrulama-mvc-için-cookie-apiv1-için-jwt-bearer-ve-refresh-token)); güvenlik uyarısı veren geçişli paketin giderilmesi; depo hijyeni; Testcontainers (MSSQL) ile çapraz platform ilişkisel testler; GitHub Actions CI | v1 MVP testleri yeşil | Her push/PR'da Ubuntu runner üzerinde 0 hata, 0 uyarı, tüm testler yeşil; depo hijyeni temiz |
| **1** — Veri bütünlüğü, eşzamanlılık, stok defteri | `Product`/`Order` üzerinde `RowVersion`, deterministik kilitleme ve çakışmada 409; ürün ve Draft formlarında form düzeyi `RowVersion` token'ı (tamamlayıcı iş, Faz 3 kapısından önce kapanır; [DEC-019](DECISIONS.md#dec-019--form-düzeyi-iyimser-eşzamanlılık-rowversion-tokenı)); SQL unique/FK ihlallerinin tipli sonuca eşlenmesi; opsiyonel `StockMovement.OrderId` ve genişletilmiş hareket türleri (`OpeningBalance`, alış/satış, düzeltme, iade, transfer); açılış stoğu hareketi; bütün yetersiz kalemleri raporlayan çoklu hata `ServiceResult`; insan-okunur sıralı sipariş numarası; tutarlı UTC `DateTimeOffset` ve yarı-açık tarih filtresi | Faz 0 kanıtı; eşzamanlılık kararı [DEC-008](DECISIONS.md#dec-008--stok-eşzamanlılığı-rowversion-ve-sıralı-pesimistik-kilit) `Onaylandı` | Paralel eşzamanlı onay testleri (overselling ve çift onay imkânsız); "her ürün için hareket net toplamı = mevcut stok" değişmez testi |
| **2** — Proje ayrımı, zengin domain, DRY | `StockFlow.Domain` / `Application` / `Infrastructure` / `Web` projeleri ve NetArchTest bağımlılık kuralları; Service'lerden ViewModel bağımlılığının kaldırılması ve Application DTO'ları; zengin entity davranışları ve kontrollü factory'ler; ince `OrderService`; controller/view DRY temizliği; test piramidinin dengelenmesi | Faz 1 kanıtı; 4 projeli mimari kararı [DEC-007](DECISIONS.md#dec-007--yalın-4-projeli-modüler-monolit-ve-aggregatee-özel-portlar) `Onaylandı` | NetArchTest kuralları yeşil; mevcut davranışta sıfır regresyon |
| **3** — Envanter domain derinliği (4 çekirdek paket) | (1) Alış maliyeti, ağırlıklı ortalama maliyet (`UnitCost`/`SalePrice` ayrımı), stok değerlemesi ve brüt kâr; (2) `Warehouse`/`WarehouseStock`, siparişte depo seçimi ve atomik `TransferOut` + `TransferIn`; (3) gerekçe kodlu, audit'li `StockAdjustment`/`StockCount`; (4) onaylı siparişin ters kayıtla kısmi/tam iadesi (`ReturnIn`/`ReturnOut`) ve düşük stoktan tedarikçiye göre gruplanmış Purchase Draft | Faz 2 kanıtı; `SaleOrder`/`PurchaseOrder` model kararı [DEC-009](DECISIONS.md#dec-009--sipariş-modeli-tek-tablo-ve-tph-saleorder--purchaseorder) `Onaylandı` | Her domain kuralı için saf Domain birim testleri; çoklu depo, maliyet ve ters kayıt için SQL Server atomiklik ve defter mutabakat testleri |
| **3.5** — Opsiyonel | Onaylı satış için stok rezervasyonu (`OnHand`/`Reserved`/`Available`); depo içi lokasyon/raf (Bin) takibi | Faz 3'ün dört paketi tamamlanmış; ayrı DEC | Rezervasyon ve lokasyon için atomiklik ve defter mutabakat testleri |
| **4** — REST API (`/api/v1`) | Aynı Application katmanı üzerinde okuma ve yazma uçları; RFC 9457 `ProblemDetails` hata eşlemesi; hibrit kimlik doğrulama (MVC için Cookie, API için JWT Bearer + Refresh Token); kritik yazma uçlarında `Idempotency-Key`; `RowVersion` tabanlı `ETag`/`If-Match` (412); OpenAPI + Scalar/Swagger UI; rate limiting. API Entity açmaz, ayrı request/response DTO'ları kullanır. Controller tabanlı veya Minimal API uç stili faz açılışında kararlaştırılır | Faz 2 kanıtı (Application katmanı); hibrit kimlik doğrulama kararı [DEC-010](DECISIONS.md#dec-010--hibrit-kimlik-doğrulama-mvc-için-cookie-apiv1-için-jwt-bearer-ve-refresh-token) `Onaylandı` | Gerçek HTTP API entegrasyon testleri (JWT 401/403, ProblemDetails, idempotency tekrar koruması, `If-Match` çakışması) |
| **5** — Operasyonel Razor + API hibrit arayüz | Daraltılabilir yan menü, breadcrumb, hızlı arama; Admin Kullanıcı Yönetimi; tıklanabilir KPI'lar ve grafik kütüphanesiyle dashboard; API destekli asenkron arama ve canlı önizlemeli sipariş formu; isimle aranabilen stok defteri, ürün zaman çizelgesi, CSV dışa aktarım; teknik ad sızıntılarının temizliği ve gerçekçi sentetik demo kataloğu | Faz 4 kanıtı (API destekli ekranlar için) | Bütün akışların güncel ekran görüntüleri README'de; sınırsız `<select>` yüklemesi kalmamış |
| **6** — Üretim kalitesi ve portföy vitrini | Multi-stage `Dockerfile` + `docker-compose.yml` ile tek komutla çalıştırma (geliştirme profili migration/demo seed); Serilog JSON logging, `CorrelationId`, `/health/live` ve `/health/ready`; Türkçe README vitrini, mimari diyagramlar, "Teknik Kararlar ve Ödünleşimler" ve varsa canlı demo / API dokümantasyonu bağlantısı | Faz 5 kanıtı; geliştirme profilinde otomatik migration için [DEC-003](DECISIONS.md#dec-003--otomatik-migration-yok-ve-yapılandırmada-fail-fast) yeniden değerlendirilir | Temiz makinede tek komutla açılış; CI yeşil; health check'ler sağlıklı |

- Faz 0'daki Testcontainers geçişi [DEC-011](DECISIONS.md#dec-011--testcontainers-mssql-ile-test-başına-izole-veritabanı) ile tamamlandı; [DEC-001](DECISIONS.md#dec-001--veritabanı-testlerinde-test-başına-izole-localdb) `Geçersiz kılındı`.
- Bir fazın bileşeni, o fazın kapısı açılmadan erkenden eklenmez; örneğin Faz 4 kapısı açılmadan JWT veya yazma amaçlı API eklenmez.

### 2.4 Eklenmeyenler `[KAPSAM DIŞI]`

#### 2.4.1 Bilinçli olarak eklenmez

- MediatR, CQRS ayrımı, generic Repository/Unit of Work, AutoMapper, mikroservis.

Bu kalıcı bir mimari tercihtir: problem boyutu için ek seremoni ve dolaylılık getirirler, akış izlenebilirliğini azaltırlar ve `DbContext` zaten unit of work'tür (§10.1). Bu tercih [DEC-007](DECISIONS.md#dec-007--yalın-4-projeli-modüler-monolit-ve-aggregatee-özel-portlar) içinde gerekçelendirilir; geri alınması yeni bir `DEC` ve bu belgenin güncellenmesini gerektirir.

#### 2.4.2 Açık karar olmadan eklenmez

- FluentValidation.
- Mesajlaşma/kuyruk, Redis/dağıtık caching, background service.
- SPA/Blazor/ayrı frontend, SignalR, gRPC.
- Kubernetes ve konteyner orkestrasyonu.
- Ödeme ve kargo entegrasyonları.

Bu listedeki bir maddeyi açmak SCOPE-03 sürecine tabidir.

## 3. Teknoloji ve Mimari

### 3.1 Teknoloji sözleşmesi

| Teknoloji | Rol |
| --- | --- |
| C# / .NET 10 | Dil ve çalışma platformu |
| ASP.NET Core MVC + Razor + Bootstrap | Web çatısı ve sunucu taraflı ince UI |
| EF Core 10 + SQL Server provider | ORM, LINQ, migration, change tracking |
| Microsoft SQL Server (geliştirmede LocalDB) | Kalıcı ilişkisel veri |
| ASP.NET Core Identity (cookie) | Kimlik, oturum, rol |
| xUnit + `Microsoft.AspNetCore.Mvc.Testing` | Otomatik test |
| Git + GitHub | Sürüm kontrolü |

Faz kapılı teknolojiler (`[FAZ-n]`; yalnızca ilgili faz açıldığında eklenir):

| Teknoloji | Rol | Faz |
| --- | --- | --- |
| Testcontainers (MSSQL) + GitHub Actions | Çapraz platform ilişkisel testler ve CI | 0 |
| NetArchTest | Proje bağımlılık yönünün testle zorlanması | 2 |
| JWT Bearer + Refresh Token | `/api/v1` kimlik doğrulaması (MVC cookie'de kalır) | 4 |
| OpenAPI + Scalar/Swagger UI, ASP.NET Core rate limiting | API sözleşme dokümantasyonu ve istek sınırlama | 4 |
| Grafik kütüphanesi (Chart.js / ApexCharts) | Dashboard ve stok grafikleri | 5 |
| Docker + Docker Compose | Tek komutla çalıştırma | 6 |
| Serilog + ASP.NET Core health checks | JSON structured logging ve sağlık uçları | 6 |

> **Mimari ilke:** Teknoloji seçimi mevcut problemi çözmelidir. Kapsam, sırf popüler olduğu için yeni katman veya altyapı eklenerek genişletilmez.

### 3.2 Sorumluluk sınırları

Bu bölümdeki sorumluluk sınırları bileşen düzeyinde bağlayıcıdır; §3.3 bunları proje sınırlarıyla ve mimari testlerle zorlar. Controller ve ViewModel tek çalıştırılabilir host olan `StockFlow.Web`'de, Service'ler `StockFlow.Application`'da, EF Core erişimi `StockFlow.Infrastructure`'dadır.

```mermaid
flowchart LR
    Browser["Tarayıcı<br/>Razor + Bootstrap"] --> Controller["Controller<br/>HTTP ve UI akışı"]
    Controller --> Service["Service<br/>Uygulama akışı"]
    Service --> Entity["Domain entity<br/>Invariant ve durum geçişleri"]
    Service --> Port["Port<br/>Repository, sorgu, transaction"]
    Port --> DbContext["ApplicationDbContext<br/>EF Core + LINQ"]
    DbContext --> SqlServer[("SQL Server")]
```

| Bileşen | Yapar | Yapmaz |
| --- | --- | --- |
| Controller | Model binding, ViewModel doğrulama, ViewModel ↔ DTO eşlemesi, Service çağrısı, View/redirect/HTTP durum seçimi | İş kuralı; port veya `ApplicationDbContext` erişimi |
| Service | Girdi doğrulaması, kayıt yükleme, kilit ve transaction sınırı, Domain davranışını çağırma, kalıcılaştırma; beklenen hataları tipli `ServiceResult` olarak ön kontrolle üretme; girdi ve çıktıda DTO | UI üretimi; ViewModel, EF Core veya `ApplicationDbContext` kullanımı; entity alanlarını doğrudan yazma |
| Port implementasyonu | Aggregate'e özel yazma işlemleri, salt-okunur projection sorguları, transaction ve kilit sorguları | İş kararı, kullanıcı mesajı |
| ApplicationDbContext | Mapping, sorgu, change tracking, kalıcılaştırma | İş kararı, kullanıcı mesajı |
| ViewModel | Güvenli form/ekran sözleşmesi ve giriş doğrulaması | Kalıcı entity görevi |
| Entity | Kalıcı alanlar ve ilişkiler; factory ve davranış metotlarıyla invariant'lar, durum geçişleri, fiyat snapshot'ı, toplam ve stok/defter kuralı ([DEC-018](DECISIONS.md#dec-018--domain-kural-ihlali-exceptionı-ve-service-ön-kontrolleri)) | Public setter; doğrudan kullanıcı girdisi veya response modeli olmak; veri erişimi |
| Razor View | Arayüz ve izinli eylemlerin görünürlüğü | İş kuralı; tek yetkilendirme katmanı olmak |

- **ARCH-01 [ZORUNLU]** Controller sınıfları `ApplicationDbContext`'e doğrudan bağımlı olmaz ve iş kuralı içermez. Invariant'lar ve durum geçişleri Domain entity metotlarındadır; Service girdi doğrulaması, yükleme, kilit/transaction ve kalıcılaştırmayı yönetir.
- **ARCH-02 [ZORUNLU]** Form girdileri ve ekran çıktıları ViewModel ile taşınır; Entity nesneleri kullanıcı girdisi olarak kabul edilmez.
- **ARCH-03 [ZORUNLU]** SQL Server kalıcı veritabanıdır; SSMS yalnızca geliştirme/yönetim aracıdır.

### 3.3 Hedef mimari `[FAZ-2]`

Yalın 4 projeli modüler monolit; bağımlılık yönü derleyici ve NetArchTest ile zorlanır. Ayrıntılı gerekçe ve veri erişim modeli (aggregate'e özel port'lar) [DEC-007](DECISIONS.md#dec-007--yalın-4-projeli-modüler-monolit-ve-aggregatee-özel-portlar) içindedir.

```mermaid
flowchart TD
    Web["StockFlow.Web<br/>Razor UI + /api/v1 + Cookie/JWT"] --> App["StockFlow.Application<br/>Uygulama servisleri + DTO'lar"]
    Web --> Infra["StockFlow.Infrastructure<br/>EF Core + Identity + Migration"]
    Infra --> App
    App --> Domain["StockFlow.Domain<br/>Zengin entity'ler + stok/maliyet kuralları"]
    Infra --> Domain
```

- **ARCH-04 [FAZ-2]** `StockFlow.Domain` dış NuGet bağımlılığı taşımaz; invariant'lar, durum geçişleri, maliyet ve defter kuralları buradadır.
- **ARCH-05 [FAZ-2]** `StockFlow.Application` ASP.NET Core MVC ve EF Core'a bağımlı olmaz; Razor UI ve `/api/v1` aynı uygulama servislerini çağırır.
- **ARCH-06 [FAZ-2]** `StockFlow.Infrastructure` `ApplicationDbContext`, concurrency/kilitleme, Identity ve migration'ları taşır; generic repository eklenmez (§2.4.1).
- **ARCH-07 [FAZ-2]** `StockFlow.Web`'in sunum katmanı (controller, ViewModel, model binder, Razor View) Infrastructure'ın kalıcılık tiplerine, EF Core'a ve Domain entity sınıflarına bağımlı olmaz; Domain enum'larını gösterebilir. Domain'e yazım yalnız uygulama servisleri üzerinden yapılır.

- **ARCH-08 [FAZ-2]** Service sözleşmeleri `StockFlow.Application`'ın Request/Response DTO'larını kullanır; DTO'lar MVC tipi veya veri anotasyonu taşımaz. ViewModel ↔ DTO eşlemesi `StockFlow.Web`'de elle yapılır.
- **ARCH-09 [FAZ-2]** `StockFlow.Application` veriye yalnız aggregate'e özel repository ve sorgu port'larıyla ve dar bir transaction port'uyla erişir; implementasyonlar `StockFlow.Infrastructure`'dadır. Web sunum katmanı port'ları kullanmaz.

ARCH-04…09 ve proje referans yönü `StockFlow.Tests/Architecture` altındaki NetArchTest ve yansıma testleriyle zorlanır (AC-20, AC-21, AC-22).

## 4. Roller ve Erişim

| İşlem | Admin | Employee |
| --- | --- | --- |
| Dashboard görüntüleme | Evet | Evet |
| Ürün/kategori görüntüleme | Evet | Evet |
| Ürün/kategori oluşturma, düzenleme, silme | Evet | Hayır |
| Supplier yönetimi (tamamı) | Evet | Hayır |
| Customer listeleme, görüntüleme, oluşturma, düzenleme | Evet | Evet |
| Sipariş geçmişi olmayan Customer'ı silme | Evet | Hayır |
| Sipariş listeleme/görüntüleme, Draft oluşturma/düzenleme | Evet | Evet |
| Sipariş onaylama, iptal etme, Draft silme | Evet | Hayır |
| Stok hareketi görüntüleme | Evet | Evet |
| Kullanıcı/rol başlangıç verisi | Evet | Hayır |

- **SEC-01 [ZORUNLU]** Anonim kullanıcı korumalı sayfada login akışına yönlendirilir.
- **SEC-02 [ZORUNLU]** Rol ve başlangıç kullanıcı seed'i idempotenttir; tekrar çalıştırma kopya üretmez.
- **SEC-03 [ZORUNLU]** Rol adları tek sabit kaynaktan kullanılır.
- **SEC-04 [ZORUNLU]** Connection string, başlangıç parolaları, kişisel veri ve production secret'ları kaynak koda, README'ye veya loglara yazılmaz.
- **SEC-05 [ZORUNLU]** Hatalı parola veya yetkisiz erişim güvenli mesaj üretir; hassas ayrıntı sızdırmaz.
- **SEC-06 [ZORUNLU]** Yetki kararı yalnızca düğme gizlemeyle sınırlı kalmaz; aynı karar endpoint seviyesinde uygulanır.

## 5. Fonksiyonel Gereksinimler

### 5.1 Kimlik ve oturum
- **FR-AUTH-01 [ZORUNLU]** Login/logout cookie tabanlı ASP.NET Core Identity ile yapılır. *(Faz 4: MVC cookie'de kalır, `/api/v1` için JWT Bearer eklenir.)*
- **FR-AUTH-02 [ZORUNLU]** Kullanıcı rolüne göre izinli navigasyonu görür; görünmeyen işlevler endpoint düzeyinde de korunur.

### 5.2 Category ve Product
- **FR-PROD-01 [ZORUNLU]** Admin Category ve Product kayıtlarını listeler, görüntüler, oluşturur ve düzenler.
- **FR-PROD-02 [ZORUNLU]** Product; Name, Sku, Price, StockQuantity, MinimumStockQuantity ve Category ilişkisini taşır.
- **FR-PROD-03 [ZORUNLU]** SKU benzersizliği hem uygulama doğrulamasında hem veritabanı constraint'inde korunur.
- **FR-PROD-04 [ZORUNLU]** Price > 0; StockQuantity ve MinimumStockQuantity ≥ 0.
- **FR-PROD-05 [ZORUNLU]** Product listesinde Category bilgisi görünür.
- **FR-PROD-06 [ZORUNLU]** Ürünü bulunan Category ile OrderItem veya StockMovement geçmişi bulunan Product fiziksel olarak silinmez. `OpeningBalance` hareketi de geçmiştir; başlangıç stoğu sıfırdan büyük oluşturulan ürün silinemez ([DEC-014](DECISIONS.md#dec-014--stok-hareket-defteri-opsiyonel-sipariş-bağı-genişletilmiş-türler-ve-açılış-bakiyesi-geçişi)).
- **FR-PROD-07 [ZORUNLU]** Yeni Product sıfır veya pozitif başlangıç stoğuyla oluşturulabilir. Başlangıç stoğu sıfırdan büyükse ürünle aynı transaction içinde, siparişe bağlı olmayan ve miktarı başlangıç stoğuna eşit tek bir `OpeningBalance` hareketi yazılır; sıfırsa hareket yazılmaz. Standart düzenleme akışı stoğu değiştirmez; sonraki stok değişiklikleri yalnızca sipariş onayıyla yapılır. *(Faz 3: audit'li düzeltme, transfer ve iade akışları eklenir.)*

### 5.3 Supplier ve Customer
- **FR-PARTY-01 [ZORUNLU]** Admin Supplier kayıtlarını yönetir; geçmiş sipariş yoksa siler.
- **FR-PARTY-02 [ZORUNLU]** Admin ve Employee Customer kayıtlarını listeler, görüntüler, oluşturur ve düzenler.
- **FR-PARTY-03 [ZORUNLU]** Yalnızca Admin, Order'ı olmayan Customer'ı siler; Employee için silme UI'da yoktur ve endpoint rol seviyesinde reddeder.
- **FR-PARTY-04 [ZORUNLU]** E-posta ve telefon ViewModel düzeyinde biçim ve uzunluk doğrulamasına tabidir.
- **FR-PARTY-05 [ZORUNLU]** Geçersiz form yeniden gösterildiğinde girilen değerler ve alan bazlı mesajlar korunur.

### 5.4 Sipariş
- **FR-ORD-01 [ZORUNLU]** Sale ve Purchase türleri desteklenir.
- **FR-ORD-02 [ZORUNLU]** Yeni sipariş Draft oluşur ve en az bir OrderItem içerir.
- **FR-ORD-03 [ZORUNLU]** Her OrderItem var olan bir Product ve pozitif Quantity taşır.
- **FR-ORD-04 [ZORUNLU]** Sale: CustomerId zorunlu, SupplierId boş. Purchase: SupplierId zorunlu, CustomerId boş.
- **FR-ORD-05 [ZORUNLU]** UnitPrice istemciden kabul edilmez; `Product.Price` sunucuda snapshot olarak kopyalanır. *(Faz 3: Purchase kalemlerinde tedarikçi alış maliyeti girilir; Sale fiyatı sunucu snapshot'ı olarak kalır.)*
- **FR-ORD-06 [ZORUNLU]** `Order.TotalAmount` = Σ(Quantity × UnitPrice), sunucuda hesaplanır.
- **FR-ORD-07 [ZORUNLU]** Draft; Admin ve Employee tarafından düzenlenir (kalem ekle/çıkar); yalnız Admin onaylar, iptal eder, siler.
- **FR-ORD-08 [ZORUNLU]** Confirmed ve Cancelled siparişler düzenlenmez, kalemleri değişmez, fiziksel olarak silinmez.
- **FR-ORD-09 [ZORUNLU]** Sipariş numarası Draft oluşturulurken sunucuda verilir ve sonra değişmez. Biçim: satışta `SO-<yıl>-<sıra>`, alışta `PO-<yıl>-<sıra>`; yıl, sipariş tarihiyle aynı andaki UTC yıldır (`TimeProvider`); sıra en az beş hanedir (`SO-2026-00001`) ve 99999'dan sonra hane sayısı büyür. Sıra her tür ve yıl için 1'den başlar (yıllık sıfırlama). Numara siparişle aynı transaction'da kilitli `OrderNumberCounters` satırından ayrılır: eşzamanlı oluşturmada numaralar benzersizdir (`UX_Orders_OrderNumber` ayrıca korur) ve başarısız oluşturma numara tüketmez. Yalnız fiziksel silinen Draft sırada boşluk bırakır ([DEC-016](DECISIONS.md#dec-016--sipariş-numarası-tür--yıl-sayacı-ve-yeniden-numaralandırma)).

### 5.5 Stok ve hareket geçmişi
- **FR-STOCK-01 [ZORUNLU]** Draft oluşturma/düzenleme `Product.StockQuantity` değiştirmez.
- **FR-STOCK-02 [ZORUNLU]** Confirmed Purchase her kalem için stoğu artırır ve `PurchaseIn` hareketi oluşturur.
- **FR-STOCK-03 [ZORUNLU]** Confirmed Sale her kalem için stoğu azaltır ve `SaleOut` hareketi oluşturur.
- **FR-STOCK-04 [ZORUNLU]** Sale onayından önce bütün kalemlerin stok yeterliliği doğrulanır; tek kalem yetersizse işlem bütünüyle reddedilir. Ret, yetersiz kalemlerin **tamamını** bildirir: her biri için ürün adı, SKU, istenen ve mevcut miktar tek yanıtta onay ekranında listelenir. Purchase onayında stok aralığını aşan kalemler de aynı biçimde birlikte bildirilir.
- **FR-STOCK-05 [ZORUNLU]** `StockMovement.Quantity` her zaman pozitiftir; yön hareket türünden okunur.
- **FR-STOCK-06 [ZORUNLU]** Her hareket Product, tür, miktar, tarih ve açıklama taşır. Sipariş bağı türe göredir: alış, satış ve iade (`PurchaseIn`, `SaleOut`, `ReturnIn`, `ReturnOut`) ilgili siparişe bağlıdır; açılış, düzeltme ve transfer (`OpeningBalance`, `AdjustmentIn/Out`, `TransferIn/Out`) siparişsizdir. Kural veritabanında `CK_StockMovements_OrderReference_MatchesType` ile korunur; arayüz siparişsiz harekette sipariş bağlantısı göstermez.
- **FR-STOCK-07 [ZORUNLU]** Onayda `Order.Status`, Product stokları ve StockMovement kayıtları tek atomik sınırda kalıcılaşır.
- **FR-STOCK-08 [ZORUNLU]** Hareket defteri stoğun gerçeğin kaynağıdır: her ürün için hareketlerin işaretli net toplamı (giriş türleri +, çıkış türleri −) `Product.StockQuantity`'ye eşittir. Stoğu değiştiren her akış, değişikliği aynı transaction'da eşleşen hareketle yazar. Defter öncesi veride açıklanamayan stok, geçişte tek `OpeningBalance` kaydıyla deftere işlenir ([DEC-014](DECISIONS.md#dec-014--stok-hareket-defteri-opsiyonel-sipariş-bağı-genişletilmiş-türler-ve-açılış-bakiyesi-geçişi)).

### 5.6 Arama, filtreleme, sayfalama
- **FR-QUERY-01 [ZORUNLU]** Product listesi ad/SKU ile aranır; Category ve düşük stok durumuna göre filtrelenir.
- **FR-QUERY-02 [ZORUNLU]** Order listesi OrderType ve Status ile filtrelenir; tarihe göre sıralanır.
- **FR-QUERY-03 [ZORUNLU]** Listeler sunucu taraflı sayfalanır; page/size güvenli sınırlara normalize edilir.
- **FR-QUERY-04 [ZORUNLU]** Filtre ve sıralama seçimleri sayfa bağlantılarında korunur.
- **FR-QUERY-05 [ZORUNLU]** Salt-okunur sorgular `AsNoTracking` kullanır; yalnız gerekli ilişkiler yüklenir, filtreler veritabanında uygulanır.
- **FR-QUERY-06 [ZORUNLU]** Order listesi sipariş numarasının bir parçasıyla aranır (baştaki/sondaki boşluk yok sayılır, boş arama filtre uygulamaz); arama tür, durum, sıralama ve sayfalamayla birleşir ve sayfa bağlantılarında korunur.
- **FR-QUERY-07 [ZORUNLU]** Tarih aralığı filtreleri UTC takvim günüyle çalışır ve yarı-açıktır: `an >= Başlangıç 00:00` ve `an < (Bitiş + 1 gün) 00:00`. Başlangıç ve bitiş ayrı ayrı verilebilir; ikisi aynı günse yalnız o gün listelenir; takvimin son günü bitiş seçilirse üst sınır uygulanmaz. Başlangıcı bitişten sonra olan aralık `Validation` ile reddedilir.

### 5.7 Dashboard
- **FR-DASH-01 [ZORUNLU]** Toplam ürün, düşük stok, müşteri, tedarikçi ve sipariş sayıları gösterilir.
- **FR-DASH-02 [ZORUNLU]** Düşük stok: `StockQuantity <= MinimumStockQuantity`.
- **FR-DASH-03 [ZORUNLU]** Toplam satış yalnızca Confirmed Sale siparişlerinden hesaplanır.
- **FR-DASH-04 [ZORUNLU]** Son siparişler projection ile getirilir.
- **FR-DASH-05 [ZORUNLU]** Dashboard boş veritabanında çalışır; sorgular `DashboardService` içindedir.
- **FR-DASH-06 [ZORUNLU]** Parasal tutarlar `tr-TR` biçimi ve Türk lirası simgesiyle gösterilir.

### 5.8 Kullanıcı geri bildirimi
- **FR-UX-01 [ZORUNLU]** Geçersiz veri alan bazlı, güvenli ve eyleme dönük mesajlarla reddedilir.
- **FR-UX-02 [ZORUNLU]** Bulunamayan kayıt, iş kuralı ihlali ve beklenmeyen hata birbirinden ayrılır.
- **FR-UX-03 [ZORUNLU]** Production'da kullanıcıya stack trace gösterilmez; teknik ayrıntı yapılandırılmış logdadır.
- **FR-UX-04 [ZORUNLU]** Zaman damgaları UTC'dir. Ekran çıktı modelleri anı offset'i sıfır `DateTimeOffset` olarak taşır; arayüz gösterilen tarih/saatin ve tarih filtrelerinin UTC olduğunu açıkça belirtir ([DEC-017](DECISIONS.md#dec-017--utc-zaman-damgaları-datetime2-saklama-ve-datetimeoffset-çıktı)).
- **FR-UX-05 [FAZ-2]** Ondalık form alanları virgüllü Türkçe biçimi (virgülden sonra en fazla iki basamak) kabul eder. Boş veya belirsiz (nokta ya da binlik ayırıcılı) girdi, alanın görünen adını kullanan Türkçe bir mesajla reddedilir; aynı davranış her ondalık alan için geçerlidir.
- **FR-UX-06 [FAZ-2]** Bütün kayıt ekranları bulunamayan kayıt için tek ortak 404 görünümünü kullanır; başlık, açıklama ve dönüş bağlantısı kaydın kendi listesini gösterir. Liste sayfalama çubuğu, geçerli bölümü işaretleyen menü bağlantısı (`aria-current="page"`) ve enum UI etiketleri ([GLOSSARY.md](GLOSSARY.md) §2) her ekranda aynı davranır ve tek kaynaktan üretilir.

## 6. Veri Modeli ve Bütünlük Kuralları

| Entity | Temel alanlar | İlişki veya kural |
| --- | --- | --- |
| ApplicationUser | Identity kullanıcı genişletmesi | `Order.CreatedByUserId` audit bağı |
| Category | Id, Name | Birçok Product; ürün varken silinmez |
| Product | Name, Sku, Price, StockQuantity, MinimumStockQuantity, RowVersion | Category, OrderItem, StockMovement |
| Customer | Name, Email, Phone, Address | Sale Order; geçmiş varken silinmez |
| Supplier | CompanyName ve iletişim alanları | Purchase Order; geçmiş varken silinmez |
| Order | OrderNumber, Type, Status, OrderDate, TotalAmount, CreatedByUserId, RowVersion | Customer veya Supplier; birçok OrderItem; numara FR-ORD-09 biçiminde |
| OrderNumberCounter | Type, Year, LastValue | Tür + UTC yıl başına son verilen sipariş numarası sırası; ilişki yok |
| OrderItem | ProductId, Quantity, UnitPrice | Fiyatın sipariş anındaki sunucu snapshot'ı |
| StockMovement | OrderId (opsiyonel), ProductId, Type, Quantity, Description, MovementDate | Sipariş bağı türe göre (FR-STOCK-06); pozitif miktar; yön Type ile |

```mermaid
erDiagram
    CATEGORY ||--o{ PRODUCT : içerir
    PRODUCT ||--o{ ORDER_ITEM : kullanılır
    PRODUCT ||--o{ STOCK_MOVEMENT : hareketleri
    ORDER ||--|{ ORDER_ITEM : içerir
    ORDER |o--o{ STOCK_MOVEMENT : üretir
    CUSTOMER o|--o{ ORDER : "Sale tarafı"
    SUPPLIER o|--o{ ORDER : "Purchase tarafı"
    APPLICATION_USER o|--o{ ORDER : oluşturur
```

### 6.1 Enum sözleşmeleri

| Enum | Değerler | Anlam |
| --- | --- | --- |
| `OrderType` | `Sale`, `Purchase` | Siparişin satış veya satın alma tarafı |
| `OrderStatus` | `Draft`, `Confirmed`, `Cancelled` | Sipariş yaşam döngüsü |
| `StockMovementType` | Giriş: `PurchaseIn`, `OpeningBalance`, `AdjustmentIn`, `ReturnIn`, `TransferIn`; çıkış: `SaleOut`, `AdjustmentOut`, `ReturnOut`, `TransferOut` | Hareketin kaynağı ve pozitif miktarın stok üzerindeki yönü; saklanan değerler [DEC-014](DECISIONS.md#dec-014--stok-hareket-defteri-opsiyonel-sipariş-bağı-genişletilmiş-türler-ve-açılış-bakiyesi-geçişi) ve [GLOSSARY.md](GLOSSARY.md) §2'de. Düzeltme, iade ve transfer türleri Faz 3 akışlarıyla üretilir |

### 6.2 Veri invariant'ları
- `Product.Sku` benzersizdir; `Product.Price > 0`; stok ve minimum stok negatif değildir.
- `OrderItem.Quantity > 0`; `UnitPrice` sunucudaki `Product.Price` değerinden kopyalanır.
- Sale Order yalnız Customer, Purchase Order yalnız Supplier ile ilişkilidir.
- `Order.TotalAmount` sunucuda hesaplanan satır toplamıdır.
- `Order.OrderNumber` benzersizdir; her (tür, yıl) için `OrderNumberCounters.LastValue`, o tür ve yılda verilmiş en büyük sıradır (FR-ORD-09).
- `StockMovement.Quantity > 0`; yön hareket türüyle belirlenir; sipariş bağı türle uyumludur (FR-STOCK-06).
- Her ürün için hareketlerin işaretli net toplamı `Product.StockQuantity`'ye eşittir (FR-STOCK-08).
- Confirmed ve Cancelled siparişler audit geçmişidir; düzenlenmez ve silinmez.
- `Product` ve `Order` veritabanının ürettiği `RowVersion` satır sürümünü taşır; her güncelleme ve silme bu sürümü doğrular (§7.2).
- `Order.OrderDate` ve `StockMovement.MovementDate` UTC anlarıdır; offset taşımayan `datetime2` olarak saklanır (FR-UX-04).

Bu invariant'lar veritabanı kısıtlarından önce Domain entity'lerinde korunur: entity'ler yalnız factory ve davranış metotlarıyla değişir, ihlal kararlı `DomainRule` kodlu `DomainRuleViolationException` üretir ve stok yalnız eşleşen `StockMovement`'ı da yazan `Product.AdjustStock` ile değişir ([DEC-018](DECISIONS.md#dec-018--domain-kural-ihlali-exceptionı-ve-service-ön-kontrolleri)).

### 6.3 Silme politikası

| Kayıt | Fiziksel silme koşulu | Gerekçe |
| --- | --- | --- |
| Category | Bağlı Product yoksa | Kullanımdaki ilişki korunur |
| Product | OrderItem ve StockMovement (`OpeningBalance` dahil) geçmişi yoksa | Sipariş ve stok geçmişi korunur |
| Customer | Yalnız Admin ve bağlı Order yoksa | Satış geçmişi korunur |
| Supplier | Bağlı Order yoksa | Satın alma geçmişi korunur |
| Order | Yalnız Admin ve yalnız Draft ise | Confirmed/Cancelled audit geçmişidir |

## 7. Sipariş ve Stok Sözleşmeleri

| Başlangıç | Hedef | Davranış |
| --- | --- | --- |
| Draft | Confirmed | Yalnızca bütün doğrulamalar ve stok işlemi başarılıysa |
| Draft | Cancelled | Stok veya StockMovement üretmeden |
| Confirmed | Herhangi | Reddedilir; terminal |
| Cancelled | Herhangi | Reddedilir; terminal |

```mermaid
stateDiagram-v2
    [*] --> Draft
    Draft --> Confirmed: Confirm
    Draft --> Cancelled: Cancel
    Confirmed --> [*]
    Cancelled --> [*]
```

- **BR-STATE-01 [ZORUNLU]** Confirmed sipariş yeniden onaylanmaz, düzenlenmez, iptal edilmez, silinmez.
- **BR-STATE-02 [ZORUNLU]** Cancelled sipariş yeniden açılmaz, düzenlenmez, onaylanmaz, silinmez.
- **BR-STATE-03 [ZORUNLU]** Mevcut kapsam onaylı siparişi ters kayıtla geri alma davranışı içermez. *(Faz 3: onaylı sipariş bozulmadan ters kayıtla kısmi/tam iade edilir; durum modeli faz açılışında belirlenir.)*

### 7.1 Atomik onay sözleşmesi

> **Hepsi veya hiçbiri:** Önce bütün kalemler ve iş kuralları doğrulanır; ardından stoklar, StockMovement kayıtları ve `Order.Status` aynı çalışma biriminde kalıcılaştırılır. Herhangi bir hata kısmi değişiklik bırakmaz.

- **BR-ATOM-01 [ZORUNLU]** Sale onayında herhangi bir Product değişmeden önce bütün kalemlerin stok yeterliliği doğrulanır.
- **BR-ATOM-02 [ZORUNLU]** Purchase onayında her kalem için stok artışı ve bir `PurchaseIn` hareketi hazırlanır.
- **BR-ATOM-03 [ZORUNLU]** Sale onayında her kalem için stok azalışı ve bir `SaleOut` hareketi hazırlanır.
- **BR-ATOM-04 [ZORUNLU]** `Order.Status` yalnızca bütün stok ve hareket değişiklikleri kalıcılaştığında Confirmed olur.
- **BR-ATOM-05 [ZORUNLU]** Yetersiz stok veya kalıcılaştırma hatasında Order Draft kalır; Product ve StockMovement değişiklikleri geri alınır.
- **BR-ATOM-06 [ZORUNLU]** Aynı siparişe tekrar confirm isteği terminal durum kuralıyla reddedilir; eşzamanlı tekrar da dahil (BR-CONC-04).

```mermaid
flowchart TD
    Start[Confirm isteği] --> LockOrder[Transaction aç; siparişi güncelleme kilidiyle oku]
    LockOrder --> State{Sipariş var ve Draft mı?}
    State -->|Hayır| Reject[Reddet: NotFound / BusinessRule]
    State -->|Evet| LockProducts[Kalem ürünlerini artan Id ile kilitle]
    LockProducts --> Validate[Taraf + kalem + miktar + fiyat doğrulama]
    Validate -->|Sale| SaleCheck{Bütün kalemlerde stok yeterli mi?}
    SaleCheck -->|Hayır| Reject
    SaleCheck -->|Evet| Plan[Yeni stokları ve hareketleri planla]
    Validate -->|Purchase| Plan
    Plan --> Persist[Tek SaveChanges + commit: stok + StockMovement + Status]
    Persist -->|RowVersion uyuşmazlığı / deadlock| Conflict[Rollback; Conflict]
```

### 7.2 Eşzamanlı onay sözleşmesi

> **Sıralı kilit, tek geçiş:** Aynı siparişe veya aynı ürünlere dokunan eşzamanlı işlemler veritabanı kilidiyle sıraya girer. İkinci işlem birincinin commit'ini bekler ve kararını güncel veriyle verir. Onay mimarisi [DEC-008](DECISIONS.md#dec-008--stok-eşzamanlılığı-rowversion-ve-sıralı-pesimistik-kilit) içindedir.

- **BR-CONC-01 [ZORUNLU]** `Product` ve `Order` `RowVersion` taşır. Bu iki tablodaki her güncelleme ve silme satır sürümünü doğrular; uyuşmazlıkta hiçbir değişiklik yazılmaz.
- **BR-CONC-02 [ZORUNLU]** Onay, transaction içinde önce siparişi, sonra kalem ürünlerini artan `Id` sırasıyla güncelleme kilidiyle (`UPDLOCK, ROWLOCK`) okur. Draft durumu ve stok yeterliliği kilit altında doğrulanır. Kilitler commit veya rollback'e kadar tutulur. Kilitsiz okumalar (liste, detay, dashboard) bloklanmaz.
- **BR-CONC-03 [ZORUNLU]** Aynı ürünü içeren eşzamanlı Sale onaylarında toplam stok düşüşü, ilk kilit anındaki stoğu aşamaz. Stoğu artık yetmeyen onay `stock.insufficient` (BusinessRule) ile reddedilir.
- **BR-CONC-04 [ZORUNLU]** Aynı Draft için eşzamanlı onay isteklerinden yalnızca biri başarılı olur; diğeri `order.not_draft` (BusinessRule) alır. Stok değişiklikleri ve `StockMovement` kayıtları bir kez yazılır.
- **BR-CONC-05 [ZORUNLU]** Draft düzenleme, iptal ve silme işlemleri de transaction içinde önce sipariş satırını kilitler. Bu işlemler onayla aynı sıraya girer. Bu sayede bir sipariş iki terminal duruma geçemez ve onayın yazdığı hareketler kalıcı kalemlerle birebir eşleşir.
- **BR-CONC-06 [ZORUNLU]** Satır sürümü uyuşmazlığı (`DbUpdateConcurrencyException`) ve deadlock kurbanı hatası (SQL 1205) `Conflict` kategorisine eşlenir (`order.concurrency_conflict`, `product.concurrency_conflict`). İşlem geri alınır ve kalıcı değişiklik kalmaz. MVC güncel veriyle güvenli bir 409 görünümü döndürür. Kilit alındıktan sonra fark edilen terminal durum ve stok yetersizliği `BusinessRule` olarak kalır.
- **BR-CONC-07 [ZORUNLU]** Ürün düzenleme formu, Draft düzenleme formu ve Draft onay/iptal/silme sayfaları kaydın açıldığı andaki `RowVersion`'ını opak metin token'ı olarak gizli alanda taşır ve geri gönderir ([DEC-019](DECISIONS.md#dec-019--form-düzeyi-iyimser-eşzamanlılık-rowversion-tokenı)). Service beklenen sürümü girdi doğrulamasından önce kalıcı sürümle karşılaştırır: ürün düzenlemede kaydı okuduktan sonra (okuma ile kayıt arasındaki değişikliği BR-CONC-01 yakalar), Draft işlemlerinde sipariş kilidi alınıp Draft durumu doğrulandıktan sonra. Uyuşmazlık, eksik veya bozuk token `Conflict`'tir (`product.concurrency_conflict`, `order.concurrency_conflict`) ve kalıcı hiçbir değişiklik yazılmaz; sipariş artık Draft değilse terminal durum kuralı (`order.not_draft`) önce gelir. Başarılı Draft düzenlemesi, yalnız kalemler değişse ve toplam aynı kalsa bile sipariş sürümünü ilerletir; böylece onay, kullanıcının görmediği kalemleri uygulayamaz. MVC çakışmada 409 döner: düzenleme formunda girilen değerler korunur, kaydın güncel değerleri ve güncel token gösterilir ve bilinçli ikinci gönderim üzerine yazar; eylem sayfası güncel sipariş verisi ve token'ıyla yeniden gösterilir, sipariş artık Draft değilse güncel Details gösterilir. Category, Customer, Supplier ve ürün silme sayfası token taşımaz. Faz 4 `ETag`/`If-Match` aynı token'ı kullanır.

## 8. Kalite Gereksinimleri

### 8.1 Doğrulama katmanları

| Katman | Sorumluluk |
| --- | --- |
| ViewModel | Zorunlu alan, uzunluk, aralık, biçim ve form tutarlılığı |
| Service | Bütün alan hatalarını toplayan girdi doğrulaması, entity varlığı, kilit altında durum ve stok ön kontrolü; beklenen hatalar tipli `ServiceResult` |
| Domain | Invariant'lar (ad/SKU, fiyat, miktar, taraf–tür eşleşmesi, toplam üst sınırı), durum geçişleri, fiyat snapshot'ı, stok ve defter kuralı; ihlal `DomainRuleViolationException` |
| Veritabanı | Benzersiz SKU/OrderNumber, zorunlu alan, foreign key, CHECK ve decimal hassasiyeti |
| UI geri bildirimi | Güvenli ve eyleme dönük mesaj; teknik ayrıntının loga yazılması |

### 8.2 Hata yönetimi ve logging
- **NFR-ERR-01 [ZORUNLU]** NotFound, doğrulama/iş kuralı ihlali ve beklenmeyen hata ayrı kategorilerdir.
- **NFR-ERR-02 [ZORUNLU]** İş kuralı hatası genel 500 gibi davranmaz.
- **NFR-ERR-03 [ZORUNLU]** Development ve production hata davranışları ayrılır; production yanıtı stack trace sızdırmaz.
- **NFR-ERR-04 [ZORUNLU]** Eşzamanlılık çakışması (`Conflict`) ayrı bir beklenen hata kategorisidir. Beklenmeyen hata gibi 500 dönmez; kullanıcıya güvenli bir yeniden deneme mesajıyla 409 gösterilir. Teknik ayrıntı yalnızca structured logda bulunur (BR-CONC-06).
- **NFR-ERR-05 [ZORUNLU]** Ürün, kategori, müşteri, tedarikçi ve sipariş taslağı yazımlarında Service ön kontrolü ile kayıt arasındaki yarışın ürettiği SQL benzersizlik (2601, 2627) ve foreign key (547) ihlalleri, ön kontrolle aynı tipli sonuca eşlenir: yinelenen SKU `product.sku_duplicate` (Validation, 400); ürün yazılırken silinmiş kategori `category.not_found` (NotFound; ürün formunda kategori alanı hatası, 400); Draft oluşturulurken veya düzenlenirken silinmiş müşteri, tedarikçi ya da kalem ürünü `customer.not_found`, `supplier.not_found`, `product.not_found` (NotFound; sipariş formunda taraf veya ilgili kalemin ürün alanı hatası, 400; sipariş numarası tüketilmez); bağlı kaydı oluşan kategori, ürün, müşteri veya tedarikçi silme `category.has_products`, `product.has_history`, `customer.has_orders`, `supplier.has_orders` (BusinessRule, 409). Eşleme SQL hata numarası ve kısıt adıyla yapılır; sunucu mesajının cümleleri karşılaştırılmaz. Eşlenmeyen kısıtlar (CHECK dahil) ve diğer SQL hataları loglanıp yeniden fırlatılır ([DEC-013](DECISIONS.md#dec-013--sql-kısıt-ihlallerinin-tipli-sonuca-eşlenmesi)).
- **NFR-ERR-06 [ZORUNLU]** Beklenen başarısız sonuç bir veya daha çok hata taşıyabilir; bir sonuçtaki hatalar aynı kategoridedir ve her hata isteğe bağlı bir girdi alanı adı taşır. Kategori, ürün, müşteri, tedarikçi ve sipariş taslağı doğrulamaları veritabanına yazmadan bütün alan hatalarını toplar; MVC hepsini tek yanıtta ilgili alana yansıtır. Biçimi geçerli SKU'nun yinelenmesi alan hatalarıyla birlikte bildirilir. Bulunamayan başvuru kayıtları (taraf, kalem ürünü) biçim hataları giderildikten sonra birlikte bildirilir; sipariş taslağı formu bunları ilgili alanlarda, girilen değerleri ve seçim listelerini koruyarak HTTP 400 ile yeniden gösterir ([DEC-015](DECISIONS.md#dec-015--çoklu-serviceerror-sonucu-ve-bütün-formlarda-alan-hatalarının-biriktirilmesi)).
- **NFR-ERR-07 [FAZ-2]** Kayıt controller'ları beklenen sonucu HTTP'ye tek ortak tabanda eşler. Hatanın form alanı bilgisinin tek kaynağı Service'tir: alana ait her hata alan adını taşır, controller hata kodundan alan çıkarmaz ve alanı olmayan hata model düzeyinde gösterilir. Başarısız olamayan salt-okunur sorgular sonuç sarmalayıcısı yerine doğrudan çıktı modeli döner ([DEC-015](DECISIONS.md#dec-015--çoklu-serviceerror-sonucu-ve-bütün-formlarda-alan-hatalarının-biriktirilmesi)).
- **NFR-LOG-01 [ZORUNLU]** Service operasyonları `OrderId`, `ProductId` gibi sorgulanabilir alanlarla structured log üretir.
- **NFR-LOG-02 [ZORUNLU]** Parola, secret, connection string ve gereksiz kişisel veri loglanmaz.

### 8.3 Test ve teslim
- **NFR-TEST-01 [ZORUNLU]** Test verisi geliştirme/production veritabanından tamamen ayrıdır.
- **NFR-TEST-02 [ZORUNLU]** Kritik iş kuralları bağımsız xUnit testleriyle doğrulanır (en az beş senaryo).
- **NFR-TEST-03 [ZORUNLU]** Test sırası sonucu değiştirmez; her test izoledir.
- **NFR-TEST-04 [ZORUNLU]** Yetersiz stok testi sipariş, stok ve hareket geçmişinde kısmi değişiklik kalmadığını kanıtlar.
- **NFR-OPS-01 [ZORUNLU]** Temiz ortamda bağımlılıklar yüklenir, migration uygulanır, uygulama açılır.
- **NFR-OPS-02 [ZORUNLU]** Örnek yapılandırma gerçek secret içermez; kurulum yeni bir geliştirici tarafından tekrarlanabilir.

## 9. Kabul Senaryoları

| ID | Ön koşul | Olay | Beklenen |
| --- | --- | --- | --- |
| AC-01 Purchase onayı | Geçerli Supplier ve pozitif kalemli Draft Purchase | Admin onaylar | Confirmed; her ürünün stoğu artar; her ürün için `PurchaseIn`; toplam ve snapshot'lar sunucu değerleriyle uyumlu |
| AC-02 Yeterli stoklu Sale | Geçerli Customer, yeterli stok, Draft Sale | Admin onaylar | Confirmed; stoklar doğru azalır; her ürün için `SaleOut` |
| AC-03 Yetersiz stokta atomiklik | Draft Sale'de en az bir ürün yetersiz | Admin onaylamayı dener | Güvenli ret; sipariş Draft; hiçbir stok değişmez; StockMovement oluşmaz |
| AC-04 Terminal durum | Sipariş Confirmed veya Cancelled | Onay, iptal, düzenleme, kalem değişikliği veya silme | Service tipli `BusinessRule` ile, Domain entity'si `OrderNotDraft` ile reddeder; kalıcı veri değişmez |
| AC-05 Fiyat manipülasyonu | İstemci farklı UnitPrice gönderir | Draft kaydedilir | İstemci fiyatı yok sayılır; `Product.Price` snapshot alınır; toplam sunucuda hesaplanır |
| AC-06 Rol ayrımı | Admin ve Employee hesapları | Employee Admin'e açık endpoint'e gider | UI eylemi sunmaz; doğrudan istek de reddedilir; Employee'nin izinli işlemleri çalışmaya devam eder |
| AC-07 Arama ve sayfalama | Birden çok kayıt | Arama + filtre + sıralama + sayfa birlikte | Veritabanında filtrelenir; geçersiz page/size normalize; seçimler bağlantılarda korunur |
| AC-08 Dashboard | Confirmed/Draft/Cancelled Sale ve düşük stoklu ürünler | Dashboard açılır | Düşük stok eşik kuralına göre; satış toplamı yalnız Confirmed Sale; TL biçimi ve açık UTC tarih |
| AC-09 Güvenli hata | Production'da beklenmeyen hata | İstek yapılır | Güvenli hata sayfası; stack trace/secret yok; teknik bağlam logda |
| AC-10 Temiz kurulum ve test | Temiz geliştirme ortamı | Belgelenmiş yapılandırma, migration, build, test, run | Uygulama açılır; seed kopya üretmez; testler geliştirme verisine dokunmadan geçer |
| AC-11 Eşzamanlı satış onayı | Aynı ürünü içeren iki Draft Sale; toplam miktar stoğu aşıyor | İki onay gerçek SQL Server'da eşzamanlı çalışır | Yalnız biri Confirmed olur; diğeri yetersiz stokla reddedilir ve Draft kalır; stok bir kez düşer; yalnız kazanan siparişin hareketi yazılır |
| AC-12 Çift onay | Tek Draft Sale | Aynı sipariş iki istekle eşzamanlı onaylanır | Yalnız bir onay başarılı olur; diğeri terminal durum kuralıyla reddedilir; stok ve hareketler tek kez yazılır |
| AC-13 Kısıt yarışı | Service ön kontrolü geçtikten sonra, kayıttan önce aynı SKU eklenir, silinecek kayda bağlı kayıt oluşur veya yazılan kaydın başvurduğu kayıt (kategori, sipariş tarafı, kalem ürünü) silinir | İşlem gerçek SQL Server'da kaydedilir | Çift SKU `Validation` (400); bağlı kayıt silme `BusinessRule` (409); silinen başvuru ön kontrolle aynı alan hatası `NotFound` (400); kararlı hata kodu; kısmi değişiklik yok; 500 dönmez |
| AC-14 Defter mutabakatı | Demo seed yüklü; Draft siparişler ve yeni ürünler | Draft Purchase/Sale siparişleri onaylanır; açılış stoklu ve stoksuz ürün oluşturulur | Her ürün için hareket net toplamı mevcut stoğa eşittir; açılış stoklu ürünün tek siparişsiz `OpeningBalance` hareketi vardır, stoksuz ürünün hareketi yoktur; ürün ve açılış hareketi birlikte yazılır veya hiçbiri yazılmaz |
| AC-15 Çoklu yetersiz stok | Draft Sale'de iki kalem yetersiz, bir kalem yeterli | Admin onaylamayı dener | 409; iki yetersiz kalemin ürün adı, SKU, istenen ve mevcut miktarı listelenir; sipariş Draft; stok ve hareket geçmişi değişmez |
| AC-16 Çok alanlı doğrulama | Birden fazla alanı geçersiz form girdisi | Service'e gönderilir | Bütün alan hataları tek yanıtta ilgili alanlarda gösterilir; hiçbir kayıt yazılmaz |
| AC-17 Eşzamanlı sipariş numarası | Aynı tür ve yılda birden çok Draft | Draft'lar gerçek SQL Server'da paralel oluşturulur | Bütün numaralar benzersiz ve 1'den ardışıktır; sayaç son değeri tutar; başarısız oluşturma numara tüketmez |
| AC-18 Yıl değişimi | Bir türün UTC yılında sıra ilerlemiş | Sonraki UTC yılda Draft oluşturulur | Numara `<önek>-<yeni yıl>-00001` olur; önceki yılın sayacı değişmez; yerel saatle yıl değişmiş ama UTC'de değişmemişse eski yıl sürer |
| AC-19 Gün sınırı ve UTC | Bir günün önceki günü `23:59:59.9999999`, kendisi `00:00` ve `23:59:59.9999999`, ertesi günü `00:00` anlarında hareketler; UTC saatli siparişler | O gün için tarih aralığı filtrelenir; sipariş ve dashboard ekranları açılır | Yalnız günün kendi iki anı listelenir; çıktı modellerinde offset sıfırdır ve saklanan an değişmez; ekranlar saati UTC olarak gösterir |
| AC-20 Mimari bağımlılık yönü | Dört uygulama projesi derlenmiş | Mimari testler çalışır | Domain başka projeye, ASP.NET Core'a, EF Core'a, `Microsoft.Extensions`'a ve veri anotasyonlarına bağlı değildir, yalnız BCL assembly'lerine başvurur; Application Infrastructure'a, Web'e, ASP.NET Core'a ve EF Core'a bağlı değildir; Infrastructure Web'e ve MVC'ye bağlı değildir; proje referansları Web → Application + Infrastructure → Application → Domain yönündedir; Web sunum katmanı kalıcılık tiplerine, entity sınıflarına ve Application port'larına bağlı değildir. İhlal eden tip adıyla raporlanır |
| AC-21 DTO sınırı ve ondalık girdi | Service'ler Application'da, ekran modelleri Web'de | Mimari testler çalışır; ürün formuna nokta ayraçlı, ardından virgüllü fiyat gönderilir; fiyat dışı bir ondalık alana boş ve geçersiz değer bağlanır | Request/Response DTO'ları MVC tipi ve veri anotasyonu taşımaz; her girdi ve çıktı alanı eşlemede korunur; geçersiz değer alanın görünen adını içeren mesajla reddedilir; virgüllü değer bütün alanlarıyla kaydedilir |
| AC-22 Zengin domain modeli | Domain entity'leri | Mimari testler ve DB'siz Domain testleri çalışır; geçersiz değer, terminal siparişte mutasyon, yetersiz veya taşan stok denenir | Entity'lerde public/`init` setter ve public parametresiz kurucu yoktur; her ihlal kararlı `DomainRule` ile reddedilir ve entity değişmeden kalır; onay her kalem için tek hareket yazar, stok defterle eşleşir; Draft kaleminde önceki fiyat snapshot'ı korunur; onaydan önce uygulanamayan bütün kalemler ve taslak toplamı taşması entity değişmeden raporlanır |
| AC-23 Ortak görünüm bileşenleri | Altı kayıt alanı; her listede iki sayfa dolduracak veri; Admin oturumu | Her alanda var olmayan kayıt açılır; filtreli listelerde iki sayfa arasında gezilir; farklı bölümler ve sipariş ekranları görüntülenir | Her 404 aynı görünümle kendi adını gösterir ve kendi listesine döner; sayfa bağlantıları filtre, sıralama ve sayfa boyutunu korur, gidilemeyen yön pasiftir, tek sayfada çubuk görünmez; menüde en fazla geçerli bölüm etkindir; sipariş türü ve durumu Türkçe etiketle görünür |
| AC-24 Bayat form | Bir kullanıcı ürün düzenleme formunu, Draft düzenleme formunu veya Draft onay/iptal/silme sayfasını açmış; ardından başka bir işlem kaydı değiştirmiş | İlk kullanıcı açık formu gönderir | 409 ve "siz açtıktan sonra değişti" uyarısı; ürün alanları, sipariş durumu ve kalemleri, stoklar ve hareket sayısı değişmez; düzenleme formunda girilen değerler korunur, güncel değerler ve yeni token gösterilir; yeni token'la ikinci gönderim kaydedilir; onay yalnız kullanıcının gördüğü sipariş sürümüne uygulanır (BR-CONC-07) |

## 10. Tasarım Ödünleşimleri ve Bilinen Sınırlar

Bu bölüm, bilinçli tasarım tercihlerini ve mevcut tasarımın açıkça bilinen sınırlarını özetler. Her satır, onu değiştirecek veya kapatacak fazı (§2.3) gösterir; bir sınır kapatıldığında bu bölüm aynı PR'da güncellenir ve gerekiyorsa [DECISIONS.md](DECISIONS.md) kaydı eklenir.

### 10.1 Bilinçli tercihler

| Tercih | Gerekçe | Bedeli | Değişeceği faz |
| --- | --- | --- | --- |
| Tek çalıştırılabilir host, 4 projeli modüler monolit (§3.3) | Dağıtım ve hata ayıklama tek süreçte basit kalır; bağımlılık yönü proje referansları ve NetArchTest ile zorlanır | Her ekran için ViewModel, DTO ve aralarında elle yazılmış eşleme | Korunur; Faz 4'te `/api/v1` aynı Application Service'lerini çağırır |
| Aggregate'e özel dar port'lar (generic Repository/UoW yok) | Application EF Core'a bağlanmaz; her port yalnız use-case'in ihtiyaç duyduğu işlemleri açar ([DEC-007](DECISIONS.md#dec-007--yalın-4-projeli-modüler-monolit-ve-aggregatee-özel-portlar)) | Port arayüzleri ve EF Core implementasyonları; aynı istekteki repository'ler tek değişiklik izleyicisini paylaşır | Kalıcı (§2.4.1) |
| MediatR/CQRS/AutoMapper yok | Akış izlenebilirliği ve açık mapping; ek seremoni yok | Elle yazılmış projection ve ViewModel ↔ DTO eşleme kodu | Kalıcı (§2.4.1) |
| Tipli `ServiceResult` (Validation / NotFound / BusinessRule / Conflict) | Beklenen hataları exception'dan ayırır; HTTP eşlemesi deterministik | Bir sonuçtaki hatalar tek kategoriyi paylaşır; farklı kategorideki hatalar ayrı yanıtlarda görünür. MVC eşlemesi ortak controller tabanındadır (NFR-ERR-07) | Faz 4 (`ProblemDetails`) |
| `RowVersion` + sıralı pesimistik kilit (`UPDLOCK, ROWLOCK`; Order → Product artan `Id`) | Eşzamanlı onaylar 409 yağmuru olmadan sıraya girer; deadlock sıralamayla önlenir; Faz 3'ün oku-hesapla-yaz kuralları change tracker içinde kalır ([DEC-008](DECISIONS.md#dec-008--stok-eşzamanlılığı-rowversion-ve-sıralı-pesimistik-kilit)) | Aynı ürünleri içeren onaylar birbirini bekler; kilit ipuçlu SQL `StockFlow.Infrastructure/Data/SqlServerConcurrency.cs` içindedir; ürünler kalem sayısı kadar tekil sorguyla kilitlenir | Korunur; kilit sorguları Infrastructure'da (Faz 2), Faz 3'te depo stoklarına genişler |
| Tür + yıl sayaç tablosuyla sipariş numarası (`UPDLOCK, HOLDLOCK`, siparişle aynı transaction) | Yıllık sıfırlama doğal; rollback numarayı da geri aldığı için sıra boşluksuz ([DEC-016](DECISIONS.md#dec-016--sipariş-numarası-tür--yıl-sayacı-ve-yeniden-numaralandırma)) | Aynı tür ve yıldaki Draft oluşturmaları commit'e kadar birbirini bekler; fiziksel silinen Draft boşluk bırakır | Korunur; kilit sorgusu Infrastructure'da (Faz 2) |
| Değiştirmeyen Domain sorgusu (`Order.FindConfirmationStockViolations`) + `Order.Confirm` | Sorgu, kilitli ürünlerde uygulanamayan bütün kalemleri entity değiştirmeden döner; Service bunları tipli hataya çevirir (AC-15). `Order.Confirm` aynı sorguyu koruma olarak yeniden çalıştırıp stok ve hareketleri uygular; yeterlilik kuralının tek kaynağı `Product.CanAdjustStock`'tur ([DEC-018](DECISIONS.md#dec-018--domain-kural-ihlali-exceptionı-ve-service-ön-kontrolleri)) | Onayda yeterlilik iki kez (ön kontrol + koruma) hesaplanır | Korunur; Faz 3'te depo stoklarına genişler |
| Gerçek SQL Server (Testcontainers) testleri, InMemory yok | Constraint, transaction ve migration davranışı gerçek motorda, Windows ve Linux'ta aynı imajla kanıtlanır | Testler çalışan Docker gerektirir; LocalDB geri dönüşü yok ([DEC-011](DECISIONS.md#dec-011--testcontainers-mssql-ile-test-başına-izole-veritabanı)) | Korunur |
| Otomatik migration yok, secret'larda fail-fast | Şema değişikliği bilinçli adımdır; eksik yapılandırma sessizce geçmez | Kurulumda manuel `dotnet ef database update` | Faz 6'da yalnız geliştirme profili için yeniden değerlendirilir ([DEC-003](DECISIONS.md#dec-003--otomatik-migration-yok-ve-yapılandırmada-fail-fast)) |

### 10.2 Bilinen sınırlar

| Sınır | Bugünkü durum | Çözüm fazı |
| --- | --- | --- |
| **Tek fiyat modeli** | Product yalnızca `Price` taşır; Purchase siparişleri de bu değeri snapshot alır. Alış maliyeti, stok değerlemesi ve brüt kâr hesaplanamaz. | Faz 3, Paket 1 |
