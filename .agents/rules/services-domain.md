---
trigger: glob
globs: "StockFlow/Services/**, StockFlow/Entities/**"
description: "Service katmanı ve domain: sipariş yaşam döngüsü, atomik onay, fiyat snapshot'ı, silme politikası, tipli hata sonuçları, sorgu ve logging kuralları."
---

# Service ve Domain Kuralları

## Sorumluluk (DESIGN §3.2)
- İş kuralı, durum geçişi, stok kararı, fiyat güvenliği ve transaction sınırı Service katmanındadır. Controller veya View'a iş kuralı taşıma.
- Rol sınırı HTTP katmanının işidir; Service'e rol kontrolü ekleme (audit için kullanıcı kimliği parametre olarak alınabilir).
- Zaman için `DateTime.UtcNow` yerine enjekte edilen `TimeProvider` kullan; testler deterministik kalmalı.

## Sipariş yaşam döngüsü (DESIGN §5.4, §7)
- Yalnız `Draft → Confirmed` ve `Draft → Cancelled` geçişleri vardır. `Confirmed` ve `Cancelled` terminaldir: düzenleme, kalem değişikliği, yeniden onay, iptal ve silme Service'te `BusinessRule` ile reddedilir (BR-STATE-01/02, AC-04).
- Draft oluşturma/düzenleme stok veya `StockMovement` değiştirmez (FR-STOCK-01).
- Sale yalnız Customer, Purchase yalnız Supplier taşır (FR-ORD-04); en az bir kalem, her kalemde var olan Product ve pozitif miktar (FR-ORD-02/03).
- `UnitPrice` yalnızca sunucuda `Product.Price`'tan kopyalanır; mevcut Draft kalemlerinde önceki snapshot korunur. `TotalAmount` her yazımda sunucuda yeniden hesaplanır (FR-ORD-05/06).

## Atomik onay (DESIGN §7.1, BR-ATOM-01…06)
1. Siparişi kalemler ve ürünlerle yükle; var mı ve Draft mı?
2. Taraf, kalem, miktar, Product ve fiyat kurallarını doğrula.
3. `OrderStockConfirmationPlanner` ile yeni stokları **herhangi bir entity'yi değiştirmeden önce** planla; Sale'de tek bir yetersiz kalem bütün işlemi reddeder.
4. Açık transaction içinde stokları uygula, her kalem için tek `StockIn`/`StockOut` ekle, `Status = Confirmed` yap; tek `SaveChangesAsync` + commit.
5. Herhangi bir hatada rollback; sipariş Draft, stoklar ve hareket geçmişi değişmemiş kalır.
- Stok mutasyonu yalnızca bu akıştadır. Yeni bir stok değiştiren akış (düzeltme, iade, transfer) ancak ilgili faz kapısı açıldığında (DESIGN §2.3: açılış hareketi Faz 1; düzeltme, iade, transfer Faz 3) eklenir ve aynı atomiklik sözleşmesine uyar.

## Silme politikası (DESIGN §6.3)
- Category: bağlı Product yoksa. Product: OrderItem ve StockMovement geçmişi yoksa. Customer/Supplier: bağlı Order yoksa. Order: yalnız Draft.
- Kural, UI'da gizlense bile silme anında yarış koşuluna karşı Service'te yeniden doğrulanır.

## Hata sonuçları (NFR-ERR-01, NFR-ERR-02)
- Beklenen hatalar exception değil, `ServiceResult.Failure(new ServiceError(category, code, message))` döner. Kategori: `Validation`, `NotFound`, `BusinessRule`.
- `code` kararlı `domain.reason` biçimindedir ve yalnızca sahibi olan domain'in `*ServiceErrorCodes` kataloğunda tanımlanır (bkz. `ServiceErrorCodeOwnershipTests`). `message` güvenli Türkçe kullanıcı mesajıdır.
- Transaction dışı beklenmeyen kalıcılaştırma hataları `TrackedPersistence` ile loglanır, tracker temizlenir ve yeniden fırlatılır.

## Sorgular (FR-QUERY-01…05, FR-DASH-*)
- Salt-okunur sorgular `AsNoTracking` + yalnızca gereken alanlara projection kullanır; entity grafiği açma.
- Filtre, arama ve sıralama veritabanında uygulanır; sıralama whitelist `*SortOrder` enum'uyla yapılır, kararlı `Id` tie-breaker eklenir.
- Sayfalama için `ListPagingPolicy` kullan (varsayılan 20, üst sınır 100); kendi sayfalama hesabını yazma.
- Ortak iletişim alanı kuralları `ContactInformationPolicy`'dedir; Customer/Supplier'a özgü kurallar kendi Service'lerinde kalır.
- Düşük stok her yerde `StockQuantity <= MinimumStockQuantity`; satış toplamı yalnız Confirmed Sale.

## Logging (NFR-LOG-01, NFR-LOG-02)
- Structured logging kullan: `OrderId`, `ProductId`, `CategoryId` gibi sorgulanabilir alanlar; mesaj şablonu, string birleştirme değil.
- Parola, secret, connection string, e-posta, telefon, adres veya müşteri/tedarikçi adı loglanmaz.
