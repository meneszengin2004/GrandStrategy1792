# 1792 Yılı Osmanlı İmparatorluğu İdari Yapısı (Araştırma Özeti)

Kaynak: `docs/research/1792_osmanli_eyaletleri_ve_vasallari.pdf` (III. Selim dönemi tasarım rehberi)
Makine-okunabilir veri: `src/Game.Godot/assets/data/ottoman_1792_eyalets.json`

## Tarihsel Bağlam ve Terminoloji

- **Ziştovi Antlaşması (Ağustos 1791):** Avusturya sınır hattı.
- **Yaş Antlaşması (9 Ocak 1792):** Kırım Hanlığı, Kefe ve Özi (Oçakov) Kalesi kesin olarak Rusya'ya bırakıldı; kuzeydoğu sınırı **Dinyester Nehri** oldu.
- **Terminoloji:** 1792'de taşranın en üst birimi **Eyalet (Beylerbeylik)**, alt birimi **Sancak (Liva)** idi (*Vilayet* sistemi 1864'te başladı).
- **Özel Statülü Başkent:** **Dersaadet (İstanbul)** — Boğaziçi, Galata, Üsküdar ve Eyüp doğrudan merkezî yönetime bağlıdır (`PID 3`).

## Mevcut Harita (`ids.png`) Eşleştirme ve Eksik Bölünmeler

| Bölge | Eyalet / Vasal | Merkez | Mevcut `ids.png` PID | Durum |
|---|---|---|---|---|
| Merkez | Dersaadet (İstanbul) | İstanbul | `3` | Mevcut |
| Rumeli | Rumeli Eyaleti | Manastır / Sofya | `4, 5, 6, 7, 9, 10, 757` | Mevcut (alt sancaklara bölünmüş) |
| Rumeli | **Silistre (Özi) Eyaleti** | Silistre | — | **Bölünecek (`6`, `13` içinden)** |
| Rumeli | Bosna Eyaleti | Travnik | `8` | Mevcut (merkez notu: Travnik) |
| Rumeli | Mora Eyaleti | Tripoliçe | `11` | Mevcut |
| Rumeli | Cezayir-i Bahr-i Sefid | Gelibolu | `33, 756` | Mevcut |
| Rumeli | Girit Eyaleti | Kandiye | `14` | Mevcut |
| Anadolu | Anadolu Eyaleti | Kütahya | `15, 16, 17, 18` | Mevcut (alt sancaklara bölünmüş) |
| Anadolu | Karaman Eyaleti | Konya | `19` | Mevcut |
| Anadolu | Sivas (Rum) Eyaleti | Sivas | `20` | Mevcut |
| Anadolu | Adana Eyaleti | Adana | `23` | Mevcut |
| Anadolu | **Maraş (Dulkadir) Eyaleti** | Maraş | — | **Bölünecek (`23`, `24` içinden)** |
| Anadolu | Trabzon Eyaleti | Trabzon | `21` | Mevcut |
| Anadolu | Erzurum Eyaleti | Erzurum | `22` | Mevcut |
| Anadolu | **Kars Eyaleti** | Kars | — | **Bölünecek (`22` içinden)** |
| Anadolu | **Çıldır (Ahıska) Eyaleti** | Ahıska | — | **Bölünecek (`21`, `22` içinden)** |
| Anadolu | Van Eyaleti | Van | `25` | Mevcut |
| Anadolu | Diyarbekir Eyaleti | Diyarbakır | `24` | Mevcut |
| Orta Doğu | **Rakka Eyaleti** | Urfa (Ruha) | — | **Bölünecek (`24`, `26` içinden)** |
| Orta Doğu | Halep Eyaleti | Halep | `26` | Mevcut |
| Orta Doğu | Şam Eyaleti | Şam | `27` | Mevcut |
| Orta Doğu | **Trablusşam Eyaleti** | Trablusşam | — | **Bölünecek (`26`, `27` içinden)** |
| Orta Doğu | **Sayda Eyaleti** | Akka / Sayda | — | **Bölünecek (`27` içinden)** |
| Orta Doğu | Musul Eyaleti | Musul | `28` | Mevcut |
| Orta Doğu | **Şehrizor Eyaleti** | Kerkük | — | **Bölünecek (`28`, `29` içinden)** |
| Orta Doğu | Bağdat Eyaleti | Bağdat | `29` | Mevcut |
| Orta Doğu | Basra Eyaleti | Basra | `30` | Mevcut |
| Orta Doğu | **Habeş ve Cidde Eyaleti** | Cidde | — | **Bölünecek (`32` içinden)** |
| Kuzey Afrika | Mısır Eyaleti | Kahire | `31` | Mevcut |
| Kuzey Afrika | Trablusgarp Eyaleti | Trablus | `100, 101` | Mevcut (yarı-bağımsız vasal) |
| Kuzey Afrika | Tunus Eyaleti | Tunus | `98` | Mevcut (yarı-bağımsız vasal) |
| Kuzey Afrika | Cezayir-i Garp Eyaleti | Cezayir | `97` | Mevcut (yarı-bağımsız vasal) |
| Vasal | Eflak Voyvodalığı | Bükreş | `12` | Mevcut (İbrail/Yergöğü doğrudan Osmanlı) |
| Vasal | Boğdan Voyvodalığı | Yaş (Iași) | `13` | Mevcut (Hotin/Bender/Akkerman doğrudan Osmanlı) |
| Vasal | **Ragusa Cumhuriyeti** | Dubrovnik | — | **Bölünecek (`8` kıyısından)** |
| Mümtaz | Mekke Şerifliği | Mekke | `32` | Mevcut (dini özerk mümtaz yapı) |

## Önemli 1792 Harita Notları

- **Fiilen Özerk Alanlar:** Karadağ Prens-Piskoposluğu (Çetine) ve Cebel-i Lübnan Emirliği (Deyrülkamer).
- **1792 Öncesi Kaybedilmiş Eski Vasallar:** Kırım Hanlığı (1783 ilhak / 1792 Yaş) ve Erdel/Transilvanya (1699'dan beri Habsburg) Osmanlı vasalı olarak **yer almamalıdır**.
- **Garp Ocakları:** Cezayir (`97`), Tunus (`98`) ve Trablusgarp (`100`, `101`) yarı-bağımsız vasal statüsünde modellenmelidir.
