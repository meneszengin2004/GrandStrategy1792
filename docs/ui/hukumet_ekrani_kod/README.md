# Yönetim ve Siyaset Ekranı (1792 · Osmanlı İmparatorluğu)

Büyük strateji oyunu için hazırlanmış, **%100 çevrimdışı çalışan** (yerel font ve görselli) HTML + CSS + JavaScript arayüz paketi.

## İçerik
- `index.html` — Dîvân, Devlet Özeti ve Kanunlar sekmeli tam ekran yapı
- `styles.css` — Yerel `Cinzel` / `Cormorant Garamond` fontları, 3B pirinç çerçeveler ve bayrak dalga animasyonları
- `app.js` — Veri tabanlı arayüz oluşturma, vezir inceleme çubuğu ve canlı güncelleme API'si
- `assets/flags/`
  - `imperial_1783.png` — Padişah III. Selim sancağı (Bowles 1783)
  - `sadrazam_1783.png` — Sadrazam sancağı (Bowles 1783)
  - `vezir_blue_1783.png` — Diğer 7 vezirin mavi üç hilalli paşa sancağı
- `assets/portraits/` — III. Selim ve Koca Yusuf Paşa portreleri
- `assets/reference_ui.png` — Yüksek çözünürlüklü referans görsel (`2688×1512`)
- `fonts/` — Türkçe karakter destekli `Cinzel` ve `Cormorant Garamond` fontları

## Kullanım
1. Zip'i çıkarın ve `index.html` dosyasını tarayıcıda doğrudan açın.
2. Oyun içinden canlı veri göndermek için:
```js
window.updateGovernmentUI({
  date: "14 Mart 1793",
  metrics: { legitimacy: 62, stability: 71 }
});
```
3. Kapatma butonunu dinlemek için:
```js
window.addEventListener("government:close", () => {
  // Ekranı gizle
});
```
