---
name: BPM — Organizasyon ekranı
status: draft
updated: 2026-09-28
sources:
  - README.md                    # mimari kararlar, açık iş #15 (organizasyon ekranında kalanlar)
  - CLAUDE.md                    # FrontEnd kuralları, Organizasyon ekranı notu
  - DESIGN.md                    # bu klasördeki görsel delta
---

# Organizasyon ekranı — Experience Spine

## Foundation

Masaüstü web, tek ekran (`organization.html`). UI sistemi: framework'süz HTML + CSS + TypeScript +
Web Components (`README.md` karar 7). Görsel kimlik `DESIGN.md`. Veri tek uç noktadan
(`GET /api/Organization`); her değişiklik tek istek, yanıt güncel organizasyonun tamamı, ekran
yanıttan yeniden çizer (mevcut sözleşme korunur).

**Ölçek hedefi:** 1000 kişi / ~200 pozisyon / ~40 departman ilk açılışta 200 ms altında çizilir;
tarayıcı sınırı `.working/perf-org-chart.html` ile ölçülür (100 / 1000 / 3000 / 10000). [ASSUMPTION — ölçümle kesinleşecek]

## Information Architecture

Ekranda iki bölge var, başka bölge yok:

| Bölge | İçerik | Amaç |
|---|---|---|
| Araç çubuğu | "Organizasyon" · sayılar · arama · + Departman / + Pozisyon / + Kişi · − % + Sığdır · kayıt durumu | Her eylemin tek girişi |
| Şema alanı | Departman ağacı → her kutuda pozisyon ağacı → kartta kişiler; en sonda "Atanmamış" kutusu | Yapıyı görmek ve düzenlemek |

Soldaki Departman / Pozisyon / Kişi listeleri **kaldırılır**: aynı bilgi şemada zaten var (SSOT).
Listelerin işleri şuraya taşınır: ekleme → araç çubuğu; düzenleme/silme → şemada ada tıklamak;
"pozisyonsuz kişiler" → Atanmamış kutusu; bulmak → arama. [ASSUMPTION]

→ Görsel referans: `.working/perf-org-chart.html`. Spine çelişkide kazanır.

## Voice and Tone

| Yap | Yapma |
|---|---|
| "Kaydedildi" | "İşleminiz başarıyla kaydedilmiştir." |
| "Boş" (pozisyon kartında) | "Bu pozisyona atanmış kullanıcı bulunmamaktadır" |
| "Bulunamadı" | "Aramanızla eşleşen sonuç yok, lütfen tekrar deneyin" |
| "3/12" (arama sayacı) | "12 sonuçtan 3.'sü gösteriliyor" |

Açıklama paragrafı ("Soldaki listelerden…") kaldırılır; davranış keşfedilebilir olmalı, anlatılmamalı.

## Component Patterns

| Bileşen | Davranış kuralları |
|---|---|
| Şema alanı | Kalan yüksekliğin tamamı; kendi içinde kayar. Boşluğa basılı sürüklemek kaydırır. Sayfa hiçbir durumda yatay/dikey taşmaz. |
| Ağaç yerleşimi | Alt öğelerinin hepsi yaprak olan düğümde çocuklar **alt alta** dizilir; aksi halde yan yana. Şema aşağı büyür, yana değil. |
| Departman kutusu | Başlığa tıklamak departman formunu açar. Kutuya pozisyon bırakmak pozisyonun departmanını değiştirir. |
| Pozisyon kartı | Ada tıklamak pozisyon formunu açar. Kart sürüklenebilir (başka karta = yöneticisi olur; departman kutusuna = departmanı değişir; üst bölgeye = en üst seviye). |
| Kişi satırı | Tıklamak kişi formunu açar. Sürüklenebilir (karta = pozisyonu olur; Atanmamış kutusuna = pozisyonu kalkar). |
| Atanmamış kutusu | Pozisyonu olmayan tüm kişiler. Hep şemanın sonunda. Kişi bırakma hedefi. |
| Formlar (`<dialog>`) | Mevcut tek `openForm` yolu. Düzenleme formunda **Sil** düğmesi (onay aynı dialog yolundan). Ekleme formlarında **Kaydet ve yeni** (toplu kurulum). [ASSUMPTION] |
| Arama | En az 2 harf, 150 ms gecikmeyle. Kişi, pozisyon, departman adlarında (tr-TR küçük harf). Eşleşmeler vurgulanır; ilki ortaya kaydırılır; Enter sonrakine geçer; sayaç "3/12". Esc temizler. |
| Yakınlaştırma | −/+ düğmeleri (×1.25), yüzdeye tıklamak %100, Ctrl+tekerlek / dokunmatik sıkıştırma imlecin olduğu noktaya göre; aralık %10–%200. **Sığdır** tüm şemayı alana sığdırır (en fazla %100). |

## State Patterns

| Durum | Davranış |
|---|---|
| İlk yükleme | Şema alanında "Yükleniyor…"; araç çubuğu hemen kullanılabilir. |
| Boş organizasyon | "Henüz departman yok." + araç çubuğundaki + Departman. |
| Büyük organizasyon | Açılışta %100, sol üstten; kullanıcı Sığdır ile bütünü görür. Yeniden çizimde yakınlaştırma ve kaydırma konumu **korunur**. |
| Kaydediliyor | Araç çubuğunda "Kaydediliyor…"; bu sürede yeni sürükleme başlamaz. |
| Hata | Backend mesajı (Türkçe) araç çubuğunun altında tek satır; form hatası dialog içinde. |
| Sürükleme | Yalnızca anlamlı hedefler vurgulanır (`changeFor` null değilse); üst "en üst seviye" bölgesi yalnızca pozisyon sürüklenirken görünür. |

## Interaction Primitives

- Fare: tıkla = düzenle, sürükle-bırak = taşı, boşlukta sürükle = kaydır, Ctrl+tekerlek = yakınlaştır.
- Klavye: `/` arama kutusuna odaklanır, Enter sonraki eşleşme, Esc aramayı temizler; `+` / `-` / `0`
  yakınlaştırma (odak metin kutusunda değilken). [ASSUMPTION]
- Sürükle-bırak yerel HTML5 DnD; klavye/dokunmatik taşıma bu turun kapsamı dışında (README açık iş #15).

## Accessibility Floor

- Tıklanabilir adlar gerçek `<button>` (klavyeyle odaklanır, Enter ile açılır).
- Arama sonucu `aria-live` ile okunur ("3/12").
- Vurgular yalnızca renkle değil çerçeveyle de gösterilir.

## Performance

| Kural | Neden |
|---|---|
| Tek `DocumentFragment` ile tek seferde çizim | Tek yerleşim hesabı |
| Kişi başına tek eleman, kartta gölge yok | 1000 kişide eleman ve boyama maliyeti düşük |
| Yakınlaştırma CSS `zoom` ile | Kaydırma çubukları ve sürükle-bırak isabeti doğru kalır |
| Arama dizini çizimden sonra bir kez kurulur | Her tuşta DOM taranmaz |

## Key Flows

**Utkub, 600 kişilik şirketi ilk kez kuruyor.** (1) Boş ekranda + Departman ile "Genel Müdürlük"ü ekler,
**Kaydet ve yeni** ile 8 departmanı art arda girer. (2) + Pozisyon ile her departmana müdür ve takım
liderlerini ekler. (3) + Kişi ile kişileri girer; pozisyonu hemen seçmediklerini Atanmamış kutusunda
görür. (4) **Doruk:** Atanmamış kutusundan kişileri tek tek kartlara sürükler, şema gözünün önünde dolar.
(5) Sığdır ile bütün şirketi tek bakışta görür.

**Umut, Ayşe Yılmaz'ı başka takıma taşıyor.** (1) Aramaya "ayşe" yazar; 4 eşleşme vurgulanır, ilki
ortaya gelir. (2) Enter ile doğru Ayşe'ye gelir. (3) **Doruk:** adını yeni takımın kartına sürükler;
"Kaydedildi", şema yeniden çizilir, Umut aynı yerde kalır.
