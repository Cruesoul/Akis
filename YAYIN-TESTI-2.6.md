# Akış 2.6.0 yayın testi

1 Aralık 2026 · Windows 10 x64 (19045) · Opera ve Google Chrome for Testing 158.0.8127.88 · Akış eklentisi 2.0.0

**Karar:** Kararlı sürüm yayımlamadan önce bozuk kayıtlarla açılış ve kuyruk yenileme, Vimeo’da oynatılamayan parça seçimi ve W3Schools örneğindeki başarısız aktarım ele alınmalı.

## Canlı site testleri

| Kaynak | Deneme ve sonuç |
| --- | --- |
| [YouTube – Me at the zoo](https://www.youtube.com/watch?v=jNQXAC9IVRw) | Opera eklentisi 240p ve 144p sundu. “Videonun tamamını indir” ile gerçek kuyruk tamamlandı. MKV dosyasındaki 19,02 saniyelik AV1 görüntü ve Opus ses baştan sona çözüldü. Aynı adresin yalnızca ses seçeneği aktarım motorunda 19,06 saniyelik AAC içeren M4A üretti. |
| [YouTube – Blender 4K](https://www.youtube.com/watch?v=aqz-KE-bpKQ) | Chrome eklentisi 144p–2160p seçeneklerini ve en yüksek kalite için yaklaşık 708,8 MB gösterdi. Akış motorunda varsayılan kaliteyle yapılan tam indirme 743.163.144 baytlık MKV üretti. Çıktı 3840×2160, 60 kare/sn, AV1 ve AAC 5.1 ses içeriyor. 10:34,62 süresindeki kapsayıcının tamamı okundu. 0, 300 ve 630. saniyelerde ayrı ayrı birer saniye çözüldü; üçünde de 60 kare bulundu. |
| [Facebook – Meta örnek videosu](https://www.facebook.com/facebook/videos/10153231379946729/) | Temiz Opera profilinde kaynak algılandı. Chrome eklentisinden gerçek kuyruğa eklenen MP4 tamamlandı. H.264 1280×720 görüntü, AAC ses ve 74,31 saniye süre doğrulandı. Her iki akış baştan sona çözüldü. |
| [MDN – video örneği](https://developer.mozilla.org/en-US/docs/Web/HTML/Reference/Elements/video) | İki tarayıcıda da iç çerçevedeki WebM bulundu. Chrome’un bulduğu adres Akış motoruyla indirildi ve 150 görüntü karesi çözüldü. Örnek WebM 554.058 bayt. |
| [Mux – HLS test yayınları](https://test-streams.mux.dev/) | Opera yayın listelerini buldu. Sitenin yayımladığı 480p adresi Akış motoruyla 66.021.655 baytlık MKV üretti. 10 dakika 34,62 saniyelik 848×480 H.264 ve AAC akışları baştan sona çözüldü. |
| [W3Schools – HTML Video](https://www.w3schools.com/html/html5_video.asp) | Opera ilk MP4 için 10,03 saniye ve 788.493 bayt gösterdi. Aynı adres masaüstü motorunda iki ayrı denemede HTTP 403 döndürdü. Sunucunun ret ölçütü belirlenmedi. |
| [Vimeo – Big Buck Bunny](https://vimeo.com/1084537) | Eklenti üç HLS adresinin yanında 762 ve 856 baytlık iki adet segment.mp4 sundu. Birinci aday dosya olarak kaydedildi ve içinden sıfır video karesi çözüldü. Bu bulgu küçük parçaların tek başına video olarak sunulmasıyla ilgili. Önceki oturumun HLS adresleri sonradan HTTP 410 döndürdü. Yeni Opera oturumunda alınan ana liste hemen indirildiğinde HTTP 200 döndü ve 193.515.032 baytlık, 9 dakika 56,54 saniyelik MKV üretildi. 1280×720 H.264 ve AAC akışları baştan sona çözüldü. |
| X | Hem Blender medya sayfası hem de doğrudan video gönderisi geçici Opera profilinde denendi. Gönderide tarayıcı ana çerçevenin hata sayfası gösterdiğini bildirdi. Gerçek video yakalama sonucu belirsiz. X’in ses/görüntü listelerini eşleştiren yerel eklenti testi geçti. |

## Kuyruk, aktarım ve hata kurtarma

- Eklentinin 13 otomatik testi geçti. Kapsamda masaüstü aktarımı başarısız olduğunda tarayıcı indirmesini sürdürme, çalışan eklentinin yeniden başlatılması, gizli sekme, site istisnası, medya boyutu ve ses/görüntü eşleştirme var.
- Altı masaüstü test programı çalıştırıldı. HTTP indirme, sunucu destekliyorsa sürdürme, kaynak değişimi, bağlantı yenileme, HTTP 416 sonrasında yeniden başlama, eksik yanıt, ad çakışması ve dosyaya özel hız sınırı kontrolleri geçti.
- Windows curl aktarımı iki kez duraklatılıp yeniden açıldı. Kısmi dosya önce 1.056.768, sonra 2.113.536 bayta ulaştı. Kaydedilen her bayt referansla eşleşti.
- HTTP 503 sonrası yeniden deneme, bekleme sırasında sıradaki dosyaya geçme, öncelik, gece yarısını aşan zamanlama ve yetersiz boş alan kontrolü geçti.
- Üç tema, yeni kurulum için varsayılan tema, tema tercihinin yeniden açılışta korunması, toplu işlem, filtre altındayken kuyruk temizleme, kalıcı silme onayı ve vazgeçme testleri geçti.
- Yerel HLS örneği kaydedildi. Orta parçası eksik örnek hata verdi. Oturum açma sayfasına yönlenen bir MP4 isteğinde HTML yanıtı reddedildi.
- Aynı adresi eşzamanlı ekleyen 12 istek tek kuyruk kimliği üretti. İzole 501 satırlı kuyrukta ilk yenileme 104 ms, izleyen beş yenilemenin ortalaması 9 ms sürdü. Bu değerler bir makinedeki ölçümdür.

## Yayın öncesi düzeltme ölçütleri

1. **Bozuk kuyruk ve ayarlar.** Ayrı bir test klasöründe tek kuyruk JSON’una yalnızca açılış süslü parantezi yazıldığında yenileme ArgumentException verdi. Aynı durumda ayar dosyasını okumak da başarısız oldu. Kabul testi: geçerli kayıtlar yüklenmeli, sorunlu dosya kurtarma için saklanmalı ve kullanıcıya tek bir açıklama gösterilmeli.
2. **Vimeo medya parçaları.** Oynatıcının başlangıç veya medya parçaları bağımsız dosya seçeneği olarak görünmemeli. Kabul testi: kullanıcıya sunulan video adayı oynatılabilir görüntü üretmeli. Yalnızca dosya boyutuna dayalı filtre, geçerli kısa klipleri de eleyebilir.
3. **Tarayıcıda açılıp masaüstünde reddedilen videolar.** Kabul testi: iki istemci arasındaki fark teşhis edilmeli. Aktarım destekleniyorsa gerçek kuyrukta tamamlanmalı. Kaynak erişim vermiyorsa eklenti veya masaüstü kullanıcıya uygun geri bildirim sunmalı.

## Paket ve kalan kapsam

- Kurulu exe, eklenti, yardımcı programlar ve lisans metinleri dahil 21 dosya kaynak paketteki karşılıklarıyla SHA-256 üzerinden eşleşti. Her iki tarayıcı da kurulu masaüstü uygulamasına bağlandı. Windows başlangıç kaydı bulundu.
- Akis-Setup.exe, 2.6.0 ve 88.968.873 bayt. SHA-256 değeri `A69D09600BFF74194C53859C0CF7FEDDA5E62F18755045170D78A21D29D78815`. Kurulumda Authenticode imzası yok.
- ffmpeg.exe 105.423.872 bayt ve GitHub’ın normal Git dosyaları için 100 MiB sınırını aşıyor. Kaynak kodu depoya, derlenmiş kurulum paketini sürüm eki olarak koymak uygun. [GitHub’ın büyük dosya ve sürüm eki açıklaması](https://docs.github.com/en/repositories/working-with-files/managing-large-files/about-large-files-on-github)
- Temiz Windows 11 makinesinde ilk kurulum ve kaldırma, gerçek Windows yeniden başlatması, uyku sonrasında aktarım, fiziksel disk dolması ve uzun süreli kesintisiz çalışma bu turda doğrulanmadı. Bu tur kapsamlı bir güvenlik veya lisans denetimi içermiyor.
- Opera ve Chrome ayrı geçici profillerle sınandı. Gerçek kurulumun kuyruğuna bir YouTube ve bir Facebook test videosu eklendi. Diğer aktarımlar ayrı test dizinlerine yapıldı. GitHub’a yükleme yapılmadı.
