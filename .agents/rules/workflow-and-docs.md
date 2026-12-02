---
trigger: model_decision
description: "Bir kodlama oturumuna başlarken veya bitirirken, görev planlarken, yeni kavram adlandırırken ya da mimari/uygulama kararı verirken uygula."
---

# İş Akışı ve Dokümantasyon Kuralları

## Kaynak hiyerarşisi
1. `docs/DESIGN.md` — Normatif ürün ve tasarım belgesi. Rutin işte değiştirilmez; yalnızca kullanıcı onaylı `DEC-XXX` kararlarını yansıtmak veya açık sapmayı düzeltmek için güncellenir ve değişiklik görev özetinde belirtilir.
2. `docs/DECISIONS.md` — Uygulama sırasında onaylanan mimari, altyapı ve kapsam kararları.
3. `docs/GLOSSARY.md` — Türkçe kavram → İngilizce kod ve Türkçe UI etiketi.
4. `docs/ARCHITECTURE.md` — Kodun bugünkü yapısının özeti. Kod ile çelişirse kod doğrudur, belge düzeltilir.
5. `docs/roadmap.md` — Kullanıcının kişisel yol haritası. Yön için okunur; kullanıcı açıkça istemedikçe **düzenlenmez**. Gereksinim kaynağı değildir: bir faz kapsam açıyorsa önce DESIGN + DEC (DESIGN SCOPE-03).

## Oturum prosedürü
- **Başlarken:** `docs/ARCHITECTURE.md` ve `docs/DECISIONS.md` oku; özellik/kapsam/iş kuralı işinde ilgili `docs/DESIGN.md` bölümünü, roadmap'e bağlı işte ilgili fazı oku. Dokunacağın yolun `.agents/rules/` dosyasını oku. Ardından ilgili kodu ve en yakın testleri doğrudan incele — belgeyi doğrulanmış gerçek sayma.
- **Kapsam:** Tek görevin sınırında kal. İlgisiz düzeltme, yeniden düzenleme veya bonus ekleme. Kullanıcının alakasız değişikliklerini geri alma.
- **Adlandırma:** Yeni tip, enum, sütun, hata kodu veya yapılandırma anahtarından önce `docs/GLOSSARY.md`'ye bak; kod İngilizce, UI metni Türkçe.
- **Belirsizlik:** DESIGN'da tanımlanmamış davranış, çelişki veya kapsam dışı bir bileşen ihtiyacı görürsen sessizce kural uydurma; kullanıcıya sor ve cevabı `DEC-XXX` olarak kaydet.
- **Karar kaydı:** Kalıcı bir mimari, kütüphane, şema, test altyapısı veya kapsam kararı onaylandığında `docs/DECISIONS.md` şablonuyla numaralı kayıt ekle. Karar ürün davranışını değiştiriyorsa ilgili `docs/DESIGN.md` bölümünü aynı değişiklikte güncelle.

## Görevi bitirmek ve bağlamı taze tutmak
1. En dar ilgili testleri, ardından `dotnet build` ve `dotnet test` çalıştır; çalıştırılamayan kontrolleri açıkça raporla. Commit/push öncesinde `scripts/validate-repository-hygiene.ps1`.
2. **Bağlam gözden geçirmesi (zorunlu adım):** Kapatmadan önce yaptığın değişikliklere bak ve kullandığın ya da etkilediğin bağlam dosyalarını (`AGENTS.md`, `CLAUDE.md`, `docs/`, `.agents/rules/`) incele. Dar bir tetik listesine bağlı kalma, kendi değerlendirmeni kullan: bir açıklama, imza, sözleşme, kural, sayı veya referans koda ya da onaylı kararlara göre eskimiş, eksik veya tutarsızsa doğrudan güncelle. Tipik eşleşmeler:

| Değişiklik | Gözden geçir |
|---|---|
| Yeni/silinen/taşınan dosya, sınıf, endpoint, paket, startup kaydı | `docs/ARCHITECTURE.md` |
| Entity, ilişki, constraint, migration | `docs/ARCHITECTURE.md` §4, gerekiyorsa `docs/DESIGN.md` §6 |
| Yeni kavram, enum, hata kodu kalıbı, yapılandırma anahtarı | `docs/GLOSSARY.md` |
| Onaylanan kalıcı karar | `docs/DECISIONS.md` (+ etkilenen belgeler) |
| Onaylı kapsam/ürün davranışı değişikliği | `docs/DESIGN.md` + `DEC` |
| Kurulum, komut, secret anahtarı | `README.md`, `docs/ARCHITECTURE.md` §1 |
| Kodlama kuralı/sınır değişti | İlgili `.agents/rules/*.md`, gerekirse `AGENTS.md` |
| Build/test taban çizgisi değişti | `docs/ARCHITECTURE.md` §6 |

3. `docs/roadmap.md`'ye dokunma; görev özetinde işin hangi roadmap fazına katkı yaptığını belirtmek yeterlidir.
4. Görev özetinde: ne değişti, hangi doğrulamalar çalıştı (sonuçlarıyla), hangi bağlam belgeleri güncellendi, `DESIGN.md` değiştiyse ne değişti.
