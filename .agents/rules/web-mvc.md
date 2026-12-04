---
trigger: glob
globs: "StockFlow.Web/Controllers/**, StockFlow.Web/Views/**, StockFlow.Web/ViewModels/**, StockFlow.Web/Mapping/**, StockFlow.Web/ModelBinding/**, StockFlow.Web/Models/**, StockFlow.Web/TagHelpers/**, StockFlow.Web/ViewComponents/**, StockFlow.Web/wwwroot/js/**, StockFlow.Web/wwwroot/css/**"
description: "MVC sunum katmanı: ince controller, ServiceResult→HTTP eşlemesi, rol yetkisi, antiforgery, ViewModel sınırı, Türkçe UI ve tr-TR biçimlendirme."
---

# Web / MVC Kuralları

## İnce Controller (DESIGN §3.2–§3.3, ARCH-01, ARCH-02, ARCH-07)
- Controller `ApplicationDbContext` enjekte etmez ve iş kuralı içermez; model binding, ViewModel doğrulama, Service çağrısı ve sonuç seçimi yapar.
- Controller Application port'larını (`StockFlow.Application.Ports`) kullanmaz. Service'e ViewModel değil `*Request` verir, View'a `*Response` değil ViewModel verir; eşleme `Mapping/<Domain>Mappings` içinde elle yazılır (AutoMapper yok) ve yeni alan eşlemesiyle birlikte eklenir.
- Sunum katmanı (controller, ViewModel, `Mapping`, `Models`, `ModelBinding`, `TagHelpers`, `ViewComponents`, View) `StockFlow.Infrastructure.Data`'ya, EF Core'a ve Domain entity sınıflarına bağlanmaz; Domain enum'ları gösterilebilir. Domain'e yazım yalnız Service üzerinden yapılır (`Architecture/ArchitectureTests`).
- Entity tipleri action parametresi veya View modeli olamaz; giriş için `*InputModel`, çıkış için `*ViewModel`/`*PageViewModel` kullan (`docs/GLOSSARY.md` §5).
- Sunucunun hesapladığı değerler (`UnitPrice`, `TotalAmount`, edit sırasında `StockQuantity`) POST modeline **eklenmez**; istemciden gelse bile bağlanamamalıdır (AC-05).
- Kayıt controller'ı `Controllers/AppControllerBase`'den türer. 404/500, güvenli dönüş URL'si, hata sayfası modeli (`ErrorViewModel.For`) veya sonuç eşlemesi controller'a kopyalanmaz; yeni ortak davranış tabana eklenir (NFR-ERR-07).
- DataAnnotations uzunluk sınırları Domain `const`'larından okunur (`Product.MaximumNameLength`, `ContactInformationLimits`…), mesajda sayı yerine `{1}` kullanılır. Entity sınıfına izin verilen tek başvuru, derlemede gömülen bu sabitlerdir.

## ServiceResult → HTTP eşlemesi (NFR-ERR-01…04, NFR-ERR-07, FR-UX-02)
- Status ve görünüm `result.Error` (ilk hata) ile seçilir; `result.Errors` içindeki **bütün** hatalar `ModelState`'e yazılır (formda `RejectForm`, onay sayfasında `AddModelErrors`). Alan anahtarı yalnız `error.Field`'dır; boşsa hata model düzeyindedir. Controller'da hata kodundan alana eşleme yazma; alan eksikse Service'te `Field` doldur.
- Okuma ve silme sonuçları `MapResult` / `MapFailure` / `DeletionFailureAsync` ile eşlenir; controller kendi `NotFoundErrorCode`'unu bildirir.
- `Validation` veya `Field` taşıyan ret (`IsFormError`) → alan bazlı hata + aynı form, HTTP 400 (`RejectForm(result.Errors, prefix)`); girilen değerler ve seçim listeleri yeniden yüklenir (FR-PARTY-05).
- Kayıt formunda `!ModelState.IsValid` de aynıdır: formu döndürmeden önce `RejectForm()` çağır. Çağrı yeniden yüklemeden önce gelir; yükleme 404/409/500 üretirse o durum geçerli olur. Formu 200 ile yeniden gösterme.
- `NotFound` → ilgili domain listesine dönüş bağlantısı veren güvenli 404 görünümü.
- Alanı olmayan `BusinessRule` → güncel veriyle yeniden oluşturulmuş onay/detay görünümü, HTTP 409.
- `Conflict` (eşzamanlılık) → model düzeyi hata + güncel veriyle yeniden oluşturulan görünüm, HTTP 409; asla 500 değil. Formda girilen değerler korunur; sipariş artık Draft değilse eylem sayfası yerine Details gösterilir.
- **Form token'ı (DEC-019, BR-CONC-07):** Ürün düzenleme, Draft düzenleme ve Draft onay/iptal/silme formları kaydın `RowVersion` token'ını gizli alanla geri gönderir (`asp-for="Input.RowVersion"`, eylem sayfasında `name="RowVersion"`); InputModel'de zorunlu doğrulama yoktur, eksik token Service'te `Conflict`'tir. Form reddinde (400) gönderilen token korunur; `Conflict`'te girdi korunur, token `ModelState.Remove` + güncel değerle yenilenir ve kaydın güncel değerleri sayfa modelinin `Conflicting*` alanıyla gösterilir. `RowVersion` taşıyan yeni düzenleme/eylem sayfası aynı kalıba uyar.
- Beklenmeyen tipli sonuç → güvenli 500 görünümü. Gerçek exception'ları `try/catch` ile yutma; merkezi middleware'e bırak.
- Belirli bir hataya özel görünüm gerekiyorsa domain'in `*ServiceErrorCodes` sabitiyle karşılaştır; metin karşılaştırma yapma.

## Ortak görünüm bileşenleri (FR-UX-06)
- 404 görünümü yalnız `Views/Shared/NotFound.cshtml`'dir; klasöre özel `NotFound.cshtml` ekleme. Yeni kayıt controller'ı `NotFoundPage` (`Models/NotFoundViewModel`: metinler ve dönülecek liste) bildirir.
- Liste sayfalaması `<vc:pagination>` iledir; sayfalama işaretlemesini view'a kopyalama. Bütün filtre, sıralama ve `PageSize` tek `listRoute` nesnesiyle `route-values`'a verilir (düzenleme dönüş URL'si aynı nesneden üretilir); yeni filtre bu nesneye eklenir. Tarihler `yyyy-MM-dd` metni olarak geçer.
- Menü bağlantısının etkinliği `active-nav` (yalnız controller) veya `active-nav` + `active-nav-match-action` ile verilir; view'da `RouteData` karşılaştırması yazma.
- Enum etiketi, taraf etiketi ve rozet/CSS sınıfı yalnız `*Display` sınıflarından okunur (`OrderTypeDisplay`, `OrderStatusDisplay`, `StockMovementTypeDisplay`); view'da `@functions` veya `switch` ile etiket üretme.

## Yetki ve güvenlik (DESIGN §4, SEC-01…SEC-06)
- Rol kontrolü her zaman `[Authorize(Roles = AppRoles.Admin)]` gibi endpoint seviyesinde yapılır; UI'da gizleme yalnızca deneyim içindir. Rol adı string literal yazılmaz, `AppRoles` kullanılır.
- Global fallback policy kimlik ister; yeni anonim uç yalnızca bilinçli `[AllowAnonymous]` ile açılır.
- Durum değiştiren her işlem `[HttpPost]` + `[ValidateAntiForgeryToken]`; GET yalnızca onay sayfası üretir.
- Dönüş/iptal URL'leri yalnız `Url.IsLocalUrl` geçen değerlerdir; aksi hâlde filtresiz listeye düş.
- Kullanıcıya teknik ayrıntı, stack trace, SQL hatası veya kimlik doğrulama ipucu gösterme (SEC-05, FR-UX-03).

## Arayüz ve metin (DESIGN §5.6–§5.8)
- Bütün görünen metinler doğal Türkçedir; enum ve sınıf adlarını gösterme, `docs/GLOSSARY.md` §2 UI etiketlerini kullan.
- Parasal tutarlar `tr-TR` + Türk lirası; tarih/saatler UTC olduğu açıkça belirtilerek gösterilir.
- Liste ekranlarında filtre, sıralama ve sayfa boyutu (10/20/50/100) sayfa bağlantılarında korunur (FR-QUERY-04).
- Ondalık girdiler `TurkishDecimalModelBinder` + `wwwroot/js/stockflow-validation.js` ile virgüllü kabul edilir; belirsiz (nokta/binlik ayırıcılı) değer Service'e ulaşmadan reddedilir. Binder mesajı alan adını `[Display(Name = ...)]` metadata'sından alır; binder'a alan adı sabitleme (FR-UX-05).
- Admin'e özel eylem düğmeleri Employee için hiç render edilmez; silinemeyecek kayıtta (geçmişi olan) silme kontrolü gösterilmez.
