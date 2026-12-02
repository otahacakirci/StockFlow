# Düzenleme disiplini

Değişiklikleri küçük, izlenebilir ve istenen kapsamla sınırlı tutar; incelemeyi yapan kişi ilgisiz farkları reddeder.

## Kapsam

- Yalnız görevin gerektirdiği dosyaları değiştir; ilgisiz yeniden biçimlendirme, yeniden adlandırma veya refactor yapma; başkasının alakasız değişikliklerini geri alma — `CLAUDE.md` › Asla yapma.
- Gördüğün fakat görev dışında kalan borç veya hatayı düzeltme; raporunda **Gözlemler** başlığı altında `path:line` ile bildir. Örnek bilinen borç: `StockFlow/Services/Orders/OrderService.cs` 950 satırdır; kapsam dışında bölme.
- Çevredeki kodu, aynı klasördeki dosyaları örnek alarak taklit et; tek bir stil kuralını bütün repoya genelleme. Gözlenen kalıplar: Controller ve Service'ler primary constructor ile DI alan `sealed` sınıflardır (`StockFlow/Controllers/CategoriesController.cs:13`), entity ve EF configuration sınıfları `sealed` değildir; Türkçe XML doc yorumları Service katmanında kullanılır (`StockFlow/Services/Common/ServiceResult.cs:3`), Controller/Entity/ViewModel dosyalarında kullanılmaz; küçük yardımcı tipler aynı dosyada durabilir (`StockFlow/Services/Common/ServiceResult.cs:6`, `:39`).
- Kod sembolleri ve dosya adları İngilizce, belgeler ve kullanıcıya görünen metin Türkçe — `CLAUDE.md`.
- Biçim `dotnet format` ile doğrulanır (`dotnet format StockFlow.slnx --verify-no-changes --no-restore`); repoda `.editorconfig` yoktur, stil kuralı uydurma.

## Dosyalar

- Açık onay olmadan dosya silme.
- Elle düzenlenmeyen dosyalar: `StockFlow/Data/Migrations/*.Designer.cs`, `StockFlow/Data/Migrations/ApplicationDbContextModelSnapshot.cs` (`dotnet ef` üretir) ve `StockFlow/wwwroot/lib/**` (üçüncü taraf; `.gitattributes`).
- `docs/roadmap.md` önerilen yönü anlatır; bir roadmap maddesini yalnız `docs/product-spec.md` › 10.1'de fazı `Açık` ise ve fazın gereksinimleri spec'e işlendiyse uygula.
- Yeni paket veya sürüm yükseltmesi önerirken en son sürüm 14 günden yeniyse önceki kararlı sürümü öner ve yayın tarihini insana göster; paket ekleme zaten insan onayı ister (`CLAUDE.md` › Ajan sistemi). Kaynak: issue #9 / PR #89 insan kararı (Testcontainers.MsSql 4.17.0 dört günlüktü, 4.16.0 seçildi — `StockFlow.Tests/StockFlow.Tests.csproj:15`).
- GitHub check adı işin `name:` alanından gelir, yoksa iş kimliğinden. `.github/workflows/ci.yml` işlerinde bilinçli olarak `name:` yoktur; zorunlu kontrol adları bu yüzden iş kimlikleri `dotnet` ve `repo-guards`'tır (`ci.yml:21`, `:86`; README › Katkı akışı ve dal koruması). İş kimliğini değiştirmek veya işe `name:` eklemek ruleset'teki zorunlu kontrolleri karşılanamaz bırakır ve `main`'e birleştirmeyi kilitler; böyle bir değişiklik ruleset güncellemesiyle aynı değişiklik kümesinde, insan onayıyla yapılır (`.github/workflows/**` onay yoludur — `.claude/hooks/agentic/policy.json:35`). Kaynak: issue #10 / #11 insan onaylı oturum öğrenimi.

## Dokümantasyon

Davranış veya yapı değiştiğinde aynı değişiklik kümesinde gözden geçir:

| Değişiklik | Gözden geçir |
| --- | --- |
| Paket, proje, startup veya endpoint | README; etkilenen `.claude/rules/*` |
| Entity, enum, ilişki, invariant veya migration | `docs/product-spec.md` › 6, `docs/database-schema.md`, ilgili ADR, `.claude/rules/data.md` |
| Authentication/authorization veya rol matrisi | `docs/product-spec.md` › 4, README › Roller, `.claude/rules/web-layer.md` |
| Sipariş/stok davranışı | `docs/product-spec.md` › 7, `.claude/rules/orders-stock.md`, testler |
| Kalıcı mimari karar | Yeni ADR (`docs/adr/0000-template.md`) ve `docs/adr/README.md` indeksi |
| Build/test/run komutu | README, `CLAUDE.md` › Komutlar, `.github/workflows/ci.yml` ve `.claude/hooks/agentic/policy.json` (`verifyCommand`) (ikisi de insan onayıyla) |
| Git ignore, staged içerik veya secret politikası | README, `scripts/validate-repository-hygiene.ps1`, `.claude/rules/security.md` |

- Ürün kapsamı (`docs/product-spec.md`) yalnız kullanıcı yetkisiyle değişir; teknik fark gereksinimi sessizce yeniden yazmaz.
- `.claude/` kütüphanesi değişiklikleri `/curate-knowledge` akışıyla yapılır.
- Belgelerde yerel Markdown bağlantısı eklerken hedefin var olduğunu kontrol et; artık otomatik bağlantı doğrulayıcısı yoktur.
