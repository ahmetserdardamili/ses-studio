# Ses Studio V7 — test ve geliştirme raporu

## Uygulama
- Üç sütunlu restorasyon ekranı, ayrı video indirme ekranı, A/B/C eş zamanlı
  dalga şekilleri, süre çizgisi, aktif kayıt/oynatma durumu, oynat/duraklat,
  durdur, ±5 s ve seviye kontrolleri; oturum içinde beş sonuç.
- DSP ve AI ayarları ayrıdır. Model etkisi, kullanıldığı anda kaydedilir.
  Kullanılabilirlik yalnız doğrulanmış yerel model ve gerekli dosyalarla açılır.
- 12 sn deneme, spektrogram, kalite raporu, işlem günlüğü, kayıpsız FLAC
  dışa aktarma. Önceki sürümler korunmuştur.
- Uygulama içi Aalto ve Sony 12 sn işleme, motorlar arasında sonuç geçmişi geçişi,
  iki ekranın görsel testi, WAV/FLAC oynatma ve sentetik DSP testi başarılı.
- Sentetik 5 sn: giriş SNR 32.06 dB, sonuç 39.06 dB (+7.00 dB);
  sakin bölüm 4.84 dB azalma. Filtreler kapalıyken örnek eşitliği doğrulandı.

## Aalto doğrulaması
[Moliner & Välimäki (2022) kaynak kodu](https://github.com/eloimoliner/denoising-historical-recordings).
Yayınlanmış iki aşamalı U-Net mimarisi ve checkpoint; TensorFlow 2.15.1
izole Python 3.11 ortamında CPU çıkarımı. İndirme arşivi 264031940 byte,
SHA-256 964cda73631a60ca09def2640f71b48e97f3e3fee9a6bcaf4827dc1f91030ac9.
Giriş stereo 48 kHz; iç 44.1 kHz mono STFT ve 5 sn örtüşmeli parçalar,
tahmin farkı iki kanala karıştırılır, stereo yan sinyali korunur.
Model etkisi %85.

### Münir Nurettin Selçuk gerçek kayıt
Yerel dosyanın 182.016 s tamamı işlendi (8,736,768 çerçeve, stereo,
48 kHz; model çıkarımı 128.1 s; 0 kırpılmış örnek).
Çıktı: Munir_Nurettin_v7_Aalto.flac.

| Ölçüm | Sonuç |
|---|---:|
| A RMS | -20.468 dBFS |
| B RMS | -20.480 dBFS |
| A-B RMS | -50.811 dBFS |
| 180.8–181.6 s sakin aralık A | -53.023 dBFS |
| 180.8–181.6 s sakin aralık B | -54.213 dBFS |
| Sakin aralık azalma | 1.190 dB |
| Korelasyon | 0.99953843 |
| Kırpılmış örnekler | 0 |

Bu kayıt özelinde fark naziktir ve gürültü azalması sınırlıdır; dinleme
değerlendirmesi yapılmadan daha iyi işitsel kalite iddia edilmez.

## Sony
[Upstream Sony SAMECFM](https://github.com/SonyResearch/historical_music_restoration),
[Stability AI SAME-L](https://huggingface.co/stabilityai/SAME-L).
Sony checkpoint 161323428 byte: yayınlanan SHA-256 doğrulandı:
2b13d250a66e3c640a52d3b5969951fd6d7a1336b5b5bd97770b28c5707f7ae3.
SAME-L 3408566892 byte, SHA-256
8cf93d5345c559307fc429bde896f594516fd6a1a23014c2f6055f78d8e13378.
Yerel adapter RTX 4060 üzerinde doğrulandı ve motor etkinleştirildi.
12 saniye gerçek kayıt: %65 şiddet, 576000 çerçeve, 48 kHz stereo;
0 kırpılma; 3.4 s çıkarım (model yükleme hariç).
RMS A -21.043 / B -22.046 / C -30.520 dBFS; korelasyon 0.943378.
Sony Aalto’dan daha fazla sinyal değiştirir, daha iyi ses garantisi değildir.
Yerel yükleyici, Flash Attention/Triton zorunluluğu olmadan çalışan upstream
fallback yolunu kullanır. Model ilk yükleme süresi çıkarımdan daha uzundur.
SAME-L Stability AI Community License koşullarına tabidir; model
ağırlıkları ve Python ortamları kaynak ZIP'e konmaz.

## Açık kalanlar
- Gerçek müzikal dinleme karşılaştırması ve farklı tarihî kayıtlar.
- Arşivsel 24-bit/float ve kaynağın örnek hızı/kanal düzenini koruma;
  wow/flutter ve ileri hız/perde restorasyonu.
- Oynatma ve sonuç geçmişi oturum içidir; kalıcı proje dosyası değildir.

### Aalto sentetik regresyon
Aynı 5 saniyelik bilinen referans testinde %85 model etkisi:
32.059 dB giriş SNR → 36.281 dB çıkış SNR (+4.222 dB).
0 kırpılma, 8.8 s CPU çıkarımı. Bu basit testte klasik DSP daha iyi SNR
(39.06 dB) verdi; AI motorunun her kayıtta daha iyi olduğu söylenemez.

### CUDA
PyTorch 2.7.1+cu126 / CUDA 12.6 RTX 4060 Laptop GPU üzerinde
matris çarpımı kontrolünden geçti. Bu yalnız GPU çalışma ortamı testi,
Sony modeli doğrulaması değildir; ayrı model testleri yukarıda ve aşağıda yer alır.

### Sony tam kayıt
182.016 s, 8736768 çerçeve, 48 kHz stereo, %65 model etkisi.
Çıkarım 38.0 s (model yüklemesi hariç), 0 kırpılmış örnek.
Çıktı: Munir_Nurettin_v7_Sony.flac.

| Ölçüm | Sony full |
|---|---:|
| A RMS | -20.468 dBFS |
| B RMS | -22.123 dBFS |
| C RMS | -29.922 dBFS |
| 180.8–181.6 s sakin aralık A | -53.023 dBFS |
| Sakin aralık B | -54.584 dBFS |
| Sakin aralık azalma | 1.561 dB |
| Korelasyon | 0.94963547 |
| Kırpılma | 0 |

Welch ortalama enerji farkı (bant bazında; gürültüye özgü değildir):

| Bant (Hz) | Aalto | Sony |
|---|---:|---:|
| 0–200 | -0.02 dB | +9.91 dB |
| 200–1000 | -0.01 dB | -0.92 dB |
| 1000–3000 | -0.02 dB | -3.71 dB |
| 3000–6000 | -0.12 dB | -6.58 dB |
| 6000–10000 | -0.42 dB | +1.29 dB |
| 10000–20000 | -2.79 dB | +2.72 dB |

Sony özellikle alt/orta frekans dengesini değiştirmekte. Bu, tarihî plak
gürültüsünün güvenilir biçimde ayrıldığının kanıtı değildir. Daha düşük
model etkisi denenmeli; A/B/C ve mümkünse kör dinleme yapılmalı.

İndirme hacmi: yalnız büyük Sony codec ağırlığı 3.409 GB, CUDA torch wheel
yaklaşık 2.717 GB, Sony checkpoint 0.161 GB, Aalto checkpoint 0.264 GB;
diğer Python paketleri ve kodlar ek trafik oluşturdu. Yerel klasörler
ölçüldüğünde Aalto 2.229 GB, Sony 9.287 GB (test dosyaları da dahil;
Sony tam WAV yazımı öncesi) idi. Veri paketi tüketimini doğrudan ölçmedim.
