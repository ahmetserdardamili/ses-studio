# Ses Studio 7

Windows masaüstü uygulaması: izinli çevrimiçi video/ses indirme, tarihî müzik kayıtlarında gürültü azaltma ve yerel AI restorasyonu.

![Ses Studio restorasyon ekranı](SesStudio_v7_Sony_UI.png)

**Özellikler**
- YouTube ve yt-dlp tarafından desteklenen diğer bağlantılardan video/ses indirme.
- Müzik korumalı DSP, klasik FFmpeg, Aalto U-Net ve Sony SAMECFM.
- A/B/C (orijinal/sonuç/fark) karşılaştırması, dalga şekilleri, eş zamanlı oynatma, 12 saniyelik deneme.
- Spektrogram, sinyal ölçümleri, oturum içi sonuç geçmişi; FLAC/WAV/MP3 dışa aktarma.

## Windows'ta çalıştırma

1. Depoyu ZIP olarak indirip çıkart veya clone ile al.
2. Windows x64 ve .NET Framework 4.8 gerekir. FFmpeg (8.x önerilir), yt-dlp ve gerektiğinde Deno'yu resmi dağıtım kanallarından kur. Yürütülebilir dosyaları PATH'e veya SesStudio_v7.exe yanına ekle.
3. `SesStudio_v7.exe` dosyasını başlat. Klasik motorlar AI kurulumu olmadan çalışır. İzinli kaynakları indir.

Örnek komutlar (WinGet):

```powershell
winget install --id Gyan.FFmpeg -e
winget install --id yt-dlp.yt-dlp -e
winget install --id DenoLand.Deno -e
```

Komutlardan sonra yeni terminal aç. Uygulamayı kapatıp yeniden açarak güncel PATH'i almasını sağla.

## İsteğe bağlı AI modelleri

Python 3.11 x64 kurulu olmalıdır. Aalto CPU'da çalışır. Sony için uyumlu NVIDIA CUDA GPU ve yeterli VRAM (RTX 4060 Laptop 8 GB üzerinde test edildi) gerekir. Wi-Fi kullan; Sony ile toplam indirmeler birçok GB, kurulu modeller yaklaşık 12 GB disk alanı gerektirebilir.

Önce [Aalto](https://github.com/eloimoliner/denoising-historical-recordings), [Sony](https://github.com/SonyResearch/historical_music_restoration) ve [SAME-L](https://huggingface.co/stabilityai/SAME-L) model ve kaynak lisanslarını incele. Ağırlıklar ve upstream kaynaklar bu depoda yeniden dağıtılmaz. Kurulum yerel dosyaları resmi kaynaklardan indirir. Sony kurulumu kendi izole çalışma ortamını kullanır.

```powershell
# Python 3.11 çalıştırıcısı PATH'teyse:
.\setup-ai.ps1 -Model aalto -Python python
# Sony'yi yalnızca istersen ayrıca kur:
.\setup-ai.ps1 -Model sony -Python python
```

Gerekirse `-Python` parametresine Python 3.11'in tam yolunu yaz. Başarılı kısa model testi sonrasında doğrulama işareti yaratılır. Uygulamada "Model durumunu yenile" ile motoru etkinleştir. Bu kurulum betikleri mevcut V7 doğrulama ortamı temel alınarak hazırlanmıştır; temiz bir makinede uçtan uca kurulum ayrıca doğrulanmalıdır.

## Kaynaktan derleme

```powershell
.\build.ps1
```

.NET Framework C# derleyicisi ve WPF sunum kütüphaneleri kullanılır; harici NuGet paketi gerektirmez.

## Test ve kullanım

[Kurulum/kullanım](SesStudio_v7_KULLANIM.txt) · [Ölçümler ve V7 araştırma/test raporu](SesStudio_v7_TEST_VE_PLAN.md) · [Araştırma planı](SesStudio_ARASTIRMA_VE_PLAN.md)

Yapay zekâ restorasyonu her kayıtta daha iyi sonuç garanti etmez. Sony üretken yöntemle ayrıntı tahmin edebilir ve frekans dengesini değiştirebilir; orijinal dosyanı sakla, önce kısa denemede dinle. Yerel işlem biçimi 48 kHz stereo PCM16'dır. Örnek müzik, test çıktıları, gerçek kayıtlar ve büyük model ağırlıkları depoya dahil edilmemiştir.

## Harici projeler

- [FFmpeg](https://ffmpeg.org/) ve [yt-dlp](https://github.com/yt-dlp/yt-dlp)
- [Aalto U-Net / Denoising Historical Recordings](https://github.com/eloimoliner/denoising-historical-recordings)
- [Sony Research / Historical Music Restoration](https://github.com/SonyResearch/historical_music_restoration)
- [Stability AI / SAME-L](https://huggingface.co/stabilityai/SAME-L)

Her üçüncü taraf bileşeni kendi lisans ve kullanım şartlarına tabidir. Bu deponun özgün kodu için ayrıca bir dağıtım lisansı belirlenmemiştir.
