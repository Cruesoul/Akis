# Akış 2.7.1 geliştirme ve kabul planı

Başlangıç 806ac39. Bu belge uygulama aşamasının planıdır. Mevcut denetim değişiklikleri test ve raporlarla sınırlıdır.

| Sıra | Dayanak | Uygulama | Kabul ve regresyon ölçütü |
|---|---|---|---|
| 1 | A01 · erişim URL'lerinin kuyrukta kalması | Yeni kuyruk şeması, kullanıcı kapsamlı DPAPI, alan bazlı veri ömrü ve eski kayıtların atomik geçişi. | Sentetik ticket JSON, hata ve dışa aktarımda görünmez. Aynı kullanıcı duraklatıp devam edebilir. Bozuk şifreli kayıt tek başına karantinaya alınır; eski kaydın tek kopyası geçiş başarısından önce silinmez. |
| 2 | A02 · ham yanıt başlıkları | Başlık yan kanalını belleğe taşı, yalnız gereken doğrulayıcı ve boyutları işle. | Sentetik hassas başlıkla normal bitiş, iptal ve ani kapanma sonrasında indirme klasöründe ham başlık yok. 206/416, iki duraklatma ve kaynak değişimi testleri geçer. |
| 3 | A03 · HTTPS yönlendirmesi | Her motor için başlangıç şemasına bağlı yönlendirme kuralı. curl yolu ilk düzeltme. | Yerel sertifika fixture'ında HTTPS→HTTPS kabul, HTTPS→HTTP ret. Elle başlatılan HTTP ve güvenli CDN yönlendirmesi çalışır. Özel CA, hatalı ad ve süresi dolmuş sertifika ayrı sonuç verir. |
| 4 | A04 · FFmpeg arama yolu | Paketli mutlak yolu zorunlu kıl, eksik motoru anlaşılır hata olarak işle. | Motor yokken alternatif süreç açılmaz. Normal HLS, çift akış ve boşluk içeren kurulum yolu geçer. |
| 5 | A05 · yayın güveni | Paket girdileri için sürüm, kaynak, hash, lisans ve SBOM üret. Beklenmedik girdide derlemeyi durdur. Setup imzasını ve zaman damgasını doğrulayan yayın kapısı ekle. | Temiz VM'de standart kullanıcı kurulum/yükseltme/kaldırma geçer. Yayıncı, hash ve beklenen bileşenler bağımsız doğrulanır. İmzalama erişimi yoksa durum açıkça kaydedilir. |

**Ayrı doğrulama işleri.** P01 için genel site ve elle seçilen LAN kaynağını ayıran test matrisi; P02 için küçük sentetik limitlerle kota/zaman aşımı; P03 için dosya kimliği ve ACL; P04 için iki tarayıcıda gizli mod; P05 için tek bozuk kaydı yalıtma; P06 için yerel sahte motorla güncelleme/kalite sorgusu koordinasyonu. Üretim kullanıcısı veya üçüncü taraf site gerekmez. Bunlara güvenlik açığı etiketi vermeden önce koşul ve etki kaydedilmeli.

**Sürüm kapısı.** Mevcut 8 C# programı ve 19 JS testi, yeni negatif kontroller ve A01–A05 kabul ölçütleri ayrı sonuçlarla kaydedilir. Eski kuyruk, olağan HTTP/HTTPS, seçili LAN, oturumlu dosya ve manuel Chrome/Opera kurulumu çalışmalıdır. Canlı servis veya gerçek güncelleme gerektiren denemeler ayrı izin ve ortam gerektirir. Mağaza yayını plan dışıdır.
