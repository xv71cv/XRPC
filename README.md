# XRPC — Özel Discord Rich Presence Aracı (Windows)

Herkesin **istediği resmi** (PC'den görsel yükleyerek, direkt resim/GIF linki yapıştırarak veya Discord Asset Key ile), özel durum yazılarını, sayaç süresini ve tıklanabilir butonlarını kolayca ayarlayabileceği açık kaynaklı Windows masaüstü uygulaması.

**Geliştirici:** `xv71cv`

---

## ✨ Özellikler

- 🖼️ **İstediğin Resmi Koy (3 Farklı Yol):**
  1. **PC'den Resim Seç & Yükle:** Bilgisayarından herhangi bir `PNG`, `JPG`, `GIF` veya `WEBP` dosyasını seç; tek tıkla otomatik olarak yüklenir ve Discord durumuna eklenir.
  2. **Direkt URL / GIF Linki:** İnternetten kopyaladığın herhangi bir resim veya hareketli GIF linkini yapıştır.
  3. **Discord Asset Key:** Kendi Developer Portal uygulamana yüklediğin görsel anahtarını gir.
- 👁️ **Canlı Discord Önizlemesi:** Yaptığın değişiklikleri (büyük görsel, küçük rozet, yazılar, sayaç ve butonlar) sağ taraftaki canlı Discord profil kartında anında gör.
- 🎮 **Aktivite Türleri:** `Oynuyor (Playing)`, `Dinliyor (Listening)`, `İzliyor (Watching)`, `Yarışıyor (Competing)` desteği.
- 🔗 **Tıklanabilir Yazılar & 2 Buton:** Ana satır, alt satır, görsel ve 2 adede kadar özel buton için URL desteği.
- ⏱️ **Özel Sayaç (Timer):** Geçen süreyi göster veya özel saat ofseti belirle.
- 🪟 **Sistem Tepsisi & Otomatik Başlatma:** Arka planda tepside sessizce çalışır; istersen Windows açılışında otomatik başlar.

---

## 🚀 Kullanım (3 Adım)

1. [Releases](https://github.com/xv71cv/XRPC/releases) sayfasından **`XRPC.exe`** (veya `XRPC-Windows-x64.zip`) dosyasını indirip aç.
2. [Discord Developer Portal](https://discord.com/developers/applications) üzerinden **New Application** oluştur ve **General Information → Application ID** numarasını kopyalayıp XRPC'deki **Client ID** kutusuna yapıştır.
3. **Büyük Görsel** için ister **`PC'den Resim Seç & Yükle`** butonunu kullan ister bir resim/GIF linki yapıştır, yazılarını düzenle ve **Bağlan / Güncelle**'ye bas!

> **Not:** Bilgisayarında Discord masaüstü uygulamasının açık olması gerekir. Ayarların aynı klasördeki `config.json` dosyasına otomatik kaydedilir.

---

## 🛠️ Kaynak Koddan Derleme & Doğrulama

Windows'ta ekstra SDK kurmadan yerleşik .NET Framework ile sıfırdan derleyip test edebilirsin:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Bu komut `dist\XRPC.exe`, taşınabilir `dist\XRPC-Windows-x64.zip` ve `dist\SHA256SUMS.txt` dosyalarını üretir, tüm birim testlerini ve WPF arayüz testini çalıştırır.

---

## English Summary

**XRPC** is a lightweight, open-source Windows Discord Rich Presence desktop tool built in C# / WPF. Unlike hardcoded RPC tools, anyone can set **any custom image** (one-click upload from PC via Catbox, direct HTTP/HTTPS image or GIF URL, or Discord Asset Key), custom activity type, live elapsed timer offset, and up to 2 clickable buttons — with a real-time Discord profile card preview and system tray support.
