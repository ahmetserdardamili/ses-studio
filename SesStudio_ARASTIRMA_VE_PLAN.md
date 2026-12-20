# Ses Studio — Tarihî müzik restorasyonu araştırması ve geliştirme planı

**V6 güncellemesi:** İnternet kotası nedeniyle model indirmeleri ertelendi. Yerel klasik DSP aşaması geliştirildi: AR darbe onarımı, ince çıtırtı geçişi, harmonik/atak korumalı STFT, frekans bölgesi seçimi, akıllı ayar, 12 saniyelik A/B/C deneme, gerçek fark kanalı, kalite ölçümleri ve ilerideki AI adaptör sözleşmesi. Ayrıntılar ve testler `SesStudio_v6_TEST_VE_PLAN.md` dosyasında. Aalto/Sony kurulumu ve arşivsel hız/perde/24-bit çalışmaları henüz yapılmadı.

**19 Aralık 2026 | Sürüm 5, birinci geliştirme aşaması**

## 1. Hedef

Münir Nurettin Selçuk ve benzeri tarihî müzik kayıtlarındaki yüzey gürültüsü, çıtırtı, uğultu ve aktarım kusurlarını azaltırken sesin makam karakterini, vibratosunu, saz tınılarını ve doğal dinamiklerini korumak. Kaynağın sesinden olmayan ayrıntıları üretmek restorasyon ile aynı şey değildir. Orijinal dosya değişmeden kalmalı; temizlenen sürüm ayrı saklanmalıdır.

## 2. Açık kaynak incelemesi

| Proje / çalışma | Yaklaşım | Ses Studio için karar |
|---|---|---|
| [Audacity Noise Reduction](https://manual.audacityteam.org/man/noise_reduction.html) | Gürültüye özgü örnek, spektral azaltma, çıkarılan sinyali dinleme | Mevcut örnek tabanlı FFT altyapısını koru; spektrogramdan örnek seçimi, dikkatli A/B |
| [FFmpeg filtreleri](https://ffmpeg.org/ffmpeg-filters.html) | `adeclick`, `adeclip` ile otoregresif onarım; `afftdn` ile FFT azaltma; `afwtdn` ile wavelet azaltma | Mevcut kurulu motorla ilk aşama; yeni filtreler bağımsız ve varsayılan olarak kapalı |
| [noisereduce](https://github.com/timsainb/noisereduce) | Sabit ve zamanla değişen spektral eşikleme, maske yumuşatma | Zamanla değişen gürültüyü azaltırken müzikal artefaktları sınırlayacak bağımsız DSP karşılaştırması |
| [PD Cleaner](https://github.com/Visemannen/PD-Cleaner) | Tarihî plaklarda rumble, hum, click, crackle, spektral gürültü, dönem EQ; wavelet ve perde koruması | En kapsamlı klasik DSP referanslarından biri; AGPL-3.0, kodu kopyalamadan algoritmik fikirleri değerlendir |
| [Needledropper's Declicker](https://github.com/keithhanlon/NeedledroppersDeclick) | AR tahmin hatasıyla darbe algılama, onarım; vurmalı sazların hatalı algılanması riski | Ayrı de-click ve de-crackle; transient ve armonik koruma; AGPL-3.0 kod kopyalanmadı |
| [Python Audio Restoration Suite](https://github.com/HENDRIX-ZT2/pyaudiorestoration) | Wow/flutter, hız düzeltme, dropout, EQ, hizalama | İkinci/üçüncü aşamada perdenin dalgalanması ve mekanik aktarım kusurları; GPL-2.0 |
| [Resona](https://github.com/Layfate/Resona) | Yerel işleme, müzik için spektral de-hisser, konuşma için farklı AI, loudness eşlenmiş A/B | Profesyonel çalışma akışı: aynı seviyede karşılaştır, orijinali değiştirme, varsayılan şeffaf işlemler |
| [DeepFilterNet](https://github.com/Rikorose/DeepFilterNet) | Gerçek zamanlı konuşma iyileştirmesi | Konuşma için opsiyonel olabilir; sazlı müzikte varsayılan değil |
| [Moliner & Välimäki — Denoising Historical Recordings (2022)](https://github.com/eloimoliner/denoising-historical-recordings), [makale ve dinleme örnekleri](https://research.spa.aalto.fi/publications/papers/icassp22-denoising/) | İki aşamalı U-Net, klasik müzik + gerçek plak gürültüsü ile eğitim; yayımlanmış dinleme deneyi | İlk AI adayı. Tarihî müzik için özel amaçlı; modelin eski bağımlılıkları izole Python ortamında çalıştırılmalı; kod MIT, ağırlık koşulları ayrıca kontrol edilmeli |
| [Sony Research — End-to-End Historical Music Restoration in Latent Space](https://github.com/SonyResearch/historical_music_restoration) | Latent flow matching, SAMECFM-40M, mono 44.1 kHz parçalı çıkarım | İkinci AI adayı; deneysel/generatif seçenek. Çalışmanın veri alanı ve Türk musikisi farklı olabilir; orijinalde eksik olan ayrıntılar tahmin edilir |
| [IASA teknik işleme ve koruma ilkeleri](https://www.iasa-web.org/ethical/222-technical-processing-and-preservation) | İşlenmemiş arşiv kopyası korunur, değişiklikler belgelenir | Her çıktı ayrı kaydedilir; sürüm/parametre kaydı ve kaynak ayrımı hedeflenir |

**Araştırmanın sınırı:** Projelerin yayınları, README'leri, teknik dokümanları ve açık kaynak lisans bilgileri incelendi; bu projelerin tamamı bilgisayarda kurulup çalıştırılmadı. AI modeli araştırması, yerel performans/müzik kalitesi doğrulaması değildir.

## 3. Önerilen mimari

Kaynak → değiştirilmeyen referans → tanı (dalga şekli, STFT, gürültü örneği) → etkinse declip → high-pass / de-hum → de-click → ayrı de-crackle (gelecek) → wavelet (opsiyonel) / FFT → seçilebilir EQ → kalite kontrol → karşılaştırma → WAV/FLAC çıktı. C hattı mevcut FFT ayırma tahminidir; henüz tüm filtrelerin matematiksel fark sinyali değildir. AI yolu referanstan ayrı bir kopya oluşturur, klasik DSP ile karşılaştırılır, otomatik olarak üst üste uygulanmaz.

## 4. Yol haritası

| Aşama | İş | Kabul ölçütü |
|---|---|---|
| 1 — bugün | Sabit ölçekli STFT spektrogram, 4 zaman yakınlaştırması, 3 frekans görünümü, 0.8 s profil seçimi; opsiyonel high-pass, declipping, wavelet | Eski arayüz ve varsayılan filtre ayarları korunur, gerçek kaynakta spektrogram çizilir, yeni filtreler çalışır ve kapatılabilir |
| 2 — klasik DSP | Sinyale bağlı otomatik teşhis; AR/MAD tabanlı ayrı de-crackle; harmonik ve transient koruma; yumuşak/orta/güçlü müzik presetleri; önizleme ve gerçek hizalanmış fark sinyali | Sentetik bilinen temiz örnekte click recall/false positives, SNR ve armonik hata ölçülür; orijinal ve işlenmiş ses örnekleri aynı seviyede ve senkron dinlenir |
| 3 — tarihî müzik AI | İzole Python+PyTorch, GPU denetimi; Aalto U-Net, ardından Sony; 10–30 s denemeler, VRAM/zaman ölçümü, modellerin lisans ve ağırlık kontrolü; model seçici ve iptal | Model yerelde çalışır, çıkış süresi korunur, tepe kırpılması ve parça ek yerleri kontrol edilir, saz/vokal kalitesi dinleme ile değerlendirildiği zaman etkinleştirilir |
| 4 — profesyonel arşiv | Kayıpsız çalışma akışı (kaynak kanal ve örnekleme hızı, 24-bit/float), işlem geçmişi, parametre dosyası; mekanik hız dalgalanması ve seçici EQ | Kaynak hash'i değişmez; sonuç yeniden üretilebilir; arşivsel ve yaratıcı/generatif çıktılar açıkça ayrılır |

## 5. Test tasarımı

- Münir Nurettin Selçuk, `Saçlarıma ak düştü ... [Ik2JRCHpNgg]`: 182.016 saniyelik mevcut yerel kaynak; önceki sessiz aralıkta yaklaşık 21.3 dB azalma ölçüldü. Bu sayı yalnız seçilen 0.8 saniyelik aralık içindir; enstrümanların ne kadar korunduğunu göstermez.
- Sentetik temiz sinüs ve harmonik melodiye bilinen hiss, rumble, clipping ve darbeler ekle; temiz referansla karşılaştır. Müzikal geçişlerin yanlış silinmesi de ölçülmeli.
- Gerçek eski kayıt: sessiz aralık RMS, frekans bantları, çıkış örnek sayısı, clipping, hizalama, A/B ses seviyesi, 2–3 farklı müzikal kesitte kör dinleme. Dijital ses kalitesini yalnızca gürültü azalma sayısı ile derecelendirme.
- Ney nefesi, tambur tel vuruşu, ud atağı, vokal vibratosu ve söz anlaşılabilirliği ayrı dinlenmeli. Özellikle cızırtı giderilince müziğin matlaşıp matlașmadığı kontrol edilmeli.

## 6. Yerel ortam ve sınırlamalar

- Windows + C# WinForms, FFmpeg 8.0.1. Ekranda STFT, 2048 örnek Hann pencere ve kanal gücü ortalaması. Renk ölçeği -100…-20 dBFS; tam kayıt görünümü örneklenmiş genel görünüm, kısa yakınlaştırma detay için.
- RTX 4060 Laptop GPU, yaklaşık 8 GB VRAM tespit edildi. Python 3.11.9 ve 3.13.3 doğrudan kurulum yollarında bulundu. 3.11 ortamında PyTorch ve torchaudio 2.2.0+cpu doğrulandı; CUDA desteği yok. 3.11'de SciPy, SoundFile ve librosa da yok. AI için var olan ortamı değiştirmek yerine ayrı CUDA destekli ortam kurulmalı; model indirilip denenmedi. GPU uygunluğu modelin çalışacağına dair garanti değildir.
- V5'te çalışma WAV'ları mevcut V4 gibi 16-bit, 48 kHz, iki kanal; bu daha ileri arşiv standardı değildir. C filtresi yalnız FFT gürültü tahmini; yeni wavelet, high-pass ve declip etkilerini içermez.
- Wavelet ayarı deneysel geniş bant azaltmadır, özel bir de-crackle algoritması değildir. Yeni filtreler başlangıçta kapalıdır. Kullanıcıya müzikal hasar riskini hatırlatır; kaliteyi kullanıcının dinlemesi gerekir.
- Önceki `SesStudio.exe` korunmuştur. V5 dosyası `SesStudio_v5.exe`.

## 7. İlk aşama doğrulama sonuçları

- V5 x64 WinForms yürütülebilir dosyası başarıyla derlendi.
- Gerçek kaynak dosyasından ve önceki FLAC temizleme çıktısından 920 × 220 piksel spektrogramlar başarıyla üretildi. Orijinal spektrogram görselinde harmonik yapı ve yüksek frekanslarda zayıf enerji görülebiliyor; bu tek başına gürültü teşhisi değildir.
- Gerçek kaydın yüklenmesi ve mevcut restorasyon akışı başarıyla çalıştı. V5 ana pencere görseli alındı; yeni iki düğme ve mevcut A/B/C kontrol düzeni görünür.
- Gerçek kaydın ilk 12 saniyesinde yeni filtre zinciri `adeclip → 25 Hz high-pass → adeclick → %20 wavelet → 12 dB afftdn (uyarlamalı)` FFmpeg ile çalıştırıldı. FLAC çıktı 12.000 s, çıkış kodu 0. Bu teknik başarıdır, işitsel kalite kanıtı değildir.
- `Gelişmiş filtreler` içinde nazik müzik ayarı: çıtırtı %40, FFT azaltma 12 dB, gürültü eşiği -45 dBFS, yüksek frekans kesimi kapalı, hum kapalı. Bu yalnız başlangıç noktası; optimum parametre olduğu iddia edilmez.
- A/B/C dalga şekilleri gerçek kaynakta temizlemenin genel RMS'i -20.5 dBFS'den -24.9 dBFS'ye indirdiğini, FFT gürültü tahmininin -27.2 dBFS olduğunu gösterdi. Bu önemli bir uyarıdır: C'de müzik içeriği bulunabilir. Müziği koruyan algoritma ve dinleme testleri önceliklidir.
