---
name: BPM — Organizasyon ekranı
status: draft
updated: 2026-09-28
sources:
  - (the owner's reference 15, not in the repository) DESIGN.md   # ürünün görsel kimliği (Enterprise Orchestration System)
  - FrontEnd/css/tokens.css                              # o kimliğin koddaki tek kaynağı
components:
  org-card:
    width: 168px
    border: 1px solid {colors.border}
    borderTop: 2px solid {colors.cobalt}
    rounded: '{rounded.DEFAULT}'
    padding: 4px 8px 6px
    shadow: none
  org-dept:
    background: '{colors.canvas}'
    border: 1px solid {colors.border-hover}
    rounded: '{rounded.lg}'
    headerBackground: '{colors.primary}'
    headerPadding: 4px 8px
    shadow: none
  org-connector:
    stroke: 1px solid {colors.border-hover}
    gap: 12px
  org-toolbar:
    height: 46px
    controlHeight: 30px
---

# Organizasyon ekranı — Design Spine

Bu dosya ürünün görsel kimliğini **tekrar etmez**; renk, yazı tipi, köşe ve gölge değerleri
`DESIGN.md` (Enterprise Orchestration System) ve onun koddaki karşılığı `css/tokens.css`'te durur.
Burada yalnızca Organizasyon ekranının o sisteme eklediği **yoğunluk farkı** yazılıdır.
Yerleşim ve davranış `EXPERIENCE.md`'de. Çelişkide spine'lar mock'ları geçer.

## Brand & Style

Kurumsal ve sakin; ama bu ekran bir vitrin değil, **çalışma tezgâhı**. Ürün geneli "geniş kenar
boşluğu, kurumsal ağırlık" der; Organizasyon ekranı bilinçli olarak bunun tersine, **yoğun** çalışır:
kullanıcının gördüğü alanın neredeyse tamamı şemadır.

## Colors

Yeni renk yok. Kullanım kuralları:

- Departman başlığı `{colors.primary}` (lacivert) — şemada yön bulmayı sağlayan tek koyu yüzey.
- Pozisyon kartının üst çizgisi `{colors.cobalt}`.
- "Atanmamış" kutusunun başlığı `{colors.text-muted}` — gerçek bir departman olmadığını renkle söyler.
- Arama eşleşmesi ve bırakma hedefi `{colors.accent-soft}` zemin; o anki eşleşme `{colors.accent}` çerçeve.
  Turuncu bu ekranda yalnızca "buraya bak" anlamı taşır. [ASSUMPTION]

## Typography

Şema içinde tek boyut ailesi: 12px (`label-sm` ölçüsü). Pozisyon ve departman adı başlık fontu,
600 ağırlık; kişi adları gövde fontu, 400. Ekran başlığı `headline-sm` (18px); `eyebrow` ve açıklama
paragrafı bu ekranda kullanılmaz.

## Layout & Spacing

- Sayfa `max-width: 1280px` ile **sınırlanmaz**; içerik sütununun tamamını kullanır. [ASSUMPTION]
- Sayfa dikey kaymaz: araç çubuğu + kalan yüksekliğin tamamı şema alanı.
- Şema içi boşluk 4 / 8 / 12px'tir (`space-xs`, `space-sm`, bağlantı çizgisi 12px); 16px yalnızca
  şema alanının iç kenar boşluğu. Ürün genelindeki 24–40px boşluklar burada yok.

## Elevation & Depth

Şemada **gölge yok** (Level 0 + 1px kenar). Yüzlerce kutuda gölge hem görsel gürültü hem boyama
maliyetidir. Dialog'lar ürün standardındaki `shadow-modal`'ı korur.

## Shapes

Kart `{rounded.DEFAULT}` (4px), departman kutusu `{rounded.lg}` (8px). Bağlantı çizgileri köşesiz, 1px.

## Components

- **Pozisyon kartı** — sabit 168px genişlik; ad tek satır, taşarsa üç nokta. Altında kişiler, her biri tek
  satır düz metin (avatar ve chip yok). Boş pozisyonda italik "Boş".
- **Departman kutusu** — ince lacivert başlık (ad + kişi sayısı), içinde pozisyon ağacı.
- **Atanmamış kutusu** — departman kutusu biçiminde, gri başlıklı.
- **Araç çubuğu** — tek satır, 30px kontroller: başlık, sayılar, arama, ekleme düğmeleri, yakınlaştırma grubu.
  Ekleme düğmeleri ikincil stildedir; bu ekranda turuncu ana eylem düğmesi yok (tek bir "ana eylem" yok). [ASSUMPTION]

## Do's and Don'ts

| Yap | Yapma |
|---|---|
| Kutuyu 1px kenarla ayır | Kartlara gölge, degrade, avatar ekleme |
| Kişiyi tek satır metin olarak yaz | Kişi başına birden fazla eleman (chip + avatar + ikon) |
| Aynı seviyedeki yaprakları alt alta diz | Tüm şemayı yan yana yay (sayfa genişliği patlar) |
| Değerleri `var(--…)` ile `tokens.css`'ten al | Bu ekrana özel sabit renk/boyut yazma |
