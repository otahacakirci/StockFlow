---
trigger: model_decision
description: "Bir kodlama oturumuna başlarken veya bitirirken, görev planlarken, yeni kavram adlandırırken, mimari/uygulama kararı verirken ya da bağlam dosyalarını eklerken, bölerken, taşırken veya silerken uygula."
---

# İş Akışı ve Bağlam Yaşam Döngüsü Kuralları

## Kaynak hiyerarşisi
1. `docs/DESIGN.md` — Normatif ürün ve tasarım belgesi; kod ondan saparsa hatalı olan koddur (düzelt veya `agent-finding` issue'su). Yalnız belgedeki "Değişiklik kuralı"nın üç yoluyla güncellenir: kullanıcının o değişikliğe açık onayı (ölçüte uyuyorsa `DEC`), faz PR'ının ayrıntılı gereksinimleri (GATE-03, [DEC-012](../../docs/DECISIONS.md); mevcut `[ZORUNLU]` maddeyi gevşetemez) ve anlamı değiştirmeyen düzeltme. Değişiklik PR açıklamasında madde kimliğiyle listelenir.
2. `docs/DECISIONS.md` — Onaylanan mimari, altyapı ve kapsam kararları (repodaki tek karar günlüğü; ayrı ADR klasörü açılmaz).
3. `docs/GLOSSARY.md` — Türkçe kavram → İngilizce kod ve Türkçe UI etiketi.
4. `docs/ARCHITECTURE.md` — Kodun bugünkü yapısı. Kod ile çelişirse kod doğrudur, belge düzeltilir.
5. `docs/roadmap.md` — Kullanıcının kişisel yol haritası. Yön için okunur; kullanıcı açıkça istemedikçe **düzenlenmez**. Faz kapsamı DESIGN §2.3'te onaylıdır; faz yalnızca DESIGN §2.2 kapı koşulları (GATE-01…04) sağlandığında başlar. Kapı dışı ihtiyaç önce DESIGN + DEC ile açılır (SCOPE-03).

## Oturum prosedürü
- **Başlarken:** `docs/ARCHITECTURE.md` ile `docs/DECISIONS.md` dizinini oku ve dokunacağın alanın DEC kayıtlarını aç; özellik/kapsam işinde ilgili `docs/DESIGN.md` bölümünü, roadmap işinde ilgili fazı oku. Dokunacağın yolun `.agents/rules/` dosyasını oku; ardından kodu ve en yakın testleri doğrudan incele.
- **Kapsam:** Tek görevin sınırında kal; ilgisiz düzeltme veya kapsam dışı iş ekleme; kapısı açılmamış fazın bileşenini erkenden ekleme; kullanıcının alakasız değişikliklerini geri alma.
- **Eleştiri ve öneri:** Eylem kısıtları dosya değişikliğini bağlar, görüşü bağlamaz. DESIGN, bir DEC, bu kurallar veya kullanıcının isteği daha kötü bir sonuca götürüyorsa bunu gerekçe, alternatif ve bedeliyle söyle; tercihen işe başlamadan önce, tek ve net bir tavsiyeyle. "Belgede kayıtlı" bir kararın doğru olduğunun kanıtı değildir. Kullanıcı karar verdikten sonra tartışmayı yeniden açma; yeni bir bilgi çıkmadıkça kararı uygula. Öneri dosya değişikliği gerektiriyorsa onay katmanı geçerlidir; kalıcı karar ihtiyacı `Önerildi` durumunda DEC taslağı olarak yazılabilir.
- **Kapsam dışı bulgu:** Görev dışında bir hata veya kural ihlali görürsen düzeltme; bağlam tazeyken o oturumda doğrula ve kanıtla yaz (`dosya:satır`, başarısızlık senaryosu, ihlal edilen kural/FR/NFR). Doğrulanamayanı "olası" diye işaretle. Bulgu dosyası tutulmaz, sonraki oturuma ön kontrol yüklenmez; kalıcı kayıt yalnız kullanıcı onayıyla `agent-finding` etiketli GitHub issue'sudur, açmadan önce `gh issue list --label agent-finding` ile kopya ara. İlgili alana dokunan oturum bu etiketle yalnız o alanın açık issue'larına bakabilir.
- **Adlandırma:** Yeni tip, enum, sütun, hata kodu veya yapılandırma anahtarından önce `docs/GLOSSARY.md`.
- **Belirsizlik:** Tanımsız davranış, çelişki veya kapsam dışı ihtiyaçta kural uydurma; kullanıcıya sor, cevabı `DEC-XXX` olarak kaydet.
- **Faz açılışı:** Bir roadmap fazına başlarken önce kapı koşullarını doğrula (önceki fazın kanıtı yeşil, gerekli DEC'ler `Onaylandı`). Her faz PR'ı uyguladığı kapsamın ayrıntılı FR/BR/AC maddelerini `docs/DESIGN.md`'ye ekler ve testlerle kanıtlar (GATE-03). Fazın ilk PR'ı ayrıca bağlamın faz boyunca nasıl değişeceğini planlar (ör. proje ayrımında glob'ların taşınması, API için yeni kural dosyası, Docker için `DEPLOYMENT.md`) ve bu planı PR açıklamasına yazar.

## Bağlam yaşam döngüsü
Bağlam, kodla birlikte yaşayan bir yapıdır: yalnızca içerik değil, dosya seti de görevle birlikte değişebilir. Bağlam değişiklikleri koddan ayrı değil, **aynı commit/PR** içinde yapılır.

### İzin verilen işlemler
| İşlem | Ne zaman |
|---|---|
| Güncelle | Açıklama, sayı, imza, sözleşme, kural veya referans koddan/onaylı kararlardan sapmışsa |
| Oluştur | Yeni bir kod alanı (proje, katman, altyapı) mevcut dosyaların kapsamadığı tekrar eden kurallar veya bilgi getiriyorsa |
| Böl | Dosya boyut bütçesini aşmışsa veya birbirinden bağımsız iki konuyu taşıyorsa |
| Birleştir / sil | Kapsamı ortadan kalkmışsa (glob hiçbir dosyaya uymuyor, anlattığı alan yok), içerik başka dosyayı tekrarlıyorsa veya değer üretmiyorsa. Silme `git rm` ile; içerik geçmişte kalır, korunması gereken bilgi önce hedef dosyaya taşınır |
| Taşı / yeniden adlandır | Kod yapısı değiştiyse; glob'lar ve bütün göreli bağlantılar aynı değişiklikte düzeltilir |

Yeni dosya açmadan önce mevcut bir dosyaya bölüm eklemenin yeterli olup olmadığını değerlendir; varsayılan tercih daha az dosyadır.

### Boyut bütçeleri
- `AGENTS.md` ≤ ~100 satır; `CLAUDE.md` ≤ ~40 satır; her kural dosyası ≤ ~120 satır.
- `docs/` belgelerinde bir bölüm kendi başına bir okuyucu kitlesine hitap edecek kadar büyüdüyse ayrı belgeye bölünür.

### Tek dizin kuralı
- Her `docs/` belgesi `AGENTS.md` → **Hızlı Referans Haritası**'nda listelenir.
- Her `.agents/rules/` dosyası `AGENTS.md` haritasında ve `CLAUDE.md` → Konu kuralları bölümünde (kapsam tablosu + `@.agents/rules/<dosya>.md` import satırı) listelenir.
- Dosya eklemek, silmek, taşımak veya bölmek bu listeleri aynı değişiklikte güncellemeyi içerir. Listede olmayan bağlam dosyası, dosyası olmayan liste girdisi bırakılmaz.
- Yeni kural dosyası mevcut kural dosyalarıyla aynı frontmatter'ı taşır: `trigger` (`glob` veya `model_decision`), gerekiyorsa `globs`, ve ne zaman uygulanacağını söyleyen `description`.

### Yetki katmanları
| Katman | Kapsam |
|---|---|
| Serbest | `ARCHITECTURE.md`, `GLOSSARY.md`, kural dosyalarının içeriği, yeni kural dosyası, referans listeleri, bağlantı ve glob düzeltmeleri |
| Serbest, özette bildirilir | Bağlam dosyası oluşturma, silme, bölme, birleştirme, taşıma |
| Kullanıcı onayı gerekir | `DESIGN.md` kapsam/davranış değişikliği; `AGENTS.md` **Değişmez Kurallar**; güvenlik, mimari veya test kısıtını **gevşeten** her kural değişikliği (sıkılaştırmak serbest); `DEC` kaydını `Onaylandı` yapmak; `roadmap.md` |

- Onay gerektiren bir ihtiyaç görürsen değişikliği yapma; gerekçesiyle kullanıcıya öner. Kalıcı bir karar ihtiyacı için `docs/DECISIONS.md`'ye `Önerildi` durumunda taslak kayıt yazabilirsin.
- `DEC` kayıtları silinmez; geçersiz kalan karar `Geçersiz kılındı (DEC-YYY)` olur.
- Bir kuralı görevini kolaylaştırmak için değiştirme; kural yanlışsa bunu kullanıcıya söyle.

## Görevi bitirmek
1. **Doğrulama:** En dar ilgili testler, ardından `dotnet build` ve `dotnet test`; çalıştırılamayan kontrolleri açıkça raporla. Commit/push öncesinde `scripts/validate-repository-hygiene.ps1`.
2. **Bağlam gözden geçirmesi (zorunlu):** Yaptığın değişikliklere bak ve `AGENTS.md`, `CLAUDE.md`, `docs/`, `.agents/rules/` dosyalarını kendi değerlendirmenle incele; yukarıdaki yaşam döngüsü işlemlerinden gerekeni uygula. Tipik eşleşmeler:

| Değişiklik | Gözden geçir |
|---|---|
| Dosya, sınıf, endpoint, paket, startup kaydı eklendi/silindi/taşındı | `docs/ARCHITECTURE.md`; yol değiştiyse kural glob'ları ve `CLAUDE.md` eşlemesi |
| Entity, ilişki, constraint, migration | `docs/ARCHITECTURE.md` §4, gerekiyorsa `docs/DESIGN.md` §6 |
| Yeni kavram, enum, hata kodu kalıbı, yapılandırma anahtarı | `docs/GLOSSARY.md` |
| Yeni proje/katman/altyapı alanı (API, Docker, CI…) | Yeni kural dosyası veya belge gerekip gerekmediği |
| Onaylanan kalıcı karar | `docs/DECISIONS.md` (+ etkilenen belgeler) |
| Onaylı kapsam/ürün davranışı değişikliği | `docs/DESIGN.md` + `DEC` |
| Kurulum, komut, secret anahtarı | `README.md`, `docs/ARCHITECTURE.md` §1 |
| Build/test taban çizgisi | `docs/ARCHITECTURE.md` §6 |

3. **Bağlam sağlık kontrolü:**
   - Her kural dosyasının glob'u en az bir mevcut dosyaya uyuyor mu?
   - Değiştirdiğin belgelerdeki göreli bağlantılar çözülüyor mu?
   - Belgelerde adı geçen ve dokunduğun alana ait sınıf/metot/dosya adları hâlâ var mı?
   - Boyut bütçeleri aşıldı mı?
   - Tek dizin kuralı sağlanıyor mu (her dosya listede, her liste girdisinin dosyası var)?
4. **Görev özeti:** Ne değişti; hangi doğrulamalar çalıştı (sonuçlarıyla); **Bağlam değişiklikleri** başlığı altında oluşturulan/güncellenen/silinen bağlam dosyaları ve nedenleri (değişiklik yoksa nedenini bir cümleyle); `DESIGN.md` değiştiyse ne değişti; varsa **Kapsam dışı bulgular** başlığı altında doğrulanmış/olası bulgular (yoksa başlık yazılmaz); işin hangi roadmap fazına katkı yaptığı.
