# CLAUDE.md

Bu depodaki ortak ajan kuralları `AGENTS.md` içindedir ve aşağıda içe aktarılır. Kuralları burada çoğaltma; değişiklik gerekiyorsa `AGENTS.md`'yi güncelle.

@AGENTS.md

## Claude Code'a özgü notlar

- **Konu kuralları otomatik yüklenmez.** `.agents/rules/*.md` dosyaları Antigravity için `trigger`/`globs` frontmatter'ı taşır; Claude Code bunları kendiliğinden okumaz. Bir dosyayı düzenlemeden önce yoluna uyan kural dosyasını oku:
  - `StockFlow/Controllers|Views|ViewModels|ModelBinding|wwwroot/**` → `.agents/rules/web-mvc.md`
  - `StockFlow/Services|Entities/**` → `.agents/rules/services-domain.md`
  - `StockFlow/Data|Options/**`, `Program.cs`, `appsettings*.json` → `.agents/rules/data-persistence.md`
  - `StockFlow.Tests/**` → `.agents/rules/testing.md`
  - Oturum başı/sonu, planlama, karar verme, bağlam dosyası ekleme/silme → `.agents/rules/workflow-and-docs.md`
- **Bu eşleme canlıdır.** Kural dosyası eklendiğinde, silindiğinde, taşındığında veya glob'u değiştiğinde bu listeyi aynı değişiklikte güncelle (tek dizin kuralı).
- **Görev sonu bağlam gözden geçirmesi ve sağlık kontrolü atlanmaz** (AGENTS.md kural 8). Son mesajda "Bağlam değişiklikleri" başlığıyla neyi oluşturduğunu, güncellediğini veya sildiğini ya da neden değişiklik gerekmediğini belirt.
- **Ortam:** Windows; komutlar PowerShell sözdizimiyle verilir. Testler `(localdb)\MSSQLLocalDB` gerektirir.
- **`docs/roadmap.md`** kullanıcının kişisel planıdır; açık talep olmadan düzenleme.
