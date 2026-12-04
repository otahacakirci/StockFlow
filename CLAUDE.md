# CLAUDE.md

Bu depodaki ortak ajan kuralları `AGENTS.md` ve `.agents/rules/` içindedir ve aşağıda içe aktarılır. Kuralları burada çoğaltma; değişiklik gerekiyorsa kaynak dosyayı güncelle.

@AGENTS.md

## Konu kuralları

`.agents/rules/*.md` dosyaları Antigravity için `trigger`/`globs` frontmatter'ı taşır; Claude Code bu klasörü kendiliğinden tanımadığı için hepsi burada içe aktarılır. Her dosya yalnızca kendi kapsamındaki işte uygulanır:

| Kapsam | Kural dosyası |
|---|---|
| `StockFlow.Web/{Controllers,Views,ViewModels,Mapping,ModelBinding,Models,TagHelpers,ViewComponents,wwwroot}/**` | `web-mvc.md` |
| `StockFlow.Domain/**`, `StockFlow.Application/**` | `services-domain.md` |
| `StockFlow.Infrastructure/**`, `StockFlow.Web/{Program.cs,appsettings*.json,Properties}` | `data-persistence.md` |
| `StockFlow.Tests/**` | `testing.md` |
| Oturum başı/sonu, planlama, karar verme, bağlam dosyası ekleme/silme | `workflow-and-docs.md` |

@.agents/rules/web-mvc.md
@.agents/rules/services-domain.md
@.agents/rules/data-persistence.md
@.agents/rules/testing.md
@.agents/rules/workflow-and-docs.md

**Bu liste canlıdır.** Kural dosyası eklendiğinde, silindiğinde, taşındığında veya kapsamı değiştiğinde hem tabloyu hem `@` import satırlarını aynı değişiklikte güncelle (tek dizin kuralı).

## Claude Code'a özgü notlar

- **Görev sonu bağlam gözden geçirmesi ve sağlık kontrolü atlanmaz** (AGENTS.md kural 8). Son mesajda "Bağlam değişiklikleri" başlığıyla neyi oluşturduğunu, güncellediğini veya sildiğini ya da neden değişiklik gerekmediğini belirt.
- **Ortam:** Windows; komutlar PowerShell sözdizimiyle verilir. İlişkisel testler çalışan Docker (Linux konteyner) gerektirir; Testcontainers SQL Server'ı kendisi başlatır.
- **`docs/roadmap.md`** kullanıcının kişisel planıdır; açık talep olmadan düzenleme.
