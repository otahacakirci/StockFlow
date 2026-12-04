# StockFlow

[![CI](https://github.com/otahacakirci/StockFlow/actions/workflows/ci.yml/badge.svg)](https://github.com/otahacakirci/StockFlow/actions/workflows/ci.yml)

StockFlow; küçük ve orta ölçekli işletmeler için kategori, ürün, müşteri, tedarikçi, satış/satın alma siparişi ve stok hareketlerini tek ASP.NET Core MVC uygulamasında yöneten örnek bir mini ERP projesidir. Uygulamanın temel değeri, Draft siparişlerin stoğu etkilememesi ve Confirm işleminin sipariş durumu, ürün stokları ile hareket geçmişini tek SQL transaction içinde tutarlı biçimde değiştirmesidir.

## Temel özellikler

- Cookie tabanlı ASP.NET Core Identity login/logout akışı ve global kimlik doğrulama koruması.
- Admin ve Employee rolleri için hem endpoint hem kullanıcı arayüzü seviyesinde yetkilendirme.
- Category, Product, Customer ve Supplier yönetim ekranları.
- Sale ve Purchase türünde, birden fazla ürün kalemi içerebilen Draft siparişler.
- Draft düzenleme; Admin için Confirm, Cancel ve Draft silme işlemleri.
- Confirmed Purchase için satın alma girişi (`PurchaseIn`), Confirmed Sale için satış çıkışı (`SaleOut`) hareketleri ve atomik stok güncellemesi; ürün açılış stoğu `OpeningBalance` hareketiyle deftere girer ve her ürünün hareket net toplamı mevcut stoğa eşittir.
- Ürün, sipariş ve stok hareketlerinde arama/filtreleme, güvenli sıralama ve sunucu taraflı sayfalama.
- Toplam ürün, düşük stok, müşteri, tedarikçi, sipariş, Confirmed satış toplamı ve son siparişleri gösteren dashboard.
- Güvenli ViewModel sınırları, Service katmanında iş kuralları, EF Core SQL Server kalıcılığı ve xUnit testleri.

## Roller

| İşlem | Admin | Employee |
| --- | --- | --- |
| Dashboard, ürün ve kategori görüntüleme | Evet | Evet |
| Ürün ve kategori oluşturma/düzenleme/silme | Evet | Hayır |
| Supplier yönetimi | Evet | Hayır |
| Customer listeleme/oluşturma/düzenleme | Evet | Evet |
| Sipariş geçmişi olmayan Customer silme | Evet | Hayır |
| Sipariş listeleme ve Draft oluşturma/düzenleme | Evet | Evet |
| Sipariş onaylama, iptal etme ve Draft silme | Evet | Hayır |
| Stok hareketlerini görüntüleme | Evet | Evet |

## Teknolojiler

- .NET 10 ve C#
- ASP.NET Core MVC, Razor ve Bootstrap
- ASP.NET Core Identity ve güvenli cookie oturumu
- EF Core 10 ve Microsoft SQL Server provider
- SQL Server LocalDB veya desteklenen tam SQL Server örneği
- xUnit, `Microsoft.AspNetCore.Mvc.Testing`, `Testcontainers.MsSql` ve NetArchTest

Çözüm yalın, 4 projeli bir modüler monolittir ([DEC-007](docs/DECISIONS.md#dec-007--yalın-4-projeli-modüler-monolit-ve-aggregatee-özel-portlar)): `StockFlow.Domain` (entity ve enum'lar, dış paket yok), `StockFlow.Application` (Service'ler, Request/Response DTO'ları, veri erişim port'ları ve roller), `StockFlow.Infrastructure` (EF Core `ApplicationDbContext`, port implementasyonları, migration'lar, Identity ve seeder'lar) ve tek çalıştırılabilir host olan `StockFlow.Web` (MVC, Razor, ViewModel ↔ DTO eşlemesi ve composition root). Bağımlılık yönü proje referansları ve NetArchTest testleriyle zorlanır. Controller sınıfları port veya `ApplicationDbContext` kullanmaz; HTTP giriş/çıkışları ViewModel, iş ve stok kuralları Application Service'leri üzerinden yürütülür.

## Ön koşullar

- [.NET SDK 10.x](https://dotnet.microsoft.com/download/dotnet/10.0)
- Windows geliştirme ortamında SQL Server LocalDB veya erişilebilir bir SQL Server örneği
- PowerShell 5.1 ya da PowerShell 7
- HTTPS geliştirme sertifikası
- Testler için çalışan Docker Desktop veya Docker Engine (Linux konteyner modu)

LocalDB, yerel geliştirme için önerilir; testler LocalDB kullanmaz. Tam SQL Server kullanılırken bağlantı hesabının mevcut `StockFlow` veritabanında migration uygulama yetkisi bulunmalıdır. LocalDB production veya çok kullanıcılı deployment hedefi değildir.

## İlk kurulum

Depo kökünde aşağıdaki komutları çalıştırın:

```powershell
dotnet restore StockFlow.slnx
dotnet tool restore
dotnet dev-certs https --trust
```

### 1. Güvenli bağlantı yapılandırması

Doğrulanmış LocalDB hedefi `(localdb)\MSSQLLocalDB` üzerindeki `StockFlow` veritabanıdır. Aşağıdaki komut bağlantı değerini kaynak kontrollü dosyaya yazmadan User Secrets içinde saklar:

```powershell
$stockFlowConnection = 'Server=(localdb)\MSSQLLocalDB;' + 'Database=StockFlow;Trusted_Connection=True;TrustServerCertificate=True'
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "$stockFlowConnection" --project StockFlow.Web/StockFlow.Web.csproj
Remove-Variable stockFlowConnection
```

Tam SQL Server kullanıyorsanız aynı anahtara yöneticinizin sağladığı güvenli bağlantı değerini yazın. Ortam değişkeni kullanan hostlarda karşılığı `ConnectionStrings__DefaultConnection` anahtarıdır. Gerçek bağlantı dizesini README, `appsettings*.json`, kaynak kod veya log içine eklemeyin.

### 2. Admin ve Employee hesapları

Identity başlangıç kullanıcıları sabit parola içermez. Aşağıdaki örnek e-postalar güvenli örnek domainini kullanır; parolalar çalıştırma sırasında sizden alınır ve yalnız User Secrets içine yazılır:

```powershell
dotnet user-secrets set "IdentitySeed:Admin:Email" "admin@example.com" --project StockFlow.Web/StockFlow.Web.csproj
$adminSeedPassword = Read-Host "Yerel Admin için güçlü parola"
dotnet user-secrets set "IdentitySeed:Admin:Password" "$adminSeedPassword" --project StockFlow.Web/StockFlow.Web.csproj
Remove-Variable adminSeedPassword

dotnet user-secrets set "IdentitySeed:Employee:Email" "employee@example.com" --project StockFlow.Web/StockFlow.Web.csproj
$employeeSeedPassword = Read-Host "Yerel Employee için güçlü parola"
dotnet user-secrets set "IdentitySeed:Employee:Password" "$employeeSeedPassword" --project StockFlow.Web/StockFlow.Web.csproj
Remove-Variable employeeSeedPassword
```

Güvenli ortam değişkeni kullanan bir hostta karşılık gelen anahtarlar şunlardır:

- `IdentitySeed__Admin__Email`
- `IdentitySeed__Admin__Password`
- `IdentitySeed__Employee__Email`
- `IdentitySeed__Employee__Password`

Dört Identity değeri de zorunludur ve iki hesap farklı e-posta kullanmalıdır. Eksik veya geçersiz yapılandırma uygulamayı hassas değer göstermeden başlangıçta durdurur. Seeder mevcut hesabın parolasını değiştirmez veya eski hesabı silmez; eksik rol üyeliklerini idempotent biçimde tamamlar.

### 3. Migration ve çalıştırma

Uygulama migration'ları otomatik uygulamaz. Önce mevcut migration zincirini veritabanına uygulayın, sonra HTTPS profiliyle uygulamayı başlatın:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet ef database update --project StockFlow.Infrastructure/StockFlow.Infrastructure.csproj --startup-project StockFlow.Web/StockFlow.Web.csproj
dotnet build StockFlow.slnx --no-restore
dotnet run --project StockFlow.Web/StockFlow.Web.csproj --launch-profile https
```

Varsayılan profil `https://localhost:7141` ve HTTPS'e yönlendirilen `http://localhost:5117` adreslerini kullanır. Güvenli Identity cookie'si nedeniyle tarayıcıda HTTPS adresini açın.

Yeni migration getiren bir branch'e geçtikten veya `git pull` yaptıktan sonra `dotnet ef database update` komutunu yeniden çalıştırın. Bekleyen migration'ları `dotnet ef migrations list` (aynı `--project` / `--startup-project` parametreleriyle) `(Pending)` olarak gösterir. Adım atlanırsa testler geçse bile uygulama yeni sütunu okuyan ilk sorguda `Invalid column name '…'` (SQL 207) hatası verir; testler her koşuda migration zincirini sıfırdan uyguladığı için bunu yakalamaz.

## Development demo verileri

Demo veriler varsayılan olarak kapalıdır. Yalnız `Development` ortamında ve `DemoData:Enabled=true` olduğunda, Identity seed tamamlandıktan sonra yüklenir:

```powershell
dotnet user-secrets set "DemoData:Enabled" "true" --project StockFlow.Web/StockFlow.Web.csproj
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --project StockFlow.Web/StockFlow.Web.csproj --launch-profile https
```

Ortam değişkeni kullanılıyorsa eşdeğer anahtar şudur:

```powershell
$env:DemoData__Enabled = "true"
```

Demo kümesi 6 kategori, 30 ürün, 10 müşteri, 6 tedarikçi, 24 sipariş, 54 sipariş kalemi ve 60 stok hareketi (30 açılış bakiyesi + 30 onaylı sipariş hareketi) oluşturur. Sabit UTC tarihler, farklı fiyat/stok seviyeleri, Draft/Confirmed/Cancelled durumları ve çok kalemli Sale/Purchase siparişleri dashboard, filtreleme, sıralama ve sayfalama akışlarını görünür kılar. Bütün kişi/şirket adları kurgusal; iletişim bilgileri güvenli örnek değerleridir.

Güvenlik davranışı:

- Production ortamında anahtar açık olsa bile demo seed çalışmaz.
- Sekiz domain tablosundan (sipariş numarası sayaçları dahil) herhangi birinde kayıt varsa seed bütünüyle atlanır; mevcut kayıt silinmez, sıfırlanmaz veya güncellenmez.
- Identity kullanıcıları ve rolleri domain boşluk kontrolünü engellemez.
- Başarılı ilk yüklemeden sonra yeniden çalıştırma kayıtları çoğaltmaz.
- Draft ve Cancelled siparişler stok hareketi üretmez. Confirmed hareketler ve güncel stoklar tek transaction içinde matematiksel olarak tutarlı yazılır.

Demo seed'i sonraki başlangıçlar için kapatmak isterseniz:

```powershell
dotnet user-secrets set "DemoData:Enabled" "false" --project StockFlow.Web/StockFlow.Web.csproj
```

Bu komut daha önce oluşturulmuş demo verileri silmez.

## Format, build ve test

Kod biçimini uygulamak, ardından değişiklik olmadığını doğrulamak için:

```powershell
dotnet format StockFlow.slnx --no-restore
dotnet format StockFlow.slnx --verify-no-changes --no-restore
```

Tam doğrulama akışı:

```powershell
dotnet restore StockFlow.slnx
dotnet build StockFlow.slnx --no-restore
dotnet test StockFlow.slnx --no-restore
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/validate-repository-hygiene.ps1
git diff --check
git status --short
```

GitHub Actions iş akışı ([ci.yml](.github/workflows/ci.yml)) `main` push'unda ve her PR'da Ubuntu üzerinde aynı adımları sırayla çalıştırır: restore, `dotnet build -warnaserror` (uyarı hata sayılır), `dotnet test` (Testcontainers), `dotnet format --verify-no-changes` ve `pwsh` ile depo hijyeni betiği. Test sonuçları TRX artefaktı (`test-results-trx`) olarak yüklenir. PR'ı açmadan önce aynı kontrolleri yerelde çalıştırmak için build adımında `-warnaserror` ekleyin.

Veritabanına dokunan testler, test koşusu başına bir kez başlatılan SQL Server konteynerinde (Testcontainers, sabit `mcr.microsoft.com/mssql/server` imajı) çalışır. Her test benzersiz bir `StockFlow_Tests_<guid>` veritabanı oluşturur, migration uygular ve test sonunda yalnız bu geçici veritabanını siler. Konteyner koşu bitince otomatik kaldırılır. İlk koşuda imaj indirildiği için süre uzayabilir. Test altyapısı uygulamanın bağlantı ayarlarını veya User Secrets değerlerini okumaz. Docker çalışmıyorsa veritabanı testleri geliştirme veritabanına, LocalDB'ye ya da EF Core InMemory sağlayıcısına geri dönmeden, Docker gereksinimini söyleyen bir mesajla açıkça başarısız olur ([DEC-011](docs/DECISIONS.md#dec-011--testcontainers-mssql-ile-test-başına-izole-veritabanı)).

## Veri ve migration notları

- `InitialDomainSchema` migration'ı yedi domain tablosunu oluşturur.
- `AddIdentitySchema` migration'ı Identity tablolarını ve `Orders.CreatedByUserId` ilişkisini ekler.
- `AddRowVersionToProductsAndOrders` migration'ı `Products` ve `Orders` tablolarına `RowVersion` sütununu ekler ([DEC-008](docs/DECISIONS.md#dec-008--stok-eşzamanlılığı-rowversion-ve-sıralı-pesimistik-kilit)).
- `ExpandStockMovementLedger` migration'ı stok hareketlerinde sipariş bağını opsiyonel yapar, genişletilmiş hareket türlerini açar ve mevcut stoklar için açılış bakiyesi hareketlerini üretir ([DEC-014](docs/DECISIONS.md#dec-014--stok-hareket-defteri-opsiyonel-sipariş-bağı-genişletilmiş-türler-ve-açılış-bakiyesi-geçişi)).
- `SequentialOrderNumbers` migration'ı `OrderNumberCounters` tablosunu ekler, mevcut siparişleri `SO-`/`PO-` biçiminde yeniden numaralandırır ve sayaçları tohumlar ([DEC-016](docs/DECISIONS.md#dec-016--sipariş-numarası-tür--yıl-sayacı-ve-yeniden-numaralandırma)).
- Migration'lar `StockFlow.Infrastructure/Data/Migrations/` altındadır; yenisi `dotnet ef migrations add <Ad> --project StockFlow.Infrastructure/StockFlow.Infrastructure.csproj --startup-project StockFlow.Web/StockFlow.Web.csproj` ile eklenir.
- Demo veri eklenmesi şemayı değiştirmez ve yeni migration gerektirmez.
- Confirmed ve Cancelled siparişler terminaldir; yeniden açılmaz, düzenlenmez veya fiziksel olarak silinmez.

## Dokümantasyon haritası

- [Ürün ve tasarım belgesi](docs/DESIGN.md) — kapsam, roller, iş kuralları, kabul senaryoları ve tasarım ödünleşimleri
- [Mevcut kod mimarisi](docs/ARCHITECTURE.md) — modül haritası, fiziksel veri modeli, build/test taban çizgisi
- [Karar günlüğü](docs/DECISIONS.md) — onaylı mimari ve altyapı kararları
- [Terim sözlüğü](docs/GLOSSARY.md) — Türkçe kavramların kod ve arayüz karşılıkları
- [Portföy dönüşüm yol haritası](docs/roadmap.md)

Yapay zekâ ajanları çalışmaya kök [AGENTS.md](AGENTS.md) dosyasından başlamalıdır (Claude Code için [CLAUDE.md](CLAUDE.md)); konu bazlı kodlama kuralları `.agents/rules/` altındadır.
